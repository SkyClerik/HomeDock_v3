using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

//public static string AppRepository { get; private set; } = "https://github.com/SkyClerik/HomeDock";
//public static string UpdateManifestUrl { get; private set; } = "https://raw.githubusercontent.com/SkyClerik/HomeDock/refs/heads/main/src/manifest.json";
//public static string UpdateZipUrl { get; private set; } = "https://github.com/SkyClerik/HomeDock/archive/refs/heads/main.zip";

namespace HomeDockServer
{
    public static class ServerConfig
    {
        private const string ManifestFileName = "manifest.json";

        public static string AppAuthor { get; private set; } = "SkyClerik";
        public static string AppName { get; private set; } = "Home DOCK";
        public static string AppVersion { get; private set; } = string.Empty;
        public static string AppDescription { get; private set; } = "Локальное стартовое окно и рабочий хаб для ссылок, софта и заметок";
        public static string AppRepository { get; private set; } = "https://github.com/SkyClerik/HomeDock";
        public static string UpdateManifestUrl { get; private set; } = "https://raw.githubusercontent.com/SkyClerik/HomeDock/refs/heads/main/src/manifest.json";
        public static string UpdateZipUrl { get; private set; } = "https://github.com/SkyClerik/HomeDock/archive/refs/heads/main.zip";

        public static string AppFullTitle => $"{AppAuthor} {AppName} {AppVersion}";
        public static string AppNameAndVersion => $"{AppName} {AppVersion}";

        public static string AppVersionDir { get; private set; } = AppContext.BaseDirectory;
        public static string SaveRootDir { get; private set; } = Path.Combine(AppContext.BaseDirectory, "Save");

        public static string SaveDataDir => Path.Combine(SaveRootDir, "data");
        public static string TabsManifestPath => Path.Combine(SaveRootDir, "tabs_manifest.json");
        public static string SaveSettingsPath => Path.Combine(SaveRootDir, "settings.json");

        public static string SaveBatsDir => Path.Combine(SaveRootDir, "bats");
        public static string BackupsDir => Path.Combine(SaveRootDir, "backups");
        public const string DeletedTabsDir = "deleted_tabs";
        public static string TrashDir => Path.Combine(BackupsDir, DeletedTabsDir);

        public const string TabsDir = "tabs";
        public const string TemplatesDir = "templates";

        public static string Host { get; private set; } = "127.0.0.1";
        public static int Port { get; private set; } = 8080;
        public static string RunStatus { get; set; } = "active";

        public static readonly List<string> Subtitles = new()
        {
            "Мое личное стартовое окно для ссылок и софта.",
            "Центр управления полетами и полезными закладками.",
            "Все нужные инструменты под рукой в один клик.",
            "Локальный хаб для проектов, заметок и идей.",
            "Твое рабочее пространство без лишнего шума."
        };

        public static void InitializePaths(string[] args)
        {
            string baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? argAppDir = GetArgValue(args, "--app-dir");
            string? argSaveDir = GetArgValue(args, "--save-dir");

            SaveRootDir = !string.IsNullOrWhiteSpace(argSaveDir)
                ? Path.GetFullPath(argSaveDir)
                : Path.Combine(baseDir, "Save");

            if (!string.IsNullOrWhiteSpace(argAppDir) && Directory.Exists(argAppDir))
            {
                AppVersionDir = Path.GetFullPath(argAppDir);
            }
            else
            {
                var latestVersionDir = Directory.GetDirectories(baseDir, "HomeDock_v*")
                    .OrderByDescending(d => d)
                    .FirstOrDefault();

                AppVersionDir = latestVersionDir ?? baseDir;
            }

            Directory.CreateDirectory(SaveRootDir);
            Directory.CreateDirectory(SaveDataDir);
            Directory.CreateDirectory(SaveBatsDir);

            Directory.CreateDirectory(Path.Combine(AppVersionDir, TabsDir));
            Directory.CreateDirectory(Path.Combine(AppVersionDir, TemplatesDir));
        }

