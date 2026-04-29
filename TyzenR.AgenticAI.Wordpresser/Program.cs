using Serilog;
using TyzenR.AgenticAI.Wordpresser;
using TyzenR.AgenticAI.Wordpresser.Services;

static async Task Test(HttpClient client, string label, string url)
{
    Console.Write($"  {label,-50} ");
    try
    {
        var resp = await client.GetAsync(url);
        var body = await resp.Content.ReadAsStringAsync();
        var snippet = body.Length > 120 ? body[..120] + "…" : body;
        if (resp.IsSuccessStatusCode)
            Console.WriteLine($"✓  {(int)resp.StatusCode}");
        else
            Console.WriteLine($"✗  {(int)resp.StatusCode}  {snippet}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"✗  ERROR: {ex.Message}");
    }
}


//-----------------------------------------
// --
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(
        path: "logs/wordpresser-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30)
    .CreateLogger();

try
{
    Log.Information("==========================================");
    Log.Information($" TyzenR Wordpresser Agent {WordpresserConstants.Version}");
    Log.Information("==========================================");
    Log.Information("");

    var host = Host.CreateDefaultBuilder(args)
        .UseSerilog()
        .ConfigureServices(services =>
        {
            services.AddHttpClient();

            services.AddSingleton<ArticleGenerationService>();
            services.AddSingleton<StockImageGenerationService>();
            services.AddSingleton<WordPressApiService>();
            services.AddSingleton<PublishTrackingService>();

            services.AddHostedService<WordpresserAgent>();
        })
        .Build();

    await host.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Wordpresser agent crashed on startup.");
}
finally
{
    Log.CloseAndFlush();
}

