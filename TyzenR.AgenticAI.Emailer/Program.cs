using Serilog;
using System.Diagnostics;

namespace TyzenR.AgenticAI.Emailer
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Configure Serilog
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File(
                    path: "logs/futurecaps-campaign-.txt",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30)
                .CreateLogger();

            try
            {
                Log.Information("==========================================");
                Log.Information($"TyzenR Futurecaps Email Campaign Agent {EmailerConstants.Version}");
                Log.Information("==========================================");
                Log.Information("");
                Console.Beep();

                if (!Debugger.IsAttached)
                {
                    Console.WriteLine("Waiting 5 seconds..");
                    Thread.Sleep(5000);
                }

                CreateHostBuilder(args).Build().Run();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Email campaign failed to start");
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .UseWindowsService() // Run as Windows Service
                .UseSerilog()
                .ConfigureAppConfiguration((context, config) =>
                {
                    config
                        .SetBasePath(Directory.GetCurrentDirectory())
                        .AddEnvironmentVariables()
                        .AddCommandLine(args);
                })
                .ConfigureServices((hostContext, services) =>
                {
                    // Register HttpClient for UnsubscribeChecker
                    services.AddHttpClient<IUnsubscribeChecker, UnsubscribeChecker>();

                    // Register services
                    services.AddSingleton<IEmailValidator, EmailValidator>();
                    services.AddSingleton<IEmailSender, SendGridEmailSender>();

                    // Register the background service
                    services.AddHostedService<EmailAgent>();

                    // Add logging
                    services.AddLogging(builder =>
                    {
                        builder.AddSerilog(dispose: true);
                    });
                });
    }
}
