using CsvHelper;
using CsvHelper.Configuration;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Text.Json.Serialization;
using TyzenR.Publisher;
using TyzenR.Publisher.Shared;
using TyzenR.Publisher.Shared.ServiceClients;

namespace TyzenR.AgenticAI.Emailer
{
    /// <summary>
    /// Email agent that sends 100 HTML emails to customers with unsubscribe checking
    /// </summary>
    public class EmailAgent : BackgroundService
    {
        private readonly ILogger<EmailAgent> _logger;
        private readonly IEmailValidator _emailValidator;
        private readonly IEmailSender _emailSender;
        private readonly IUnsubscribeChecker _unsubscribeChecker;
        private int _lastProcessedIndex = 0;
        private IPublisherServiceClient publisherServiceClient = new PublisherServiceClient();

        public EmailAgent(
            ILogger<EmailAgent> logger,
            IEmailValidator emailValidator,
            IEmailSender emailSender,
            IUnsubscribeChecker unsubscribeChecker)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _emailValidator = emailValidator ?? throw new ArgumentNullException(nameof(emailValidator));
            _emailSender = emailSender ?? throw new ArgumentNullException(nameof(emailSender));
            _unsubscribeChecker = unsubscribeChecker ?? throw new ArgumentNullException(nameof(unsubscribeChecker));

            LoadProgress();
        }

        private void LoadProgress()
        {
            try
            {
                string filePath = Environment.CurrentDirectory + EmailerConstants.ProgressFilePath;
                if (File.Exists(filePath))
                {
                    var content = File.ReadAllText(filePath);
                    if (int.TryParse(content, out int lastIndex))
                    {
                        _lastProcessedIndex = lastIndex;
                        _logger.LogInformation($"Loaded progress: Last processed index = {_lastProcessedIndex}");
                    }
                }
            }
            catch (Exception ex)
            {
                SharedUtility.SendEmailToModeratorAsync("AgenticAI.EmailAgent.LoadProgress", ex.ToString()).Wait();
                _logger.LogWarning(ex, "Could not load progress file. Starting from beginning.");
            }
        }

