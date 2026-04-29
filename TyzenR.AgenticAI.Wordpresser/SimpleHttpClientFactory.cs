
class SimpleHttpClientFactory : IHttpClientFactory
{
    public HttpClient CreateClient(string name = "") => new();
}