        public static void LoadFromManifest()
        {
            string manifestPath = Path.Combine(AppVersionDir, ManifestFileName);
            if (File.Exists(manifestPath))
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    JsonElement root = doc.RootElement;

                    if (root.TryGetProperty("host", out var hostProp) && hostProp.ValueKind == JsonValueKind.String)
                    {
                        string? rawHost = hostProp.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(rawHost)) Host = rawHost;
                    }

                    if (root.TryGetProperty("port", out var portProp))
                        TryApplyPort(portProp);

                    if (root.TryGetProperty("run_status", out var runStatus) && !string.IsNullOrWhiteSpace(runStatus.GetString()))
                        RunStatus = runStatus.GetString()!.Trim();

                    if (root.TryGetProperty("author", out var author) && !string.IsNullOrWhiteSpace(author.GetString()))
                        AppAuthor = author.GetString()!.Trim();

                    if (root.TryGetProperty("name", out var name) && !string.IsNullOrWhiteSpace(name.GetString()))
                        AppName = name.GetString()!.Trim();

                    if (root.TryGetProperty("version", out var version) && !string.IsNullOrWhiteSpace(version.GetString()))
                    {
                        string rawVer = version.GetString()!.Trim();
                        AppVersion = rawVer.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? rawVer : $"v{rawVer}";
                    }

                    if (root.TryGetProperty("description", out var desc))
                        AppDescription = desc.GetString() ?? string.Empty;

                    if (root.TryGetProperty("repository", out var repo))
                    {
                        string rawRepo = repo.GetString()?.Trim().TrimEnd('/') ?? string.Empty;
                        if (rawRepo.Length > "https://github.com".Length && rawRepo.Contains("github.com"))
                            AppRepository = rawRepo;
                    }

                    if (root.TryGetProperty("update_manifest_url", out var manifestUrl))
                        UpdateManifestUrl = manifestUrl.GetString()?.Trim() ?? string.Empty;

                    if (root.TryGetProperty("update_zip_url", out var zipUrl))
                        UpdateZipUrl = zipUrl.GetString()?.Trim() ?? string.Empty;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Config] Не удалось прочитать {ManifestFileName}: {ex.Message}");
                }
            }

            EnsureUserSettingsFile();
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(SaveSettingsPath));
                if (doc.RootElement.TryGetProperty("server", out var srv) && srv.ValueKind == JsonValueKind.Object)
                {
                    if (srv.TryGetProperty("host", out var h) && !string.IsNullOrWhiteSpace(h.GetString()))
                        Host = h.GetString()!.Trim();

                    if (srv.TryGetProperty("port", out var p))
                        TryApplyPort(p);
                }
            }
            catch { }
        }

        private static void EnsureUserSettingsFile()
        {
            if (File.Exists(SaveSettingsPath))
                return;

            var defaultObj = new JsonObject
            {
                ["theme"] = "styles-ubuntu.css",
                ["lastSeenVersion"] = false,
                ["server"] = new JsonObject
                {
                    ["host"] = Host,
                    ["port"] = Port
                },
                ["launcher"] = new JsonObject
                {
                    ["windowMode"] = "TrayAndTaskbar",
                    ["customSavePath"] = ""
                }
            };

            var opts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            File.WriteAllText(SaveSettingsPath, defaultObj.ToJsonString(opts));
        }

        private static void TryApplyPort(JsonElement portProp)
        {
            if (portProp.ValueKind == JsonValueKind.Number && portProp.TryGetInt32(out int parsedPort) && parsedPort is >= 1 and <= 65535)
                Port = parsedPort;
            else if (portProp.ValueKind == JsonValueKind.String && int.TryParse(portProp.GetString()?.Trim(), out int strPort) && strPort is >= 1 and <= 65535)
                Port = strPort;
        }

        private static string? GetArgValue(string[] args, string key)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }
    }
}