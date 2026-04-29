namespace TyzenR.AgenticAI.Emailer
{
    public class EmailerConstants
    {
        public const string Version = "3.6 (1000 sure, path change, to 1000 people)";
        
        public const int CustomerCount = 1000;
        public const int DelaySecondsMin = 10, DelaySecondsMax = 30;
        public const string MarketingCsvPath = @"\files\marketing.csv";
        public const string ProgressFilePath = @"\files\email_progress.txt";

        public static IList<string> FromEmails = new List<string>()
        {
            "sender@your-stocks.com"
        };

        public const string ReplyTo = "contact@you.com";
        public const string FromName = "Researcher Stocks";
        public const string UnsubscribeApiBaseUrl = "https://unsubs";
    }
}
