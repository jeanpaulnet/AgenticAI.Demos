using Anthropic;
using Anthropic.Models.Messages;
using System.Text.RegularExpressions;
using TyzenR.Publisher.Shared;

/// <summary>
/// Generates a branded "War Times" market alert HTML email for FutureCaps.
///
/// HTML layout:
///   [War Banner GIF – embedded as base64, no external URL needed]
///   [AI-generated market alert content]
///   [🚀 Get Free Multibagger CTA button]
///   [Footer – brand, email, WhatsApp, unsubscribe]
///
/// Prerequisites:
///   dotnet add package Anthropic
///   Set env var: ANTHROPIC_API_KEY=sk-ant-...
/// </summary>
public class DynamicEmailGeneratorOld // War time
{
    private readonly AnthropicClient _client;


    // ── Constructor ──────────────────────────────────────────────────────────
    /// <summary>Reads ANTHROPIC_API_KEY from the environment automatically.</summary>
    public DynamicEmailGeneratorOld() => _client = new AnthropicClient(new Anthropic.Core.ClientOptions()
    {
        ApiKey = SharedUtility.Decrypt("9rr0zt0mFZ7HgJHQn2RAxlLtEFiDEPeCdzxD7CM0cp/lCxqYO5bezOOsJ0SmL8sB9lKwdx9tXwcJXizW6qbIHMchHQGILptwOUvJ34dnT1jtDzeu04ndYr7I9Z8o4gFT4gvQcoK39CI/8NBtloGZy8uwfHbzR5/G6amfBq9AELWQtQzKfi7ld8FFcnDbCPAfCGBLou2ZmT1ehEkD5VWmRA8u733d91LEmr63iJ7xD6GKZW/vaHf5wwoPol6+lBNeOtq4LqZPdbYcBIGOFkHMhJ8Blpo4Y0C4U9He1AYioho=") // key2
    });

    /// <summary>Supply an API key explicitly (useful for DI / testing).</summary>

    // ── Main method ──────────────────────────────────────────────────────────

    /// <summary>
    /// Calls the Claude API to generate war-times market content,
    /// then returns a complete, stand-alone branded HTML email string
    /// ready to pipe into your email sender.
    /// </summary>
    /// <param name="customer">Subscriber whose email appears in the footer.</param>
    /// <param name="additionalContext">
    ///   Optional extra context (e.g. live Nifty levels, sector names) injected
    ///   into the Claude prompt so the content stays topical.
    /// </param>
    public async Task<string> GenerateWarTimesEmailAsync(
        string? additionalContext = null)
    {
        // ── 1. Ask Claude for the email body (HTML fragments only) ───────────
        string systemPrompt = @"
You are a SEBI-registered research analyst at Futurecaps, India's leading
multibagger research platform.  Write exclusively for Indian retail investors.

Rules:
- Use Indian market context: NSE/BSE, Nifty 50, Sensex, FII/DII flows,
  RBI policy, SEBI guidelines, ₹/lakhs/crores.
- Current theme: geopolitical tensions / ""war times"" and their impact on
  Indian equity markets, commodities (crude oil, gold), and safe-haven assets.
- Tone: urgent but measured — inform and reassure, never panic.
- Format: clean HTML fragments only — use <h2>, <h3>, <p>, <ul>, <li>,
  <strong>, <em>.  Do NOT include <html>, <head>, <body>, or <style> tags.
- End with a 2-sentence SEBI disclaimer in a <p class=""disclaimer""> tag.";

        string userPrompt = $@"
Write a concise ""War Times Market Alert"" email body for Indian investors.
Cover:
1. How current geopolitical tensions are impacting Nifty/Sensex and key sectors
2. Asset classes to watch: defence stocks, gold, crude oil, FMCG
3. What retail investors should do (SIP discipline, avoid panic selling)
4. One actionable insight for portfolio protection
{(additionalContext is not null ? $"\nExtra context:\n{additionalContext}" : "")}

Format as HTML fragments (h2 / p / ul).  Keep it under 350 words.";

        var parameters = new MessageCreateParams
        {
            Model = "claude-sonnet-4-6",
            MaxTokens = 1000,
            System = systemPrompt,
            Messages =
            [
                new() { Role = Role.User, Content = userPrompt }
            ]
        };

        var response = await _client.Messages.Create(parameters);
        string aiBody = "Hello {Investor}, ".Bold().Break() + ExtractText(response);

        // ── 2. Wrap in branded HTML ──────────────────────────────────────────
        return BuildHtmlEmail(aiBody);
    }

    // ── HTML builder ─────────────────────────────────────────────────────────

