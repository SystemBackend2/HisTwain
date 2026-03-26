using Microsoft.Extensions.Configuration;
using TwainScanner.Components;
using TwainScanner.WebSocket;

namespace TwainScanner
{
    internal static class Program
    {
        public static readonly string LogFile = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "twain_log.txt");

        public static IConfiguration Configuration { get; } = new ConfigurationBuilder()
            .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();

        public static void Log(string message)
        {
            try
            {
                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(LogFile, line + Environment.NewLine);
            }
            catch { }
        }

        [STAThread]
        static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Log("[UNHANDLED] " + e.ExceptionObject?.ToString());
            };

            Application.ThreadException += (s, e) =>
            {
                Log("[THREAD EXCEPTION] " + e.Exception?.ToString());
            };

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Log("=== TwainScanner Starting ===");

            try
            {
                CreateHostBuilder().Build().RunAsync();
                Log("ASP.NET Host started on http://localhost:8300");
                AutoUpdateService.Start(Configuration);
            }
            catch (Exception ex)
            {
                Log("[ERROR] Failed to start host: " + ex);
            }

            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }

        public static IHostBuilder CreateHostBuilder()
        {
            return Host.CreateDefaultBuilder().ConfigureWebHostDefaults(webHost =>
            {
                webHost.UseStartup<Startup>();
                webHost.UseUrls("http://localhost:8300");
            });
        }
    }
}
