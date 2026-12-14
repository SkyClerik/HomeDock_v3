using BrowserBridge;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace HomeDockServer
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            ServerConfig.InitializePaths(args);
            ServerConfig.LoadFromManifest();

            var maintenance = new MaintenanceService();
            maintenance.CleanupDeletedTabs(daysToKeep: 7);
            maintenance.RunDailyBackup();

            string url = $"http://{ServerConfig.Host}:{ServerConfig.Port}";
            var app = BuildWebApplication(args, url);

            await app.RunAsync();
        }

        private static WebApplication BuildWebApplication(string[] args, string url)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.WebHost.UseUrls(url);
            builder.Services.AddSingleton<TabService>();
            builder.Services.AddSingleton<SystemInteractionService>();
            builder.Services.AddSingleton<BrowserTabsService>();
            builder.Services.AddSingleton<AppEventBus>();
            builder.Services.ConfigureHttpJsonOptions(opts =>
                opts.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

            var app = builder.Build();

            app.Use(async (context, next) =>
            {
                context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                await next();
            });

            // Прозрачная отдача settings.json и файлов вкладок из Main/Save/
            app.Use(async (context, next) =>
            {
                string reqPath = context.Request.Path.Value ?? string.Empty;

                if (string.Equals(reqPath, "/settings.json", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(ServerConfig.SaveSettingsPath))
                {
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.SendFileAsync(ServerConfig.SaveSettingsPath);
                    return;
                }

                if (reqPath.StartsWith("/tabs/", StringComparison.OrdinalIgnoreCase) ||
                    reqPath.StartsWith("/save-tabs/", StringComparison.OrdinalIgnoreCase))
                {
                    string prefix = reqPath.StartsWith("/tabs/", StringComparison.OrdinalIgnoreCase) ? "/tabs/" : "/save-tabs/";
                    string rel = reqPath[prefix.Length..].Replace('/', Path.DirectorySeparatorChar);
                    string saveCandidate = Path.GetFullPath(Path.Combine(ServerConfig.SaveDataDir, rel));

                    if (saveCandidate.StartsWith(Path.GetFullPath(ServerConfig.SaveDataDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                        File.Exists(saveCandidate))
                    {
                        await context.Response.SendFileAsync(saveCandidate);
                        return;
                    }
                }

                await next();
            });

            var fileProvider = new PhysicalFileProvider(ServerConfig.AppVersionDir);
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = fileProvider,
                ServeUnknownFileTypes = true
            });

            app.MapHomeDockApi();
            return app;
        }
    }
}