    /// <summary>
    /// Wraps any HTML body fragment in the complete FutureCaps branded email
    /// layout: War Banner → Content → CTA button → Footer.
    ///
    /// Can also be called directly with pre-built content (e.g. from streaming).
    /// </summary>
    /// <param name="bodyHtmlFragment">Inner HTML produced by Claude (or hand-crafted).</param>
    /// <param name="customer">Subscriber whose email populates the footer.</param>
    public string BuildHtmlEmail(string bodyHtmlFragment)
    {
        string unsubscribeUrl =
            "https://webapi.tyzenr.com/subscriber/unsubscribe/%customerEmail%";

        return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <meta http-equiv=""X-UA-Compatible"" content=""IE=edge"" />
  <title>Futurecaps – War Times Market Alert</title>
  <style>
    /* ── Reset ── */
    * {{ box-sizing: border-box; margin: 0; padding: 0; }}
    body  {{ background: #f0f2f5; font-family: -apple-system, BlinkMacSystemFont,
             'Segoe UI', Roboto, Arial, sans-serif; color: #1a1a2e; }}

    /* ── Wrapper ── */
    .email-wrapper {{
      max-width: 900px;
      margin: 24px auto;
      background: #ffffff;
      border-radius: 12px;
      overflow: hidden;
      box-shadow: 0 4px 24px rgba(0,0,0,0.10);
    }}

    /* ── Banner ── */
    .banner a {{ display: block; line-height: 0; }}
    .banner img {{
      width: 100%;
      max-width: 900px;
      height: auto;
      display: block;
    }}

    /* ── Body content ── */
    .body-content {{
      padding: 32px 36px;
      line-height: 1.7;
      color: #1a1a2e;
    }}
    .body-content h2 {{
      font-size: 20px;
      font-weight: 700;
      color: #0d1b6e;
      margin: 24px 0 10px;
      border-left: 4px solid #ff6b00;
      padding-left: 12px;
    }}
    .body-content h3 {{
      font-size: 17px;
      font-weight: 600;
      color: #1a1a2e;
      margin: 20px 0 8px;
    }}
    .body-content p  {{ margin: 0 0 14px; font-size: 15px; }}
    .body-content ul {{ margin: 0 0 14px 20px; }}
    .body-content li {{ margin-bottom: 6px; font-size: 15px; }}
    .body-content strong {{ color: #0d1b6e; }}
    .body-content p.disclaimer {{
      margin-top: 28px;
      padding: 14px 16px;
      background: #fffbeb;
      border-left: 4px solid #f59e0b;
      border-radius: 6px;
      font-size: 12px;
      color: #78350f;
      line-height: 1.6;
    }}

    /* ── CTA section ── */
    .cta-section {{
      background: linear-gradient(135deg, #ff6b00 0%, #e85d04 100%);
      padding: 36px 36px;
      text-align: center;
    }}
    .cta-eyebrow {{
      font-size: 11px;
      font-weight: 700;
      letter-spacing: 1.5px;
      text-transform: uppercase;
      color: rgba(255,255,255,0.80);
      margin-bottom: 10px;
    }}
    .cta-headline {{
      font-size: 22px;
      font-weight: 800;
      color: #ffffff;
      margin-bottom: 8px;
      line-height: 1.3;
    }}
    .cta-sub {{
      font-size: 14px;
      color: rgba(255,255,255,0.85);
      margin-bottom: 24px;
    }}
    .cta-btn {{
      display: inline-block;
      background: #ffffff;
      color: #e85d04 !important;
      font-size: 16px;
      font-weight: 800;
      padding: 16px 40px;
      border-radius: 50px;
      text-decoration: none !important;
      letter-spacing: 0.3px;
      box-shadow: 0 4px 18px rgba(0,0,0,0.20);
      transition: transform 0.15s;
    }}
    .cta-btn:hover {{ transform: translateY(-2px); }}
    .cta-guarantee {{
      margin-top: 16px;
      font-size: 12px;
      color: rgba(255,255,255,0.75);
    }}

    /* ── Footer ── */
    .footer {{
      background: #0b0f1a;
      padding: 32px 36px;
      text-align: center;
      color: rgba(255,255,255,0.6);
    }}
    .footer-brand {{
      font-size: 18px;
      font-weight: 800;
      color: #ffffff;
      margin-bottom: 4px;
    }}
    .footer p  {{ font-size: 13px; margin: 6px 0; }}
    .footer a  {{ color: #60a5fa; text-decoration: none; }}
    .footer a:hover {{ text-decoration: underline; }}
    .footer hr {{
      border: none;
      border-top: 1px solid rgba(255,255,255,0.10);
      margin: 20px 0;
    }}
    .unsubscribe {{ margin-top: 16px; }}
    .unsubscribe p {{ font-size: 11px; color: rgba(255,255,255,0.35); }}
    .unsubscribe a {{ color: rgba(255,255,255,0.45); }}

    /* ── Mobile ── */
    @media (max-width: 600px) {{
      .email-wrapper {{ margin: 0; border-radius: 0; }}
      .body-content, .cta-section, .footer {{ padding: 24px 20px; }}
      .cta-headline {{ font-size: 18px; }}
      .cta-btn {{ padding: 14px 28px; font-size: 15px; }}
    }}
  </style>
</head>
<body>

<div class=""email-wrapper"">

  <!-- ══ BANNER ══ -->
  <div class=""banner"">
    <a href=""https://futurecaps.com/?ref=1-eml"" target=""_blank"" rel=""noopener"">
      <img src=""https://futurecaps.com/wp-content/uploads/2026/03/Futurecaps-War-Banner.gif""
           alt=""FutureCaps – We are in War Times now! All asset classes will undergo value corrosion. Backup your essentials.""
           width=""900"" />
    </a>
  </div>

  <!-- ══ AI-GENERATED BODY ══ -->
  <div class=""body-content"">
    {bodyHtmlFragment}

      <!-- ══ CTA BUTTON ══ -->
      <div class=""cta-section"">
        <div class=""cta-eyebrow"">🎯 Exclusive for Subscribers</div>
        <div class=""cta-headline"">Protect &amp; Grow Your Portfolio in War Times</div>
        <div class=""cta-sub"">
          Get our analysts' hand-picked multibagger picks — completely free, SEBI-compliant.
        </div>
        <a href=""https://futurecaps.com/free/?ref=1-eml""
           target=""_blank"" rel=""noopener""
           class=""cta-btn"">
          🚀 Get Free Data Center Multibagger
        </a>
        <div class=""cta-guarantee"">✅ 100% Free &nbsp;·&nbsp; No Credit Card &nbsp;·&nbsp; SEBI Compliant Research</div>
      </div>

  </div>

  <!-- ══ FOOTER ══ -->
  <div class=""footer"">
    <div class=""footer-brand"">📊 Futurecaps Stocks</div>
    <p>Your trusted partner in wealth creation</p>
    <p>Email: <a href=""mailto:contact@futurecaps.com"">contact@futurecaps.com</a></p>
    <p>
      <a href=""https://wa.me/918921672535"" target=""_blank"" rel=""noopener""
         style=""display:inline-flex;align-items:center;gap:6px;color:#25d366;text-decoration:none;font-weight:700;"">
        <img src=""https://upload.wikimedia.org/wikipedia/commons/6/6b/WhatsApp.svg""
             alt=""WhatsApp"" width=""20"" height=""20""
             style=""vertical-align:middle;"" />
        Chat on WhatsApp: 8921672535
      </a>
    </p>

    <hr />

    <div class=""unsubscribe"">
      <p>If you no longer wish to receive these emails, you can
         <a href=""{unsubscribeUrl}"">unsubscribe here</a>.
      </p>
      <p style=""margin-top: 10px; font-size: 10px;"">
        This email was sent to %customerEmail%
      </p>
    </div>
  </div>

</div><!-- /.email-wrapper -->

</body>
</html>";
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static string ExtractText(Message response)
    {
        // Official Anthropic C# SDK (v10+): ContentBlock exposes TryPickText()
        // to safely extract text without casting or JsonElement access.
        var sb = new System.Text.StringBuilder();
        foreach (var block in response.Content)
        {
            if (block.TryPickText(out var textBlock))
                sb.Append(textBlock.Text);
        }
        return sb.ToString().Trim();
    }

    /// <summary>Strips HTML tags — useful for plain-text email fallback.</summary>
    public static string StripTags(string html)
        => Regex.Replace(html, "<[^>]*>", " ")
                .Replace("&amp;", "&")
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&nbsp;", " ")
                .Replace("&#39;", "'")
                .Replace("&quot;", "\"")
                .Replace("  ", " ")
                .Trim();
}

// ── Quick usage example ───────────────────────────────────────────────────────
/*

var generator = new WarTimesEmailGenerator();          // reads ANTHROPIC_API_KEY

var customer  = new WarTimesEmailGenerator.Customer(
    Email: "investor@example.com",
    Name:  "Rahul"
);

string html = await generator.GenerateWarTimesEmailAsync(
    customer,
    additionalContext: "Nifty fell 2.3% today; crude oil at $95/barrel; defence sector up 4%"
);

// Save to file for preview
await File.WriteAllTextAsync("war_times_email.html", html);
Console.WriteLine("Email generated: war_times_email.html");

*/
