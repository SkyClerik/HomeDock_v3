using BrowserBridge;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Hosting;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace HomeDockServer
{
    /// <summary>
    /// Регистрация всех HTTP API маршрутов приложения.
    /// </summary>
    public static class ApiEndpoints
    {
        private static readonly TabScriptService _scriptService = new TabScriptService();

        public static void MapHomeDockApi(this WebApplication app)
        {
            MapGetEndpoints(app);
            MapPostEndpoints(app);
        }

        private static void MapGetEndpoints(WebApplication app)
        {
            // 1. Сканирование вкладок
            app.MapGet("/api/tabs", (TabService tabService) => Results.Ok(tabService.GetTabs()));

            // 2. Случайные обои вкладки
            app.MapGet("/api/tab-wallpaper", (string? dir, TabService tabService) =>
                Results.Ok(new { url = tabService.GetRandomWallpaperUrl(dir) }));

            app.MapGet("/api/wallpapers/list", (string? tabId, TabService tabs) =>
            {
                if (string.IsNullOrWhiteSpace(tabId)) return Results.Ok(Array.Empty<string>());
                return Results.Ok(tabs.GetTabWallpapersList(tabId));
            });

            app.MapPost("/api/wallpapers/pick-and-add", (PickWallpaperRequest req, SystemInteractionService sys, TabService tabs) =>
            {
                try
                {
                    string picked = sys.ShowPickDialog("imgs");
                    if (string.IsNullOrWhiteSpace(picked))
                        return Results.Ok(new { status = "cancel", files = Array.Empty<string>() });

                    string[] paths = picked.Split('|', StringSplitOptions.RemoveEmptyEntries);
                    var added = tabs.AddTabWallpapers(req.TabId, paths);
                    return Results.Ok(new { status = "ok", files = added });
                }
                catch (Exception ex)
                {
                    return Results.Ok(new { status = "error", message = ex.Message });
                }
            });

            app.MapPost("/api/wallpapers/delete", (DeleteWallpaperRequest req, TabService tabs) =>
            {
                tabs.DeleteTabWallpaper(req.TabId, req.FileName);
                return Results.Ok(new { status = "ok" });
            });

            // 3. Прокси YouTube oEmbed
            app.MapGet("/api/yt-oembed", async (string? url, SystemInteractionService sysService) =>
            {
                if (string.IsNullOrWhiteSpace(url))
                    return Results.BadRequest(new { status = "error", message = "URL не передан" });

                var (success, data, error) = await sysService.GetYoutubeOembedAsync(url);
                return success
                    ? Results.Ok(new { status = "ok", data })
                    : Results.Ok(new { status = "error", message = error });
            });

            // 4. Список шаблонов
            app.MapGet("/api/templates", (TabService tabs) => Results.Ok(tabs.GetTemplates()));
            app.MapGet("/api/modules", (TabService tabs) => Results.Ok(tabs.GetBuiltInModules()));

            app.MapGet("/api/tabs-manifest", () =>
            {
                if (!File.Exists(ServerConfig.TabsManifestPath))
                    return Results.Text("{\"tabs\":[]}", "application/json");
                return Results.Text(File.ReadAllText(ServerConfig.TabsManifestPath), "application/json");
            });

            app.MapPost("/api/toggle-module", (ToggleModuleRequest req, TabService tabs) =>
            {
                try
                {
                    string msg = tabs.ToggleSingleInstanceModule(req);
                    return Results.Ok(new { status = "ok", message = msg });
                }
                catch (Exception ex)
                {
                    return Results.Ok(new { status = "error", message = ex.Message });
                }
            });

            // 5. Отдача локальной картинки с любого диска ПК
            app.MapGet("/api/local-image", (string? path) =>
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    return Results.NotFound("Image not found");

                var provider = new FileExtensionContentTypeProvider();
                if (!provider.TryGetContentType(path, out string? contentType))
                    contentType = "application/octet-stream";

                return Results.File(Path.GetFullPath(path), contentType);
            });

            // 6. Метаданные приложения
            app.MapGet("/api/app-info", () => Results.Ok(new
            {
                author = ServerConfig.AppAuthor,
                name = ServerConfig.AppName,
                version = ServerConfig.AppVersion,
                full_title = ServerConfig.AppNameAndVersion,
                subtitles = ServerConfig.Subtitles
            }));

            // 7. Список открытых вкладок браузеров
            app.MapGet("/api/browser-tabs", async (HttpRequest req, BrowserTabsService browserTabs) =>
            {
                var tabs = await browserTabs.GetOpenBrowserTabsAsync(req.Headers.UserAgent.ToString());
                return Results.Ok(tabs);
            });

            // 8. Характеристики и состояние ПК
            app.MapGet("/api/system-info", (SystemInteractionService sysService) => Results.Ok(sysService.GetDetailedSystemInfo()));

            // 9. Постоянный SSE-поток шины событий
            app.MapGet("/api/events", async (HttpContext ctx, AppEventBus bus, CancellationToken ct) =>
            {
                ctx.Response.Headers.ContentType = "text/event-stream";
                ctx.Response.Headers.CacheControl = "no-cache";
                ctx.Response.Headers.Connection = "keep-alive";

                var (clientId, reader) = bus.ConnectClient();
                try
                {
                    await foreach (var msg in reader.ReadAllAsync(ct))
                    {
                        await ctx.Response.WriteAsync($"event: {msg.Event}\ndata: {msg.PayloadJson}\n\n", ct);
                        await ctx.Response.Body.FlushAsync(ct);
                    }
                }
                catch (OperationCanceledException) { }
                finally
                {
                    bus.DisconnectClient(clientId);
                }
            });

        }

        private static void MapPostEndpoints(WebApplication app)
        {
            // POST-1. Сохранение порядка вкладок
            app.MapPost("/api/save-tabs-order", (SaveTabsOrderRequest req, TabService tabService) =>
            {
                try
                {
                    var renamed = tabService.SaveTabsOrder(req.Tabs);
                    return Results.Ok(new { status = "ok", renamed });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(new { status = "error", message = ex.Message });
                }
            });

            // POST-2. Удаление вкладки
            app.MapPost("/api/delete-tab", (DeleteTabRequest req, TabService tabService) =>
            {
                try
                {
                    string msg = tabService.DeleteTab(req.Id, req.Mode);
                    return Results.Ok(new { status = "ok", message = msg });
                }
                catch (DirectoryNotFoundException ex)
                {
                    return Results.NotFound(new { status = "error", message = ex.Message });
                }
                catch (Exception ex)
                {
                    return Results.Problem(ex.Message);
                }
            });

            // POST-3. Диалог выбора файла/папки
            app.MapPost("/api/pick-path", (PickPathRequest req, SystemInteractionService sysService) =>
                Results.Ok(new { status = "ok", path = sysService.ShowPickDialog(req.Mode) }));

            // POST-4. Сохранение JSON-данных
            app.MapPost("/api/save-data", (SaveDataRequest req, TabService tabService) =>
            {
                try
                {
                    tabService.SaveJsonData(req.Path, req.Data);
                    return Results.Ok(new { status = "ok", message = "Сохранено" });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(new { status = "error", message = ex.Message });
                }
            });

            // POST-5. Открытие директории в Проводнике
            app.MapPost("/api/open-dir", (OpenDirRequest req, SystemInteractionService sysService) =>
            {
                var (success, msg) = sysService.OpenDirectory(req.Path);
                return Results.Ok(new { status = success ? "ok" : "error", message = msg });
            });

            // POST-6. Запуск файла на ПК
            app.MapPost("/api/run", (RunAppRequest req, SystemInteractionService sysService) =>
            {
                var (success, msg) = sysService.RunApplication(req);
                return Results.Ok(new { status = success ? "ok" : "error", message = msg });
            });

            // POST-7. Создание новой вкладки из шаблона
            app.MapPost("/api/create-tab", (CreateTabRequest req, TabService tabService) =>
            {
                try
                {
                    string folder = tabService.CreateTabFromTemplate(req);
                    return Results.Ok(new { status = "ok", folder });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(new { status = "error", message = ex.Message });
                }
            });

            // POST-8. Грациозное выключение сервера
            app.MapPost("/api/shutdown", (AppEventBus bus, IHostApplicationLifetime lifetime) =>
            {
                _ = Task.Run(async () =>
                {
                    await bus.BroadcastAndWaitAllAsync("app:before-shutdown", new { reason = "shutdown" }, timeoutMs: 4000);
                    lifetime.StopApplication();
                });
                return Results.Ok(new { status = "ok", clients = bus.ConnectedClientsCount });
            });

            // POST-10. Рантайм-компилятор C#
            app.MapPost("/api/tab-script", async (HttpContext httpContext) =>
            {
                try
                {
                    string bodyText;
                    using (var reader = new StreamReader(httpContext.Request.Body, System.Text.Encoding.UTF8))
                    {
                        bodyText = await reader.ReadToEndAsync();
                    }

                    string moduleKey = string.Empty;
                    string action = string.Empty;
                    string payloadJson = "{}";

                    if (!string.IsNullOrWhiteSpace(bodyText))
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(bodyText);
                        var root = doc.RootElement;
                        if (root.TryGetProperty("moduleKey", out var mk1)) moduleKey = mk1.GetString() ?? "";
                        else if (root.TryGetProperty("module_key", out var mk2)) moduleKey = mk2.GetString() ?? "";

                        if (root.TryGetProperty("action", out var act1)) action = act1.GetString() ?? "";
                        if (root.TryGetProperty("payloadJson", out var pj1)) payloadJson = pj1.GetString() ?? "{}";
                    }

                    var result = await _scriptService.ExecuteTabScriptAsync(moduleKey, action, payloadJson);
                    return Results.Ok(new
                    {
                        success = result.Success,
                        data = result.Data,
                        error = result.Error
                    });
                }
                catch (Exception ex)
                {
                    return Results.Ok(new
                    {
                        success = false,
                        data = (string?)null,
                        error = ex.ToString()
                    });
                }
            });

            // POST-11. Универсальный прием событий из браузера в шину сервера
            app.MapPost("/api/events/emit", async (HttpRequest req, AppEventBus bus) =>
            {
                using var doc = await JsonDocument.ParseAsync(req.Body);
                var root = doc.RootElement;

                string eventName = root.TryGetProperty("event", out var e) ? e.GetString() ?? "" : "";
                string? clientId = root.TryGetProperty("clientId", out var c) ? c.GetString() : null;
                string payloadJson = root.TryGetProperty("payload", out var p) ? p.GetRawText() : "{}";

                if (string.IsNullOrWhiteSpace(eventName))
                    return Results.BadRequest(new { status = "error", message = "Не указано имя события" });

                await bus.ReceiveFromClientAsync(eventName, clientId, payloadJson);
                return Results.Ok(new { status = "ok" });
            });

            // POST-12. Отправка системного уведомления / модального окна клиентам
            app.MapPost("/api/save-tabs-order", (SaveTabsOrderRequest req, TabService tabService) =>
            {
                try
                {
                    var renamed = tabService.SaveTabsOrder(req.Tabs);
                    return Results.Ok(new { status = "ok", renamed });
                }
                catch (FolderLockedException ex)
                {
                    return Results.BadRequest(new
                    {
                        status = "error",
                        code = "FOLDER_LOCKED",
                        folder = ex.FolderName
                    });
                }
                catch (Exception ex)
                {
                    return Results.BadRequest(new { status = "error", code = "UNKNOWN_ERROR", message = ex.Message });
                }
            });

        }
    }
}
