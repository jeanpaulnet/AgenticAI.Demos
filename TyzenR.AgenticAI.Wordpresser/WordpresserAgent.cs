using TyzenR.AgenticAI.Wordpresser.Services;
using TyzenR.Publisher.Shared;

namespace TyzenR.AgenticAI.Wordpresser
{
    public record CompanyEntry(string Name, string ScreenerUrl);

    /// <summary>
    /// Full pipeline:
    ///   1. Load companies from screens.csv (CompanyName,ScreenerUrl)
    ///   2. Check daily rate limits (max 1 create, max 2 updates per day)
    ///   3. For each company — decide: create (if URL not found) or update (if post > 90 days old)
    ///   4. Claude AI  — generate SEO-optimized stock research article (1000+ words, HTML)
    ///   5. Stability AI — generate 1 featured company image
    ///   6. WordPress REST API — publish or update post at /project/{slug}
    ///   7. Track actions in publish.txt
    ///   8. Email summary to moderator
    /// </summary>
    public class WordpresserAgent : BackgroundService
    {
        private readonly ILogger<WordpresserAgent> _logger;
        private readonly ArticleGenerationService  _articleService;
        private readonly StockImageGenerationService _imageService;
        private readonly WordPressApiService       _wpService;
        private readonly PublishTrackingService    _trackingService;

