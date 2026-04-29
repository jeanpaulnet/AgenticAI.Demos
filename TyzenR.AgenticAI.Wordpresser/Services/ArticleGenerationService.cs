using System.Text.Json;

namespace TyzenR.AgenticAI.Wordpresser.Services
{
    public class ArticleContent
    {
        public string CompanyName     { get; set; } = "";
        public string Slug            { get; set; } = "";
        public string Title           { get; set; } = "";
        public string MetaDescription { get; set; } = "";
        public string HtmlContent     { get; set; } = "";
    }

    public class ArticleGenerationService
    {
        private readonly ILogger<ArticleGenerationService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public ArticleGenerationService(
            ILogger<ArticleGenerationService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _logger          = logger;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<ArticleContent> GenerateArticleAsync(string companyName, string screenerUrl, CancellationToken ct)
        {
            _logger.LogInformation($"[ARTICLE] Generating SEO article for: {companyName}");

            var slug    = ToSlug(companyName);
            var year    = DateTime.Now.Year;
            var freeUrl = string.Format(WordpresserConstants.FreeMultibaggerUrlTemplate, slug);

            var prompt = BuildPrompt(companyName, slug, year, freeUrl, screenerUrl);

            try
            {
                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(180);
                client.DefaultRequestHeaders.Add("x-api-key", WordpresserConstants.ClaudeApiKey);
                client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

                var requestBody = new
                {
                    model      = WordpresserConstants.ClaudeModel,
                    max_tokens = WordpresserConstants.ClaudeMaxTokens,
                    messages   = new[] { new { role = "user", content = prompt } }
                };

                var response = await client.PostAsync(
                    "https://api.anthropic.com/v1/messages",
                    new StringContent(
                        JsonSerializer.Serialize(requestBody),
                        System.Text.Encoding.UTF8,
                        "application/json"),
                    ct);

                var json = await response.Content.ReadAsStringAsync(ct);

                using var doc  = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("error", out var err))
                    throw new Exception($"Claude API error: {err.GetProperty("message").GetString()}");

                var rawText = root.GetProperty("content")[0].GetProperty("text").GetString()!.Trim();

                // Strip markdown fences if present
                if (rawText.StartsWith("```")) rawText = rawText[rawText.IndexOf('{')..];
                if (rawText.EndsWith("```"))   rawText = rawText[..(rawText.LastIndexOf('}') + 1)];

                using var resultDoc = JsonDocument.Parse(rawText);
                var result = resultDoc.RootElement;

                var article = new ArticleContent
                {
                    CompanyName     = companyName,
                    Slug            = slug,
                    Title           = result.GetProperty("title").GetString()!,
                    MetaDescription = result.GetProperty("meta").GetString()!,
                    HtmlContent     = result.GetProperty("html").GetString()!
                };

                _logger.LogInformation($"[ARTICLE] Generated: \"{article.Title}\"");
                return article;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[ARTICLE] Generation failed for {companyName}");
                throw;
            }
        }

