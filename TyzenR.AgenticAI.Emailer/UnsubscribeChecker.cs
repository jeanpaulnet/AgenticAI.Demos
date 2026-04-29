namespace TyzenR.AgenticAI.Emailer
{
    public interface IUnsubscribeChecker
    {
        Task<bool> IsUnsubscribedAsync(string email);
    }

    /// <summary>
    /// Checks if an email is unsubscribed via TyzenR API
    /// </summary>
    public class UnsubscribeChecker : IUnsubscribeChecker
    {
        private readonly ILogger<UnsubscribeChecker> _logger;
        private readonly HttpClient _httpClient;

        public UnsubscribeChecker(
            ILogger<UnsubscribeChecker> logger,
            HttpClient httpClient)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        public async Task<bool> IsUnsubscribedAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                _logger.LogWarning("Email is null or empty for unsubscribe check");
                return false;
            }

            try
            {
                var encodedEmail = Uri.EscapeDataString(email);
                var apiUrl = $"{EmailerConstants.UnsubscribeApiBaseUrl}/unsubscribed/{encodedEmail}";

                _logger.LogDebug($"Checking unsubscribe status for: {email}");

                var response = await _httpClient.GetAsync(apiUrl);

                // If API returns 200 OK, the email is unsubscribed
                // If API returns 404 Not Found, the email is not unsubscribed
                // Other status codes are treated as not unsubscribed (fail-open for email delivery)

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    _logger.LogDebug($"Unsubscribe API response: {response.StatusCode}, Content: {content}");
                    
                    // Check if the response indicates unsubscribed
                    // You may need to adjust this based on actual API response format
                    if (content.Contains("true", StringComparison.OrdinalIgnoreCase) ||
                        content.Contains("\"unsubscribed\":true", StringComparison.OrdinalIgnoreCase) ||
                        content.Contains("\"status\":\"unsubscribed\"", StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogInformation($"Email {email} is unsubscribed");
                        return true;
                    }
                    
                    return false;
                }
                else if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // 404 means email is not in unsubscribe list
                    _logger.LogDebug($"Email {email} is not unsubscribed (404)");
                    return false;
                }
                else
                {
                    _logger.LogWarning($"Unsubscribe API returned unexpected status: {response.StatusCode}. Treating as not unsubscribed.");
                    return false; // Fail-open: if API is down, allow email to be sent
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, $"HTTP error checking unsubscribe status for {email}. Treating as not unsubscribed.");
                return false; // Fail-open: if API is unreachable, allow email to be sent
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error checking unsubscribe status for {email}. Treating as not unsubscribed.");
                return false; // Fail-open
            }
        }
    }
}
