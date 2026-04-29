using TyzenR.Publisher;

namespace TyzenR.AgenticAI.Wordpresser
{
    public static class WordpresserConstants
    {
        public const string Version = "1.0 (SEO Stock Research Articles for blogger.com)";

        // ── Rate Limits ───────────────────────────────────────────────────────────
        public const int MaxPublishPerDay  = 1;   // max new articles per day
        public const int MaxUpdatePerDay   = 0;   // max article updates per day
        public const int UpdateMinAgeDays  = 90;  // post must be this old before updating

        // ── WordPress Credentials ─────────────────────────────────────────────────
        // Auth: JWT fetched automatically at runtime via /wp-json/jwt-auth/v1/token
        // Requires "JWT Authentication for WP REST API" plugin on the WP site.
        public const string WordPressBaseUrl             = "https://yourblog.com";
        public const string WordPressApiUrl              = "https://yourblog.com/wp-json/wp/v2";
        public const string WordPressUsername            = "username";
        public const string WordPressAppPassword = "nwiho9sRhP8Yiypjjp5hdn/geu+laPlz+V6CxdpTgeM=";
        public const string WordPressPostType            = "project";

        // ── Claude AI ─────────────────────────────────────────────────────────────
        public const string ClaudeApiKey = "api-key";
        public const string ClaudeModel  = "claude-sonnet-4-6";
        public const int    ClaudeMaxTokens = 20000;

        // ── Stability AI (Featured Image) ─────────────────────────────────────────
        public const string StabilityApiKey_Encrypted = "abc";

        // ── File Paths ────────────────────────────────────────────────────────────
        public const string ScreensFilePath = @"\files\screens.csv";
        public const string PublishFilePath  = @"\files\publish.csv";
        public const string ImagesDirectory  = @"\files\images";

        // ── Article Rules ─────────────────────────────────────────────────────────
        public const int MinWordCount  = 1200;
        public const int MaxTitleWords = 20;

        // ── Blog URLs ───────────────────────────────────────────────────────
        // {0} = company slug (lowercase, hyphenated)
        public const string FreeMultibaggerUrlTemplate = "https://yourblog.com/free/?ref=1-wp-{0}";
        public const string IntrinsicValueUrl           = "https://yourblog.com/iv";
        public const string SiteUrl                     = "https://yourblog.com";

        // ── Moderator Email ───────────────────────────────────────────────────────
        public const string ModeratorEmail = "admin@gmail.com";
    }
}