        private static string BuildPrompt(string companyName, string slug, int year, string freeUrl, string screenerUrl)
        {
            var screenerLine = string.IsNullOrWhiteSpace(screenerUrl)
                ? ""
                : $"\nScreener Data URL: {screenerUrl}";

            return $$$"""
                You are a SEBI-registered investment research analyst writing a deep-dive stock research article for Futurecaps.com.

                Company: {{{companyName}}}
                Year: {{{year}}}
                Slug: {{{slug}}}
                Free Multibagger URL: {{{freeUrl}}}
                Intrinsic Value Calculator: {{{WordpresserConstants.IntrinsicValueUrl}}}{{{screenerLine}}}

                Write a comprehensive, humanified, SEO-optimized stock research article. The tone should be warm, engaging, and trustworthy — like a knowledgeable friend explaining a stock opportunity.
                If a Screener Data URL is provided above, use it as a reference for real financial data (PE, PB, ROE, ROCE, D/E, promoter holding, revenue/profit CAGR) when filling the Value Investing Snapshot table.

                STRICT RULES:
                - Title: max 20 words, include company name + "multibagger stock" + year + "analysis"
                - Meta description: exactly 50 words, include: company name, multibagger, value investing, {{{year}}}
                - Article: minimum 1000 words of real, researched HTML content
                - Use emojis throughout to keep it friendly (📊 💰 🚀 ✅ ⚠️ 🔴 💡 🏆 etc.)
                - Use <strong>, <span style="color:#..."> for emphasis and color
                - Use clean, semantic HTML (no inline scripts, no external CSS links)

                ARTICLE SECTIONS (in order, use H1 for company name, H2 for each section):
                1. H1: {{{companyName}}} (company name only, with an appropriate emoji)
                2. H2: 📋 About {{{companyName}}} — 200 words about the company, what it does, history, market position
                3. H2: 🚀 Expansion Plans — 300 words based on what an annual report would likely disclose: new capacities, geographies, products
                4. H2: ✅ Key Positives — 300 words as bullet list (<ul><li>), strong business moat points
                5. H2: ⚠️ Key Concerns — 100 words as bullet list (<ul><li>)
                6. H2: 🔴 Risk Factors — key risks as bullet list (<ul><li>), from an annual report perspective
                7. H2: 📊 Value Investing Snapshot
                   - HTML table with these metrics with color-coded rows:
                     PE Ratio, PB Ratio, Intrinsic Value (₹), D/E Ratio, ROE (%), ROCE (%), Revenue CAGR (3Y), Profit CAGR (3Y), Promoter Holdings (%), Pledging (%)
                   - Add a legend below the table:
                     🟢 Green = Strong/Attractive, 🟡 Yellow = Moderate, 🔴 Red = Weak/Caution
                   - Color the metric rows based on typical good/moderate/weak values:
                     Green rows: ROE>15%, ROCE>15%, low Pledging<5%, Promoter>50%, negative D/E or <0.5
                     Yellow rows: moderate PE, moderate PB
                     Red rows: high Pledging, negative CAGR, high D/E
                   - Use realistic estimated values for the company (note these are estimates, add a disclaimer)
                8. H2: 🏆 About Futurecaps — 100 words about Futurecaps as a SEBI-registered investment advisor, trusted by thousands of retail investors for multibagger stock research
                9. H2: 💡 About Value Investing — 100 words about value investing principles, include a link: <a href="{{{WordpresserConstants.IntrinsicValueUrl}}}" style="color:#27ae60;font-weight:bold;">Futurecaps Intrinsic Value Calculator</a>
                10. Big CTA section at the very end:
                    <div style="background:linear-gradient(135deg,#1a472a,#27ae60);padding:40px;text-align:center;border-radius:16px;margin:40px 0;">
                      <h2 style="color:#fff;font-size:2em;margin-bottom:10px;">🎁 Get FREE Multibagger Stock!</h2>
                      <p style="color:#d4f5e2;font-size:1.1em;margin-bottom:25px;">Join thousands of smart investors. Get our expertly researched FREE multibagger stock recommendation — absolutely free!</p>
                      <a href="{{{freeUrl}}}" style="background:#fff;color:#1a472a;padding:18px 45px;border-radius:50px;font-weight:bold;font-size:1.2em;text-decoration:none;display:inline-block;box-shadow:0 4px 15px rgba(0,0,0,0.3);">🚀 Claim Your FREE Multibagger Now →</a>
                    </div>

                Return ONLY a valid JSON object with exactly these three fields — no markdown, no preamble:
                {{
                    "title": "company name multibagger stock {{{year}}} analysis with strong growth",
                    "meta": "exactly 50-word meta description with {{{companyName}}}, multibagger, value investing, {{{year}}} keywords",
                    "html": "complete HTML article content as a single escaped JSON string — all the sections above, clean HTML, no doctype, no <html>/<body> tags"
                }}
                """;
        }

        public static string ToSlug(string companyName) =>
            companyName.ToLower()
                       .Replace(" ", "-")
                       .Replace("&", "and")
                       .Replace(".", "")
                       .Replace(",", "")
                       .Replace("'", "")
                       .Replace("/", "-")
                       .Trim('-');
    }
}