        public WordpresserAgent(
            ILogger<WordpresserAgent> logger,
            ArticleGenerationService  articleService,
            StockImageGenerationService imageService,
            WordPressApiService       wpService,
            PublishTrackingService    trackingService)
        {
            _logger          = logger;
            _articleService  = articleService;
            _imageService    = imageService;
            _wpService       = wpService;
            _trackingService = trackingService;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            int createdCount = 0;
            int updatedCount = 0;
            var summaryLines = new List<string>();

            try
            {
                if (string.IsNullOrWhiteSpace(WordpresserConstants.WordPressAppPassword.Decrypt()))
                {
                    _logger.LogError("[AGENT] WordPressPassword_Encrypted is not set in WordpresserConstants — aborting.");
                    return;
                }

                if (!await _wpService.ValidateCredentialsAsync(stoppingToken))
                {
                    _logger.LogError("[AGENT] WordPress credential validation failed — aborting. See instructions above.");
                    return;
                }

                var companies = LoadCompanies();
                if (companies.Count == 0)
                {
                    _logger.LogWarning("[AGENT] No companies found in screens.csv — aborting.");
                    return;
                }

                _logger.LogInformation($"[AGENT] Loaded {companies.Count} companies from screens.csv.");
                _logger.LogInformation($"[AGENT] Today limits — Create: {_trackingService.GetTodayCreatedCount()}/{WordpresserConstants.MaxPublishPerDay}  Update: {_trackingService.GetTodayUpdatedCount()}/{WordpresserConstants.MaxUpdatePerDay}");

                _logger.LogInformation($"[AGENT] Waiting 5 seconds..");
                await Task.Delay(5000);

                foreach (var company in companies)
                {
                    if (stoppingToken.IsCancellationRequested) break;

                    bool canCreate = _trackingService.GetTodayCreatedCount() < WordpresserConstants.MaxPublishPerDay;
                    bool canUpdate = _trackingService.GetTodayUpdatedCount() < WordpresserConstants.MaxUpdatePerDay;

                    if (!canCreate && !canUpdate)
                    {
                        _logger.LogInformation("[AGENT] Daily limits reached — stopping.");
                        break;
                    }

                    var slug     = ArticleGenerationService.ToSlug(company.Name);
                    var postUrl  = $"{WordpresserConstants.WordPressBaseUrl}/{WordpresserConstants.WordPressPostType}/{slug}/";

                    _logger.LogInformation($"[AGENT] ── Processing: {company.Name} (slug: {slug})");

                    try
                    {
                        // ── Determine action ────────────────────────────────────────
                        bool urlExists = await _wpService.UrlExistsAsync(slug, stoppingToken);
                        bool shouldCreate = !urlExists && canCreate;
                        bool shouldUpdate = false;

                        WordPressPost? existingPost = null;

                        if (urlExists && canUpdate)
                        {
                            existingPost = await _wpService.GetPostBySlugAsync(slug, stoppingToken);
                            if (existingPost != null)
                            {
                                var age = (DateTime.Now - existingPost.DateModified).TotalDays;
                                shouldUpdate = age >= WordpresserConstants.UpdateMinAgeDays;

                                if (!shouldUpdate)
                                    _logger.LogInformation($"[AGENT] Skipping {company.Name} — post is only {age:F0} days old (need {WordpresserConstants.UpdateMinAgeDays}).");
                            }
                        }

                        if (!shouldCreate && !shouldUpdate)
                        {
                            _logger.LogInformation($"[AGENT] No action for {company.Name} — skipping.");
                            continue;
                        }

                        // ── Step 1: Generate article (Claude) ───────────────────────
                        _logger.LogInformation($"[AGENT] Step 1: Generating article for {company.Name}...");
                        var article = await _articleService.GenerateArticleAsync(company.Name, company.ScreenerUrl, stoppingToken);

                        // ── Step 2: Generate image (Stability AI) ───────────────────
                        _logger.LogInformation($"[AGENT] Step 2: Generating featured image for {company.Name}...");
                        var imagePath = await _imageService.GenerateCompanyImageAsync(
                            company.Name,
                            Environment.CurrentDirectory + WordpresserConstants.ImagesDirectory,
                            stoppingToken);

                        // ── Step 3: Upload image to WP ──────────────────────────────
                        int? mediaId = null;
                        if (imagePath != null)
                        {
                            _logger.LogInformation($"[AGENT] Step 3: Uploading image to WordPress...");
                            mediaId = await _wpService.UploadFeaturedImageAsync(imagePath, company.Name, stoppingToken);
                        }

                        // ── Step 4: Publish or update ────────────────────────────────
                        WordPressPost? result = null;
                        PublishAction  action;

                        if (shouldCreate)
                        {
                            _logger.LogInformation($"[AGENT] Step 4: Creating new post for {company.Name}...");
                            result = await _wpService.CreatePostAsync(article, mediaId, stoppingToken);
                            action = PublishAction.CREATED;
                            createdCount++;
                        }
                        else
                        {
                            _logger.LogInformation($"[AGENT] Step 4: Updating post id={existingPost!.Id} for {company.Name}...");
                            result = await _wpService.UpdatePostAsync(existingPost.Id, article, mediaId, stoppingToken);
                            action = PublishAction.UPDATED;
                            updatedCount++;
                        }

                        if (result == null)
                        {
                            _logger.LogError($"[AGENT] WordPress API failed for {company.Name}.");
                            summaryLines.Add($"❌ FAILED — {company.Name}");
                            continue;
                        }

                        // ── Step 5: Track ────────────────────────────────────────────
                        var record = new PublishRecord
                        {
                            Action      = action,
                            Date        = DateTime.Now,
                            CompanyName = company.Name,
                            Slug        = slug,
                            Url         = result.Link.Length > 0 ? result.Link : postUrl
                        };
                        _trackingService.Append(record);

                        var emoji = action == PublishAction.CREATED ? "✅ CREATED" : "🔄 UPDATED";
                        var line  = $"{emoji} — {company.Name} → {record.Url}";
                        summaryLines.Add(line);
                        _logger.LogInformation($"[AGENT] {line}");

                        _logger.LogInformation($"Waiting to prevent 429");
                        Thread.Sleep(100000);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"[AGENT] Error processing {company.Name}");
                        summaryLines.Add($"❌ ERROR — {company.Name}: {ex.Message}");
                    }

                    await Task.Delay(15_000, stoppingToken);
                }

                sw.Stop();

                // ── Send summary email ────────────────────────────────────────────
                var publishTxtContent = _trackingService.GetFullContent();
                var emailBody =
                    $"<h2>🗞️ Wordpresser Agent Summary</h2>" +
                    $"<p><strong>Date:</strong> {DateTime.Now:yyyy-MM-dd HH:mm}</p>" +
                    $"<p><strong>✅ Created:</strong> {createdCount}</p>" +
                    $"<p><strong>🔄 Updated:</strong> {updatedCount}</p>" +
                    $"<hr/>" +
                    $"<h3>Actions Taken:</h3>" +
                    $"<ul>{string.Join("", summaryLines.Select(l => $"<li>{l}</li>"))}</ul>" +
                    $"<hr/>" +
                    $"<h3>publish.txt (full log):</h3>" +
                    $"<pre style='background:#f4f4f4;padding:15px;border-radius:8px;font-size:13px;'>{publishTxtContent}</pre>" +
                    $"<p style='color:#888;font-size:12px;'>Total time: {sw.Elapsed:mm\\:ss} | Machine: {Environment.MachineName}</p>";

                await SharedUtility.SendEmailToModeratorAsync(
                    $"AgenticAI.Wordpresser — Created:{createdCount} Updated:{updatedCount}",
                    emailBody);

                _logger.LogInformation("==================================================");
                _logger.LogInformation($" DONE — Created: {createdCount}  Updated: {updatedCount}  Time: {sw.Elapsed:mm\\:ss}");
                _logger.LogInformation("==================================================");
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[AGENT] Cancelled.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[AGENT] Unhandled exception.");
            }
        }

        private List<CompanyEntry> LoadCompanies()
        {
            var path = Environment.CurrentDirectory + WordpresserConstants.ScreensFilePath;

            if (!File.Exists(path))
            {
                var local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screens.csv");
                if (File.Exists(local)) path = local;
                else
                {
                    _logger.LogError($"[AGENT] screens.csv not found at {path} or {local}");
                    return new List<CompanyEntry>();
                }
            }

            return File.ReadAllLines(path)
                       .Skip(1)                                                    // line 1 is the header row
                       .Select(l => l.Trim())
                       .Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith('#'))
                       .Select(l =>
                       {
                           var parts = l.Split(',', 2);
                           var name  = parts[0].Trim();
                           var url   = parts.Length > 1 ? parts[1].Trim() : "";
                           return new CompanyEntry(name, url);
                       })
                       .Where(e => !string.IsNullOrEmpty(e.Name))
                       .DistinctBy(e => e.Name)
                       .ToList();
        }
    }
}
