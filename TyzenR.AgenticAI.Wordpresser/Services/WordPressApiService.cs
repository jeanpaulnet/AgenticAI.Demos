using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TyzenR.Publisher.Shared;

namespace TyzenR.AgenticAI.Wordpresser.Services
{
    public class WordPressPost
    {
        public int      Id           { get; set; }
        public string   Slug         { get; set; } = "";
        public DateTime DateModified { get; set; }
        public string   Link         { get; set; } = "";
        public int?     FeaturedMedia { get; set; }
    }

    /// <summary>
    /// Wraps the WordPress REST API for creating/updating "project" posts on Futurecaps.com.
    /// Auth: HTTP Basic with WordPress Application Password.
    /// </summary>
    public class WordPressApiService
    {
        private readonly ILogger<WordPressApiService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        private string? _cachedJwt;
        private DateTime _jwtExpiry = DateTime.MinValue;

        public WordPressApiService(
            ILogger<WordPressApiService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _logger          = logger;
            _httpClientFactory = httpClientFactory;
        }

        // ── Validate credentials against the WP REST API ─────────────────────────
        public async Task<bool> ValidateCredentialsAsync(CancellationToken ct)
        {
            var url = $"{WordpresserConstants.WordPressApiUrl}/users/me";

            _logger.LogInformation($"[WP] Auth check → {url}");

            var jwt = await EnsureJwtAsync(ct);
            if (jwt != null)
                _logger.LogInformation($"[WP] Auth mode : Bearer (JWT auto-fetched), len={jwt.Length}");

            try
            {
                using var client = CreateAuthClient(jwt);
                var response = await client.GetAsync(url, ct);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation($"[WP] Credentials OK — authenticated as '{WordpresserConstants.WordPressUsername}'.");
                    return true;
                }

                var body        = await response.Content.ReadAsStringAsync(ct);
                var snippet     = body[..Math.Min(300, body.Length)];
                var retryAfter  = response.Headers.RetryAfter?.Delta ?? response.Headers.RetryAfter?.Date - DateTimeOffset.UtcNow;

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    var wait = retryAfter.HasValue ? $"{retryAfter.Value.TotalSeconds:F0}s" : "unknown";
                    _logger.LogWarning($"[WP] Credential check rate-limited (429) — server asks to wait {wait}. Try again later.");
                    _logger.LogWarning($"[WP] Response: {snippet}");
                    return false;
                }

