namespace TyzenR.AgenticAI.Wordpresser.Services
{
    public enum PublishAction { CREATED, UPDATED }

    public class PublishRecord
    {
        public PublishAction Action      { get; set; }
        public DateTime      Date        { get; set; }
        public string        CompanyName { get; set; } = "";
        public string        Slug        { get; set; } = "";
        public string        Url         { get; set; } = "";

        // Format: CREATED|2026-04-23|AnantRaj|anant-raj|https://futurecaps.com/project/anant-raj
        public override string ToString() =>
            $"{Action}|{Date:yyyy-MM-dd}|{CompanyName}|{Slug}|{Url}";

        public static PublishRecord? TryParse(string line)
        {
            var parts = line.Split('|');
            if (parts.Length < 5) return null;
            if (!Enum.TryParse<PublishAction>(parts[0], out var action)) return null;
            if (!DateTime.TryParse(parts[1], out var date)) return null;
            return new PublishRecord
            {
                Action      = action,
                Date        = date,
                CompanyName = parts[2],
                Slug        = parts[3],
                Url         = parts[4]
            };
        }
    }

    public class PublishTrackingService
    {
        private readonly ILogger<PublishTrackingService> _logger;
        private readonly List<PublishRecord> _records = new();
        private readonly string _filePath;

        public PublishTrackingService(ILogger<PublishTrackingService> logger)
        {
            _logger   = logger;
            _filePath = Environment.CurrentDirectory + WordpresserConstants.PublishFilePath;
            Load();
        }

        private void Load()
        {
            var dir = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(dir);

            if (!File.Exists(_filePath)) return;

            foreach (var line in File.ReadAllLines(_filePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var rec = PublishRecord.TryParse(line.Trim());
                if (rec != null) _records.Add(rec);
            }

            _logger.LogInformation($"[TRACK] Loaded {_records.Count} publish records.");
        }

        public int GetTodayCreatedCount() =>
            _records.Count(r => r.Action == PublishAction.CREATED && r.Date.Date == DateTime.Today);

        public int GetTodayUpdatedCount() =>
            _records.Count(r => r.Action == PublishAction.UPDATED && r.Date.Date == DateTime.Today);

        public DateTime? GetLastPublishDate(string slug) =>
            _records.Where(r => r.Slug == slug)
                    .OrderByDescending(r => r.Date)
                    .Select(r => (DateTime?)r.Date)
                    .FirstOrDefault();

        public bool HasEverBeenCreated(string slug) =>
            _records.Any(r => r.Action == PublishAction.CREATED && r.Slug == slug);

        public void Append(PublishRecord record)
        {
            _records.Add(record);
            File.AppendAllText(_filePath, record.ToString() + Environment.NewLine);
            _logger.LogInformation($"[TRACK] Saved: {record}");
        }

        public string GetFullContent() =>
            File.Exists(_filePath) ? File.ReadAllText(_filePath) : "(empty)";
    }
}
