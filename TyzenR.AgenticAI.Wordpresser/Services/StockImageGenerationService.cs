using System.Net.Http.Headers;
using SkiaSharp;
using TyzenR.Publisher.Shared;

namespace TyzenR.AgenticAI.Wordpresser.Services
{
    /// <summary>
    /// Generates a stock-themed featured image via Stability AI for a given company.
    /// Uses /v2beta/stable-image/generate/core (16:9 landscape for blog posts).
    /// </summary>
    public class StockImageGenerationService
    {
        private readonly ILogger<StockImageGenerationService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public StockImageGenerationService(
            ILogger<StockImageGenerationService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _logger          = logger;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<string?> GenerateCompanyImageAsync(
            string companyName,
            string outputDir,
            CancellationToken ct)
        {
            Directory.CreateDirectory(outputDir);

            var slug      = ArticleGenerationService.ToSlug(companyName);
            var outputPath = Path.Combine(outputDir, $"{slug}.png");

            if (File.Exists(outputPath))
            {
                _logger.LogInformation($"[IMG] Reusing existing image: {outputPath}");
                return outputPath;
            }

            var prompt = BuildImagePrompt(companyName);
            _logger.LogInformation($"[IMG] Generating featured image for: {companyName}");

            try
            {
                await GenerateImageAsync(prompt, outputPath, ct);
                OverlayText(outputPath, companyName);
                _logger.LogInformation($"[IMG] Saved with overlay: {outputPath}");
                return outputPath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"[IMG] Failed to generate image for {companyName}");
                return null;
            }
        }

        private static string BuildImagePrompt(string companyName) =>
            $"Professional stock market investment illustration for {companyName} India, " +
            "rising stock chart with green upward arrows, Indian Rupee symbol, " +
            "modern corporate office background, bull market, wealth creation, " +
            "financial growth, clean professional design, blue and green color scheme, " +
            "high quality, 4K, editorial style photography";

        private static void OverlayText(string imagePath, string companyName)
        {
            var imageBytes = File.ReadAllBytes(imagePath);

            using var bitmap = SKBitmap.Decode(imageBytes);
            using var canvas = new SKCanvas(bitmap);

            float w = bitmap.Width;
            float h = bitmap.Height;

            // ── Semi-transparent dark bar at the bottom ───────────────────────────
            var barHeight = h * 0.18f;
            using var barPaint = new SKPaint
            {
                Color   = new SKColor(0, 0, 0, 180),
                IsAntialias = true
            };
            canvas.DrawRect(0, h - barHeight, w, barHeight, barPaint);

            // ── Line 1: "{CompanyName} Multibagger Analysis" ──────────────────────
            var line1 = $"{companyName} Multibagger Analysis";
            using var titlePaint = new SKPaint
            {
                Color       = SKColors.White,
                IsAntialias = true,
                TextSize    = h * 0.072f,
                FakeBoldText = true,
                TextAlign   = SKTextAlign.Center
            };
            // Auto-shrink if too wide
            while (titlePaint.MeasureText(line1) > w * 0.92f && titlePaint.TextSize > 14)
                titlePaint.TextSize -= 1;

            canvas.DrawText(line1, w / 2f, h - barHeight + barHeight * 0.42f, titlePaint);

            // ── Line 2: "by Futurecaps" ───────────────────────────────────────────
            using var subPaint = new SKPaint
            {
                Color       = new SKColor(180, 230, 180),   // soft green
                IsAntialias = true,
                TextSize    = h * 0.048f,
                TextAlign   = SKTextAlign.Center
            };
            canvas.DrawText("by Futurecaps", w / 2f, h - barHeight + barHeight * 0.78f, subPaint);

            // ── Save back ─────────────────────────────────────────────────────────
            using var output = File.OpenWrite(imagePath);
            bitmap.Encode(output, SKEncodedImageFormat.Png, 100);
        }

        private async Task GenerateImageAsync(string prompt, string outputPath, CancellationToken ct)
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(120);

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.stability.ai/v2beta/stable-image/generate/core");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", WordpresserConstants.StabilityApiKey_Encrypted.Decrypt());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));

            // Build raw multipart to ensure exact wire format Stability AI expects
            var boundary = "StabilityBoundary" + Guid.NewGuid().ToString("N");
            var fields = new (string Name, string Value)[]
            {
                ("prompt",        prompt),
                ("aspect_ratio",  "16:9"),
                ("output_format", "png"),
            };

            var bodyBuilder = new System.Text.StringBuilder();
            foreach (var (name, value) in fields)
            {
                bodyBuilder.Append($"--{boundary}\r\n");
                bodyBuilder.Append($"Content-Disposition: form-data; name=\"{name}\"\r\n");
                bodyBuilder.Append("\r\n");
                bodyBuilder.Append($"{value}\r\n");
            }
            bodyBuilder.Append($"--{boundary}--\r\n");

            var bodyBytes = System.Text.Encoding.UTF8.GetBytes(bodyBuilder.ToString());
            var content   = new ByteArrayContent(bodyBytes);
            content.Headers.TryAddWithoutValidation(
                "Content-Type", $"multipart/form-data; boundary={boundary}");

            request.Content = content;

            var response = await client.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                throw new HttpRequestException($"Stability AI {(int)response.StatusCode}: {errorBody}");
            }

            var imageBytes = await response.Content.ReadAsByteArrayAsync(ct);
            await File.WriteAllBytesAsync(outputPath, imageBytes, ct);
        }
    }
}
