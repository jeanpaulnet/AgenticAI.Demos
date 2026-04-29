using System.Text.RegularExpressions;
using System.Xml.Linq;
using TyzenR.Publisher;

public class AiEmailGenerator
{
    // ── Host this GIF on any CDN / S3 / your web server and put the URL here ──
    // Gmail BLOCKS base64 data: URIs in <img> and clips messages over ~102 KB.
    // Serving from a URL fixes both problems in one change.
    private const string BannerUrl =
        "https://investor.futurecaps.com/marketing/ai_is_future.gif";

    public record NewsLink(string Title, string Url, string Description);

    public async Task<string> GetHtmlEmailAsync() // Never pass customer name, email here - as gets reused
    {
        string unsubscribeUrl = "https://webapi.tyzenr.com/subscriber/unsubscribe/%customerEmail%";

        var news = await GetGoogleNewsAsync("artificial intelligence india", 5);

        var newsRows = new System.Text.StringBuilder();
        foreach (var link in news)
        {
            newsRows.Append($"""
                <tr>
                  <td style="padding:10px 0;border-bottom:1px solid #e8e8e8;">
                    <a href="{link.Url}"
                       style="font-size:15px;font-weight:700;color:#6c3fe0;text-decoration:none;">
                      {link.Title}
                    </a><br>
                    <span style="font-size:13px;color:#666;">{link.Description}</span>
                  </td>
                </tr>
                """);
        }

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width,initial-scale=1">
            </head>
            <body style="margin:0;padding:0;background:#767675;font-family:'Segoe UI',Arial,sans-serif;">
              <table width="100%" cellpadding="0" cellspacing="0" style="background:#f4f6fb;">
                <tr><td align="center" style="padding:32px 12px;">
                  <table width="620" cellpadding="0" cellspacing="0"
                         style="max-width:620px;background:#fff;border-radius:12px;
                                overflow:hidden;box-shadow:0 4px 24px rgba(0,0,0,.10);">

                    <!-- BANNER - hosted URL keeps email well under Gmail 102 KB clip limit -->
                    <tr>
                      <td>
                        <img src="{BannerUrl}" alt="AI is the Future"
                             width="620" style="display:block;width:100%;height:auto;" />
                      </td>
                    </tr>

                    <!-- HEADING -->
                    <tr>
                      <td style="padding:32px 36px 8px;">
                        <h1 style="margin:0;font-size:26px;font-weight:800;color:#1a1a2e;">
                          Hi %Investor%,
                        </h1>
                        <h2 style="margin:8px 0 0;font-size:22px;font-weight:700;color:#6c3fe0;">
                          Why AI is the Future?
                        </h2>
                        <p style="margin:12px 0 0;font-size:15px;color:#555;line-height:1.7;">
                          AI isn't just a trend — it's the most transformative force of our
                          lifetime. Here's why you cannot afford to ignore it:
                        </p>
                      </td>
                    </tr>

                    <!-- 3 BULLET POINTS -->
                    <tr>
                      <td style="padding:20px 36px 28px;">
                        <table width="100%" cellpadding="0" cellspacing="0">
                          <tr>
                            <td style="padding:10px 0;vertical-align:top;width:40px;font-size:26px;">🚀</td>
                            <td style="padding:10px 0 10px 10px;vertical-align:top;">
                              <strong style="color:#1a1a2e;">AI Automates Everything</strong><br>
                              <span style="font-size:14px;color:#555;">From accounting to customer support,
                              AI eliminates repetitive tasks — freeing humans for high-value work.</span>
                            </td>
                          </tr>
                          <tr>
                            <td style="padding:10px 0;vertical-align:top;font-size:26px;">📈</td>
                            <td style="padding:10px 0 10px 10px;vertical-align:top;">
                              <strong style="color:#1a1a2e;">AI Drives Exponential Economic Growth</strong><br>
                              <span style="font-size:14px;color:#555;">India alone has attracted $400B+ in AI
                              &amp; data-center investments. Early adopters capture outsized market share.</span>
                            </td>
                          </tr>
                          <tr>
                            <td style="padding:10px 0;vertical-align:top;font-size:26px;">🌐</td>
                            <td style="padding:10px 0 10px 10px;vertical-align:top;">
                              <strong style="color:#1a1a2e;">AI Is the New Electricity</strong><br>
                              <span style="font-size:14px;color:#555;">Just as electricity powered the
                              industrial revolution, AI powers the intelligence revolution — transforming
                              every industry from healthcare to finance.</span>
                            </td>
                          </tr>
                        </table>
                      </td>
                    </tr>

                   <section style="padding: 2rem 0; font-family: sans-serif;">
                      <div style="display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin-bottom: 20px;">

                        <a href="https://investor.futurecaps.com/docs/Top_10_AI_Stocks_India_2026.pdf"
                           target="_blank" rel="noopener"
                           style="display: block; border-radius: 12px; overflow: hidden; border: 1px solid #e5e7eb; cursor: pointer; text-decoration: none;">
                          <img src="https://futurecaps.com/wp-content/uploads/2026/04/ai1.jpg"
                               alt="Top 10 AI Stocks India — preview 1"
                               style="width: 100%; height: auto; display: block;" />
                        </a>

                        <a href="https://investor.futurecaps.com/docs/Top_10_AI_Stocks_India_2026.pdf"
                           target="_blank" rel="noopener"
                           style="display: block; border-radius: 12px; overflow: hidden; border: 1px solid #e5e7eb; cursor: pointer; text-decoration: none;">
                          <img src="https://futurecaps.com/wp-content/uploads/2026/04/ai2.jpg"
                               alt="Top 10 AI Stocks India — preview 2"
                               style="width: 100%; height: auto; display: block;" />
                        </a>

                      </div>

                      <a href="https://investor.futurecaps.com/docs/Top_10_AI_Stocks_India_2026.pdf"
                         target="_blank" rel="noopener"
                         style="display: block; width: 100%; box-sizing: border-box; padding: 14px 0; text-align: center; background: #1a1a2e; color: #ffffff; font-size: 15px; font-weight: 500; border-radius: 8px; text-decoration: none;">
                        ⬇ Get Top 10 AI Stocks India
                      </a>
                    </section>

                    <!-- NEWS LINKS -->
                    <tr>
                      <td style="padding:0 36px 8px;">
                        <hr style="border:none;border-top:2px solid #f0f0f0;margin:0 0 20px;" />
                        <h3 style="margin:0 0 12px;font-size:17px;font-weight:700;color:#1a1a2e;">
                          🗞 Latest AI &amp; Data Center News — India
                        </h3>
                        <table width="100%" cellpadding="0" cellspacing="0">
                          {newsRows}
                        </table>
                      </td>
                    </tr>

                    <!-- FOOTER -->
                    <tr>
                      <td style="background:#1a1a2e;padding:20px 36px;text-align:center;">
                        <p style="margin:0;font-size:12px;color:#aaa;">
                          © {System.DateTime.UtcNow.Year} Futurecaps &nbsp;·&nbsp;
                          <a href="{unsubscribeUrl}"
                             style="color:#aaa;text-decoration:none;">Unsubscribe</a>
                        </p>
                      </td>
                    </tr>

                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    // Swap stub for live NewsAPI call when you have an API key:
    // GET https://newsapi.org/v2/everything?q=AI+data+center+India&pageSize=3&apiKey=YOUR_KEY
    private Task<List<NewsLink>> FetchAiNewsLinksAsync() // DUMMY
    {
        return Task.FromResult(new System.Collections.Generic.List<NewsLink>
        {
            new("Adani to Invest $100 Billion in AI Data Centers",
                "https://www.cnbc.com/2026/02/17/india-adani-ai-data-centers-investment.html",
                "Adani Group targets the world's largest renewable-powered integrated data-center platform."),

            new("OpenAI Taps Tata for 100 MW AI Data Center in India",
                "https://techcrunch.com/2026/02/18/openai-taps-tata-for-100mw-ai-data-center-capacity-in-india-eyes-1gw/",
                "OpenAI's Stargate project lands in India with TCS HyperVault as its first partner outside the US."),

            new("India Budget 2026: Tax Holiday Fuels Data Center & AI Stocks",
                "https://www.whalesbook.com/news/English/tech/India-Budget-2026-Fuels-Data-Center-AI-Stocks/697f035e691065341e448cb5",
                "Finance Minister offers a tax holiday until 2047 for foreign firms building data centers in India."),
        });
    }

    public async Task<List<NewsLink>> GetGoogleNewsAsync(string query, int count = 3)
    {
        var encodedQuery = Uri.EscapeDataString(query);
        var url = $"https://news.google.com/rss/search?q={encodedQuery}&hl=en-US&gl=US&ceid=US:en";

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");

        var xml = await client.GetStringAsync(url);
        var doc = XDocument.Parse(xml);

        var items = doc.Descendants("item")
            .Take(count)
            .Select(item => new
            {
                Title = item.Element("title")?.Value ?? string.Empty,
                Link = item.Element("link")?.Value ?? string.Empty,
                RawDesc = item.Element("description")?.Value ?? string.Empty
            })
            .ToList();

        var tasks = items.Select(async item =>
        {
            var plain = System.Net.WebUtility.HtmlDecode(
                Regex.Replace(item.RawDesc, "<.*?>", string.Empty).Trim()
            );

            var summary = await SummarizeToHtmlAsync(item.Title, plain);
            return new NewsLink(item.Title, item.Link, string.Empty); // api key error
        });

        return (await Task.WhenAll(tasks)).ToList();
    }

    private async Task<string> SummarizeToHtmlAsync(string title, string rawText)
    {
        var prompt = $"""
        You are a news summarizer. Given the article title and snippet below, write a summary in exactly ~50 words.
        Return ONLY a single HTML <p> tag with the summary inside. No markdown, no extra tags, no preamble.

        Title: {title}
        Snippet: {rawText}
        """;

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("x-api-key", PublisherConstants.ClaudeCodeApiKey);
        client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

        var request = new
        {
            model = "claude-sonnet-4-20250514",
            max_tokens = 200,
            messages = new[] { new { role = "user", content = prompt } }
        };

        var response = await client.PostAsync(
            "https://api.anthropic.com/v1/messages",
            new StringContent(
                System.Text.Json.JsonSerializer.Serialize(request),
                System.Text.Encoding.UTF8,
                "application/json"
            )
        );

        var json = await response.Content.ReadAsStringAsync();

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;

            // surface API errors clearly
            if (root.TryGetProperty("error", out var error))
                return $"<p>API error: {error.GetProperty("message").GetString()}</p>";

            if (root.TryGetProperty("content", out var content) &&
                content.GetArrayLength() > 0 &&
                content[0].TryGetProperty("text", out var text))
            {
                return text.GetString() ?? "<p>No summary available.</p>";
            }

            return $"<p>Unexpected response: {json}</p>";
        }
        catch (Exception ex)
        {
            return $"<p>Parse error: {ex.Message}</p>";
        }
    }
}