        private void SaveProgress()
        {
            try
            {
                int index = _lastProcessedIndex;

                File.WriteAllText(Environment.CurrentDirectory + EmailerConstants.ProgressFilePath, index.ToString());
                _logger.LogInformation($"Updated progress: Last processed index = {index}");
            }
            catch (Exception ex)
            {
                SharedUtility.SendEmailToModeratorAsync("AgenticAI.EmailAgent.LoadProgress", ex.ToString()).Wait();
                _logger.LogError(ex, "Failed to save progress");
            }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await RunEmailCampaignAsync();
                _logger.LogInformation($"Campaign completed successfully @ {DateTime.Now.ToString()}!");
            }
            catch (Exception ex)
            {
                SharedUtility.SendEmailToModeratorAsync("AgenticAI.EmailAgent.ExecuteAsync", ex.ToString()).Wait();
                _logger.LogError(ex, "Campaign failed with error");
            }
        }

        private async Task RunEmailCampaignAsync()
        {
            // Reset cached content so a fresh email is generated for each daily run
            DynamicContent = null;

            // Read all customers from CSV
            _logger.LogInformation("Current directory: " + Environment.CurrentDirectory);
            var allCustomers = ReadCustomersFromCsv(Environment.CurrentDirectory + EmailerConstants.MarketingCsvPath);
            _logger.LogInformation($"Total customers in CSV: {allCustomers.Count} Skipping: {_lastProcessedIndex}");

            // Get next 100 customers starting from last processed index
            var customersToEmail = allCustomers
                .Skip(_lastProcessedIndex)
                .ToList();
            var sentInfoList = new List<EmailSentInfo>();

            if (!customersToEmail.Any())
            {
                _logger.LogWarning("No customers found in CSV file.");
                return;
            }

            _logger.LogInformation($"Processing customers {_lastProcessedIndex + 1} to {_lastProcessedIndex + customersToEmail.Count}");
            _logger.LogInformation("");

            int successCount = 0;
            int failureCount = 0;
            int skippedCount = 0;

            bool adminCopySent = false;

            _logger.LogInformation("");
            _logger.LogInformation("Starting email delivery...");
            _logger.LogInformation("");

            for (int i = 0; i < customersToEmail.Count; i++)
            {
                if (successCount == EmailerConstants.CustomerCount)
                {
                    _logger.LogInformation("Reached daily email limit. Stopping campaign.");
                    break;
                }

                var customer = customersToEmail[i];
                var customerNumber = _lastProcessedIndex + i + 1;

                _logger.LogInformation($"[{customerNumber}/{_lastProcessedIndex + customersToEmail.Count}] Processing: {customer.Name} ({customer.Email})");

                try
                {
                    // Step 1: Validate email format
                    var isValid = await _emailValidator.ValidateEmailAsync(customer.Email);
                    if (!isValid)
                    {
                        _logger.LogWarning($"  ✗ Invalid email address format {customer.Email}");
                        failureCount++;
                        Task.Delay(1000).Wait();
                        continue;
                    }
                    _logger.LogInformation($"  ✓ Email format valid");

                    // Step 2: Check if unsubscribed
                    var isUnsubscribed = await _unsubscribeChecker.IsUnsubscribedAsync(customer.Email);
                    if (isUnsubscribed)
                    {
                        _logger.LogWarning($"  ⊗ Customer has unsubscribed - skipping {customer.Email}");
                        skippedCount++;
                        Task.Delay(1000).Wait();
                        continue;
                    }
                    _logger.LogInformation($"  ✓ Not unsubscribed");

                    // Step 2: Check if same caampaign sent
                    var isCampaignSent = await publisherServiceClient.HasCampaignHistoryAsync(customer.Email, "email_ai");
                    if (isCampaignSent)
                    {
                        _logger.LogWarning($"  ⊗ Campaign already sent - skipping {customer.Email}");
                        skippedCount++;
                        Task.Delay(1000).Wait();
                        continue;
                    }
                    _logger.LogInformation($"  ✓ Not unsubscribed");

                    // Step 3: Send personalized HTML email
                    var emailRequest = CreatePersonalizedHtmlDynamicEmail(customer);
                    var sendResult = await _emailSender.SendEmailAsync(emailRequest);
                    sentInfoList.Add(new EmailSentInfo() { ToEmail = emailRequest.To, FromEmail = sendResult.FromEmail, Status = sendResult.Status });

                    if (sendResult.Status)
                    {
                        _logger.LogInformation($"  ✓ Email sent successfully via SendGrid for {customer.Email}");
                        _logger.LogInformation("");
                        successCount++;

                        _lastProcessedIndex++;
                        SaveProgress();

                        await publisherServiceClient.SaveCampaignHistoryAsync(
                            customer.Name,
                            customer.Phone,
                            customer.Email,
                            "email_ai");

                        // Admin Copy
                        if (!adminCopySent && DateTime.Now.Second == 40)
                        {
                            emailRequest.To = "jeanpaulva@gmail.com";
                            emailRequest.Subject = "COPY OF " + emailRequest.Subject;
                            await _emailSender.SendEmailAsync(emailRequest);
                            adminCopySent = true;
                        }

                        // Random delay 
                        var random = new Random();
                        var delay = random.Next(EmailerConstants.DelaySecondsMin, EmailerConstants.DelaySecondsMax);
                        _logger.LogInformation($"⏱ Waiting {delay} seconds before next email...");
                        _logger.LogInformation("");
                        Thread.Sleep(delay * 1000); // sent delay
                    }
                    customer.Success = sendResult.Status;
                    customer.SentFrom = sendResult.FromEmail;

                    Thread.Sleep(1000); // always delay
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"  ✗ Failed to send email");
                    _logger.LogInformation("");
                    failureCount++;

                    SharedUtility.SendEmailToModeratorAsync("AgenticAI.EmailAgent.RunEmailCampaignAsync", ex.ToString()).Wait();
                }
            }

            _logger.LogInformation("==============================================");
            _logger.LogInformation("Campaign Summary:");
            _logger.LogInformation($"  Total Processed: {customersToEmail.Count}");
            _logger.LogInformation($"  ✓ Successfully Sent: {successCount}");
            _logger.LogInformation($"  ✗ Failed: {failureCount}");
            _logger.LogInformation($"  ⊗ Skipped (Unsubscribed): {skippedCount}");
            _logger.LogInformation($"  Next Start Index: {_lastProcessedIndex}");
            _logger.LogInformation("==============================================");

            await SharedUtility.SendEmailToModeratorAsync("AgenticAI.FuturecapsEmailer.SentInfo",
                $"Emails Sent: {successCount}".Break() +
                $"Emails Not Sent: {failureCount}".Break() +
                    string.Join("".Break(), sentInfoList.Select(c => c.ToString())) +
                $"Last Progress: {_lastProcessedIndex}");
        }

        private AiEmailGenerator dynamicEmailGenerator = new AiEmailGenerator();
        private List<Customer> ReadCustomersFromCsv(string filePath)
        {
            if (!File.Exists(filePath))
            {
                _logger.LogError($"CSV file not found: {filePath}");
                throw new FileNotFoundException($"Marketing CSV file not found at {filePath}");
            }

            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                MissingFieldFound = null,
                BadDataFound = null,
                HeaderValidated = null
            };

            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, config);

            var customers = csv.GetRecords<Customer>().ToList();
            return customers;
        }

        private string DynamicContent;

        private EmailRequest CreatePersonalizedHtmlDynamicEmail(Customer customer)
        {
            var customerName = string.IsNullOrWhiteSpace(customer.Name) ? "Investor" : customer.Name.GetFirstName().ToTitleCase();
            var subject = $"{customerName.TitleCase()} - Top 10 AI Stocks!";

            // DYNAMIC CONTENT
            if (string.IsNullOrEmpty(DynamicContent))
            {
                DynamicContent = dynamicEmailGenerator.GetHtmlEmailAsync().Result;
            }
            var htmlBody = DynamicContent.Replace("{Investor}", customer.Name.GetFirstName().ToTitleCase());
            htmlBody = DynamicContent.Replace("%name%", customer.Name.GetFirstName().ToTitleCase());
            htmlBody = DynamicContent.Replace("%Investor%", customer.Name.GetFirstName().ToTitleCase());
            htmlBody = htmlBody.Replace("%customerEmail%", customer.Email.ToLower());

            return new EmailRequest
            {
                To = customer.Email,
                ToName = customerName,
                Subject = subject,
                HtmlBody = htmlBody,
                IsHtml = true
            };
        }

        private EmailRequest CreatePersonalizedHtmlEmailOld(Customer customer, string header, string description)
        {
            var customerName = string.IsNullOrWhiteSpace(customer.Name) ? "Valued Investor" : customer.Name.GetFirstName();

            // Personalized subject with name
            var subject = $"{customerName.TitleCase()} - Today Stock Market Update & Free Multibagger Inside!";

            var htmlBody = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <style>
        body {{
            font-family: 'Segoe UI', Arial, sans-serif;
            line-height: 1.6;
            color: #333;
            max-width: 600px;
            margin: 0 auto;
            padding: 20px;
            background-color: #f5f7fa;
        }}
        .container {{
            background-color: #ffffff;
            padding: 40px;
            border-radius: 12px;
            box-shadow: 0 4px 15px rgba(0,0,0,0.1);
        }}
        .header {{
            text-align: center;
            margin-bottom: 35px;
            padding-bottom: 20px;
            border-bottom: 3px solid #27ae60;
        }}
        .header h1 {{
            color: #2c3e50;
            margin: 10px 0;
            font-size: 28px;
        }}
        .logo {{
            font-size: 48px;
            margin-bottom: 10px;
        }}
        .greeting {{
            font-size: 20px;
            color: #2c3e50;
            font-weight: bold;
            margin-bottom: 20px;
        }}
        .welcome {{
            font-size: 16px;
            color: #27ae60;
            font-weight: bold;
            margin-bottom: 25px;
        }}
        .content {{
            margin-bottom: 30px;
        }}
        .content p {{
            margin: 15px 0;
            font-size: 15px;
        }}
        .content-image {{
            width: 100%;
            max-width: 500px;
            height: auto;
            border-radius: 10px;
            margin: 20px auto;
            display: block;
            box-shadow: 0 3px 10px rgba(0,0,0,0.2);
        }}
        .cta-section {{
            text-align: center;
            margin: 40px 0;
            padding: 35px;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            border-radius: 10px;
        }}
        .cta-text {{
            color: #ffffff;
            font-size: 22px;
            font-weight: bold;
            margin-bottom: 25px;
        }}
        .cta-button {{
            display: inline-block;
            padding: 18px 45px;
            background-color: #27ae60;
            color: #ffffff !important;
            text-decoration: none;
            border-radius: 8px;
            font-weight: bold;
            font-size: 18px;
            text-align: center;
            box-shadow: 0 4px 12px rgba(39, 174, 96, 0.4);
            transition: all 0.3s ease;
        }}
        .cta-button:hover {{
            background-color: #229954;
            transform: translateY(-2px);
            box-shadow: 0 6px 16px rgba(39, 174, 96, 0.5);
        }}
        .benefits {{
            background-color: #ecf0f1;
            padding: 25px;
            border-radius: 8px;
            margin: 25px 0;
            border-left: 5px solid #27ae60;
        }}
        .benefits h3 {{
            color: #2c3e50;
            margin-top: 0;
            font-size: 18px;
        }}
        .benefits ul {{
            margin: 10px 0;
            padding-left: 25px;
        }}
        .benefits li {{
            margin: 12px 0;
            color: #555;
            font-size: 14px;
        }}
        .highlight {{
            background-color: #fff3cd;
            padding: 3px 8px;
            border-radius: 3px;
            font-weight: bold;
            color: #856404;
        }}
        .footer {{
            margin-top: 50px;
            padding-top: 25px;
            border-top: 2px solid #ecf0f1;
            text-align: center;
            font-size: 13px;
            color: #7f8c8d;
        }}
        .footer-brand {{
            font-weight: bold;
            color: #2c3e50;
            font-size: 16px;
            margin-bottom: 10px;
        }}
        .unsubscribe {{
            margin-top: 20px;
            padding-top: 15px;
            border-top: 1px solid #ecf0f1;
            font-size: 11px;
            color: #95a5a6;
        }}
        .unsubscribe a {{
            color: #7f8c8d;
            text-decoration: underline;
        }}
        .unsubscribe a:hover {{
            color: #e74c3c;
        }}
    </style>
</head>
<body>
    <div class=""container"">
        <div class=""header"">
            <div class=""logo"">📈</div>
            <h1>Free Multibagger Stock Inside!</h1>
        </div>
        
        <div class=""cta-section"">
            <div class=""cta-text"">🚀 Ready to Discover Your Next Multibagger?</div>
            <a href=""https://futurecaps.com/free/?ref=1-ai"" class=""cta-button"">Get Free Tariff Multibagger Stock</a>
        </div>

        <div class=""content"">
            <div class=""greeting"">Hello {customerName},</div>
            <div class=""welcome"">Welcome to Futurecaps - SEBI Registered! 🎉</div>
            
            <p>We're thrilled to have you as part of our investing community!</p>
            <div style=""""text-align: center; margin: 30px 0;"""">
                <h3>{header}</h3>
                <p>{description}</p>
            </div>

            <h2>Free Multibagger</h2>
            <p>We're sharing an <strong>exclusive opportunity</strong> with you - get access to our expertly researched <strong>Tariff Multibagger Stock</strong> recommendation, absolutely <span class=""highlight"">FREE</span>!</p>
            
            <div class=""benefits"">
                <h3>🎯 Why This Opportunity is Perfect for You:</h3>
                <ul>
                    <li>🚀 <strong>High growth potential</strong> stocks carefully selected by our expert analysts</li>
                    <li>📊 In-depth market analysis and comprehensive research</li>
                    <li>⏰ Perfect timing to capitalize on current tariff opportunities</li>
                    <li>🎁 Limited-time <strong>FREE access</strong> for valued members</li>
                    <li>💹 Data-driven recommendations backed by market insights</li>
                </ul>
            </div>
            
            <p>Our team at <strong>Futurecaps Stocks</strong> has identified exceptional opportunities in the current market landscape. We've done the research, so you don't have to!</p>
            
            <p>Don't miss out on this opportunity to potentially grow your portfolio with our multibagger stock pick!</p>
        </div>
        
        <div class=""cta-section"">
            <div class=""cta-text"">🚀 Ready to Discover Your Next Multibagger?</div>
            <a href=""https://futurecaps.com/free/?ref=1-ai"" class=""cta-button"">Get Free Tariff Multibagger Stock</a>
        </div>
        
        <div class=""footer"">
            <div class=""footer-brand"">📊 Futurecaps Stocks</div>
            <p>Your trusted partner in wealth creation</p>
            <p>Email: contact@futurecaps.com</p>
            <p>Whatsapp: <a href=""https://web.whatsapp.com/send?phone=918921672535&text=AEmail"">8921672535</a></p>

            <div class=""unsubscribe"">
                <p>If you no longer wish to receive these emails, you can 
                <a href=""https://webapi.tyzenr.com/subscriber/unsubscribe/{Uri.EscapeDataString(customer.Email)}"">unsubscribe here</a>.</p>
                <p style=""margin-top: 10px; font-size: 10px;"">This email was sent to {customer.Email}</p>
            </div>
        </div>
    </div>
</body>
</html>
";

            return new EmailRequest
            {
                To = customer.Email,
                ToName = customerName,
                Subject = subject,
                HtmlBody = htmlBody,
                IsHtml = true
            };
        }
    }

    public class Customer
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string City { get; set; }

        [JsonIgnore]
        [NotMapped]
        public bool Success { get; set; }

        [JsonIgnore]
        [NotMapped]
        public string SentFrom { get; set; }

        public override string ToString()
        {
            return $"{Name} {Email} {Success} {SentFrom}";
        }
    }

    public class EmailRequest
    {
        public string To { get; set; }
        public string ToName { get; set; }
        public string Subject { get; set; }
        public string HtmlBody { get; set; }
        public bool IsHtml { get; set; }
    }

    public class EmailSentInfo
    {
        public string ToEmail { get; set; }
        public string FromEmail { get; set; }
        public bool Status { get; set; }

        public override string ToString()
        {
            return $"To: {ToEmail} From: {FromEmail} Status:{Status}";
        }
    }
}