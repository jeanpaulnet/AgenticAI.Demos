using DnsClient;
using System.Text.RegularExpressions;

namespace TyzenR.AgenticAI.Emailer
{
    public interface IEmailValidator
    {
        Task<bool> ValidateEmailAsync(string email);
    }

    /// <summary>
    /// Email validator that checks format and DNS MX records
    /// </summary>
    public class EmailValidator : IEmailValidator
    {
        private readonly ILogger<EmailValidator> _logger;
        private readonly ILookupClient _dnsLookupClient;

        // RFC 5322 compliant email regex
        private static readonly Regex EmailRegex = new Regex(
            @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public EmailValidator(ILogger<EmailValidator> logger, ILookupClient dnsLookupClient = null)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _dnsLookupClient = dnsLookupClient ?? new LookupClient();
        }

        public async Task<bool> ValidateEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                _logger.LogDebug("Email is null or empty");
                return false;
            }

            // Step 1: Validate email format
            if (!IsValidFormat(email))
            {
                _logger.LogDebug($"Invalid email format: {email}");
                return false;
            }

            // Step 2: Extract domain
            var domain = GetDomain(email);
            if (string.IsNullOrEmpty(domain))
            {
                _logger.LogDebug($"Could not extract domain from email: {email}");
                return false;
            }

            // Step 3: Check if domain has MX records (mail server exists)
            var hasValidMxRecords = await HasValidMxRecordsAsync(domain);
            if (!hasValidMxRecords)
            {
                _logger.LogDebug($"No valid MX records found for domain: {domain}");
                return false;
            }

            return true;
        }

        private bool IsValidFormat(string email)
        {
            try
            {
                return EmailRegex.IsMatch(email);
            }
            catch
            {
                return false;
            }
        }

        private string GetDomain(string email)
        {
            try
            {
                var parts = email.Split('@');
                return parts.Length == 2 ? parts[1].ToLower() : null;
            }
            catch
            {
                return null;
            }
        }

        private async Task<bool> HasValidMxRecordsAsync(string domain)
        {
            try
            {
                // Query MX records
                var result = await _dnsLookupClient.QueryAsync(domain, QueryType.MX);
                
                var mxRecords = result.Answers.MxRecords().ToList();
                
                if (mxRecords.Any())
                {
                    _logger.LogDebug($"Found {mxRecords.Count} MX records for {domain}");
                    return true;
                }

                // Fallback: Check A record if no MX records
                var aResult = await _dnsLookupClient.QueryAsync(domain, QueryType.A);
                var aRecords = aResult.Answers.ARecords().ToList();
                
                if (aRecords.Any())
                {
                    _logger.LogDebug($"No MX records but found A records for {domain}");
                    return true;
                }

                return false;
            }
            catch (DnsResponseException ex)
            {
                _logger.LogDebug(ex, $"DNS query failed for domain: {domain}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, $"Error validating MX records for domain: {domain}");
                return false;
            }
        }
    }
}