                _logger.LogError($"[WP] Credential check FAILED ({(int)response.StatusCode}): {snippet}");
                _logger.LogError($"[WP] → Go to WP Admin → Users → Profile → Application Passwords, revoke the old password, generate a new one, and update WordPressAppPassword in WordpresserConstants.");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[WP] Credential check threw an exception.");
                return false;
            }
        }

        // ── Check if a public URL returns 200 (post exists) ───────────────────────
        public async Task<bool> UrlExistsAsync(string slug, CancellationToken ct)
        {
            var url = $"{WordpresserConstants.WordPressBaseUrl}/{WordpresserConstants.WordPressPostType}/{slug}/";
            try
            {
                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(20);
                var request  = new HttpRequestMessage(HttpMethod.Head, url);
                var response = await client.SendAsync(request, ct);
                return response.StatusCode == HttpStatusCode.OK;
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[WP] URL check failed for {url}: {ex.Message}");
                return false;
            }
        }

        // ── Fetch post by slug via REST API ───────────────────────────────────────
        public async Task<WordPressPost?> GetPostBySlugAsync(string slug, CancellationToken ct)
        {
            var url = $"{WordpresserConstants.WordPressApiUrl}/{WordpresserConstants.WordPressPostType}?slug={slug}&_fields=id,slug,modified,link,featured_media";
            try
            {
                var jwt = await EnsureJwtAsync(ct);
                using var client  = CreateAuthClient(jwt);
                var json   = await client.GetStringAsync(url, ct);
                var posts  = JsonSerializer.Deserialize<List<WpPostJson>>(json);

                if (posts == null || posts.Count == 0) return null;

                var p = posts[0];
                return new WordPressPost
                {
                    Id           = p.id,
                    Slug         = p.slug ?? "",
                    DateModified = DateTime.TryParse(p.modified, out var dt) ? dt : DateTime.MinValue,
                    Link         = p.link ?? "",
                    FeaturedMedia = p.featured_media
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[WP] GetPostBySlug failed for slug={slug}");
                return null;
            }
        }

        // ── Create new post ───────────────────────────────────────────────────────
        public async Task<WordPressPost?> CreatePostAsync(
            ArticleContent article,
            int? featuredMediaId,
            CancellationToken ct)
        {
            var url     = $"{WordpresserConstants.WordPressApiUrl}/{WordpresserConstants.WordPressPostType}";
            var payload = BuildPayload(article, featuredMediaId, "publish");

            _logger.LogInformation($"[WP] Creating post: {article.Title}");

            var jwt = await EnsureJwtAsync(ct);
            return await SendPostRequestAsync(HttpMethod.Post, url, payload, jwt, ct);
        }

        // ── Update existing post ──────────────────────────────────────────────────
        public async Task<WordPressPost?> UpdatePostAsync(
            int postId,
            ArticleContent article,
            int? featuredMediaId,
            CancellationToken ct)
        {
            var url     = $"{WordpresserConstants.WordPressApiUrl}/{WordpresserConstants.WordPressPostType}/{postId}";
            var payload = BuildPayload(article, featuredMediaId, "publish");

            _logger.LogInformation($"[WP] Updating post id={postId}: {article.Title}");

            var jwt = await EnsureJwtAsync(ct);
            return await SendPostRequestAsync(HttpMethod.Put, url, payload, jwt, ct);
        }

        // ── Upload image to WP Media Library ──────────────────────────────────────
        public async Task<int?> UploadFeaturedImageAsync(
            string imagePath,
            string companyName,
            CancellationToken ct)
        {
            if (!File.Exists(imagePath))
            {
                _logger.LogWarning($"[WP] Image not found: {imagePath}");
                return null;
            }

            var url      = $"{WordpresserConstants.WordPressApiUrl}/media";
            var fileName = Path.GetFileName(imagePath);

            try
            {
                var jwt = await EnsureJwtAsync(ct);
                using var client  = CreateAuthClient(jwt);
                var imageBytes  = await File.ReadAllBytesAsync(imagePath, ct);
                var fileContent = new ByteArrayContent(imageBytes);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");

                using var form = new MultipartFormDataContent();
                form.Add(fileContent, "file", fileName);
                form.Add(new StringContent($"{companyName} Stock Analysis Featured Image"), "title");
                form.Add(new StringContent($"SEO optimized stock chart image for {companyName} multibagger analysis"), "alt_text");

                var response = await client.PostAsync(url, form, ct);
                var json     = await response.Content.ReadAsStringAsync(ct);

                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                {
                    var snippet = json.Length > 300 ? json[..300] + "…" : json;
                    _logger.LogError($"[WP] AUTHENTICATION FAILED ({(int)response.StatusCode}) on media upload — check Application Password for user '{WordpresserConstants.WordPressUsername}'.");
                    _logger.LogError($"[WP] Response: {snippet}");
                    return null;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var snippet = json.Length > 300 ? json[..300] + "…" : json;
                    _logger.LogError($"[WP] Media upload {(int)response.StatusCode} {response.StatusCode}: {snippet}");
                    return null;
                }

                using var doc = JsonDocument.Parse(json);
                var mediaId = doc.RootElement.GetProperty("id").GetInt32();
                _logger.LogInformation($"[WP] Image uploaded, media_id={mediaId}");
                return mediaId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[WP] UploadFeaturedImage failed for {imagePath}");
                return null;
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────────

        private async Task<string?> EnsureJwtAsync(CancellationToken ct)
        {
            if (_cachedJwt != null && DateTime.UtcNow < _jwtExpiry)
                return _cachedJwt;

            var password = WordpresserConstants.WordPressAppPassword.Decrypt().Trim();
            if (string.IsNullOrWhiteSpace(password))
            {
                _logger.LogError("[WP] WordPressPassword_Encrypted is not set — cannot fetch JWT token.");
                return null;
            }

            var url = $"{WordpresserConstants.WordPressBaseUrl}/wp-json/jwt-auth/v1/token";
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            var body = JsonSerializer.Serialize(new
            {
                username = WordpresserConstants.WordPressUsername,
                password
            });
            var response = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"), ct);
            var json     = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError($"[WP] JWT token fetch failed ({(int)response.StatusCode}): {json[..Math.Min(300, json.Length)]}");
                return null;
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("token", out var tokenProp))
            {
                _logger.LogError($"[WP] JWT response missing 'token' field: {json[..Math.Min(300, json.Length)]}");
                return null;
            }

            _cachedJwt  = tokenProp.GetString();
            _jwtExpiry  = DateTime.UtcNow.AddDays(6); // WP JWT Auth plugin default is 7 days; refresh a day early
            _logger.LogInformation($"[WP] JWT token fetched and cached (expires ~{_jwtExpiry:yyyy-MM-dd}).");
            return _cachedJwt;
        }

        private static object BuildPayload(ArticleContent article, int? featuredMediaId, string status)
        {
            var payload = new Dictionary<string, object>
            {
                ["title"]   = article.Title,
                ["slug"]    = article.Slug,
                ["content"] = article.HtmlContent,
                ["status"]  = status,
                ["meta"]    = new Dictionary<string, string>
                {
                    ["_yoast_wpseo_metadesc"] = article.MetaDescription,
                    ["_yoast_wpseo_title"]    = article.Title
                }
            };

            if (featuredMediaId.HasValue)
                payload["featured_media"] = featuredMediaId.Value;

            return payload;
        }

        private async Task<WordPressPost?> SendPostRequestAsync(
            HttpMethod method,
            string url,
            object payload,
            string? jwtToken,
            CancellationToken ct)
        {
            const int maxRetries = 4;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                using var client  = CreateAuthClient(jwtToken);
                var jsonBody = JsonSerializer.Serialize(payload);
                var content  = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                var request  = new HttpRequestMessage(method, url) { Content = content };
                var response = await client.SendAsync(request, ct);
                var body     = await response.Content.ReadAsStringAsync(ct);
                var snippet  = body.Length > 300 ? body[..300] + "…" : body;

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    if (attempt == maxRetries)
                        throw new Exception($"WP API {method} — rate-limited (429) after {maxRetries} attempts. Try again later.");

                    var retryAfter = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(60 * attempt);
                    _logger.LogWarning($"[WP] 429 rate-limited — waiting {retryAfter.TotalSeconds:F0}s (attempt {attempt}/{maxRetries})...");
                    await Task.Delay(retryAfter, ct);
                    continue;
                }

                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                {
                    _logger.LogError($"[WP] AUTHENTICATION FAILED ({(int)response.StatusCode}) — verify that WordPressAppPassword_Encrypted holds a valid Application Password (WP Admin → Users → Profile → Application Passwords) for user '{WordpresserConstants.WordPressUsername}'.");
                    _logger.LogError($"[WP] Response: {snippet}");
                    throw new Exception($"WP API authentication failed ({(int)response.StatusCode}). Regenerate the Application Password and re-encrypt it in WordpresserConstants.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError($"[WP] {method} {(int)response.StatusCode} {response.StatusCode} → {url}");
                    _logger.LogError($"[WP] Response: {snippet}");
                    throw new Exception($"WP API {method} {(int)response.StatusCode} {response.StatusCode}: {snippet}");
                }

                using var doc  = JsonDocument.Parse(body);
                var root = doc.RootElement;

                return new WordPressPost
                {
                    Id           = root.GetProperty("id").GetInt32(),
                    Slug         = root.TryGetProperty("slug", out var s) ? s.GetString() ?? "" : "",
                    DateModified = DateTime.TryParse(
                        root.TryGetProperty("modified", out var m) ? m.GetString() : null, out var dt)
                        ? dt : DateTime.Now,
                    Link = root.TryGetProperty("link", out var l) ? l.GetString() ?? "" : ""
                };
            }

            throw new Exception($"WP API {method} {url} — exhausted {maxRetries} retries.");
        }

        private HttpClient CreateAuthClient(string? jwtToken = null)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(60);

            if (!string.IsNullOrWhiteSpace(jwtToken))
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", jwtToken);

            return client;
        }

        // ── JSON deserialization helpers ──────────────────────────────────────────
#pragma warning disable IDE1006
        private class WpPostJson
        {
            public int     id             { get; set; }
            public string? slug           { get; set; }
            public string? modified       { get; set; }
            public string? link           { get; set; }
            public int?    featured_media { get; set; }
        }
#pragma warning restore IDE1006
    }
}
