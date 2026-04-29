using SendGrid;
using SendGrid.Helpers.Mail;
using TyzenR.Publisher;
using TyzenR.Publisher.Shared;

namespace TyzenR.AgenticAI.Emailer
{
    public interface IEmailSender
    {
        Task<(bool Status, string FromEmail)> SendEmailAsync(EmailRequest request);
    }

    /// <summary>
    /// SendGrid email sender implementation
    /// </summary>
    public class SendGridEmailSender : IEmailSender
    {
        private readonly ILogger<SendGridEmailSender> _logger;
        private readonly ISendGridClient _sendGridClient;

        public SendGridEmailSender(ILogger<SendGridEmailSender> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            ValidateSettings();

            _sendGridClient = new SendGridClient(PublisherConstants.SendGridApiKey);
        }

        private void ValidateSettings()
        {
            if (string.IsNullOrWhiteSpace(PublisherConstants.SendGridApiKey))
                throw new InvalidOperationException("SendGrid API Key is not configured");

            if (EmailerConstants.FromEmails.Count == 0)
                throw new InvalidOperationException("From Email is not configured");

            if (string.IsNullOrWhiteSpace(EmailerConstants.FromName))
                throw new InvalidOperationException("From Name is not configured");
        }

        private int sendCount = 0;
        private bool sendRandomCopyToModerator;
        public async Task<(bool, string)> SendEmailAsync(EmailRequest request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (string.IsNullOrWhiteSpace(request.To))
                throw new ArgumentException("Recipient email is required", nameof(request.To));

            if (string.IsNullOrWhiteSpace(request.Subject))
                throw new ArgumentException("Email subject is required", nameof(request.Subject));

            try
            {
                int countOfEmails = EmailerConstants.FromEmails.Count;
                int index = (sendCount % (countOfEmails - 1));
                string fromEmail = EmailerConstants.FromEmails[index];
                var from = new EmailAddress(fromEmail, EmailerConstants.FromName);
                var to = new EmailAddress(request.To, request.ToName);

                var msg = MailHelper.CreateSingleEmail(
                    from,
                    to,
                    request.Subject,
                    plainTextContent: null, // HTML only
                    htmlContent: request.HtmlBody
                );

                // Add tracking settings
                msg.SetClickTracking(true, true);
                msg.SetOpenTracking(true);
                msg.ReplyTo = new EmailAddress(EmailerConstants.ReplyTo);

                // Send random Bcc to moderator
                if (DateTime.Now.Second % 10 == 0 && !sendRandomCopyToModerator)
                {
                    msg.AddBcc("contact@futurecaps.com");
                    sendRandomCopyToModerator = true;
                }

                var response = await _sendGridClient.SendEmailAsync(msg);

                if (response.IsSuccessStatusCode)
                {
                    sendCount++;

                    _logger.LogInformation($"Email sent from {fromEmail}");
                    _logger.LogDebug($"Email sent to {request.To} from {fromEmail} SendGrid Status: {response.StatusCode}");
                }
                else
                {
                    var body = await response.Body.ReadAsStringAsync();
                    _logger.LogError($"SendGrid error for {request.To}. Status: {response.StatusCode}, Body: {body}");
                    throw new Exception($"SendGrid returned status {response.StatusCode}: {body}");
                }

                return (true, fromEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error sending email to {request.To}");
                await SharedUtility.SendEmailToModeratorAsync("AI.Emailer.Exception", ex.ToString());
                throw;
            }
        }
    }
}
