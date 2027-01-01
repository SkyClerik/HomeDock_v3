using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HomeDockLauncher
{
    public sealed class ReleaseManager
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

        public string RootDir { get; }
        public string MainDir { get; }
        public string AppDir { get; }
        public string OldAppDir { get; }
        public string DefaultSaveDir { get; }

        private string BootstrapPath => Path.Combine(MainDir, "bootstrap.json");

        public ReleaseManager()
        {
            RootDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            MainDir = Path.Combine(RootDir, "Main");
            AppDir = Path.Combine(MainDir, "HomeDock");
            OldAppDir = Path.Combine(MainDir, "HomeDock_old");
            DefaultSaveDir = Path.Combine(MainDir, "Save");

            Directory.CreateDirectory(MainDir);
            Directory.CreateDirectory(DefaultSaveDir);
            Directory.CreateDirectory(Path.Combine(DefaultSaveDir, "data"));
        }

        public string? FindActiveAppDir()
        {
            if (IsValidHomeDockManifest(AppDir))
                return AppDir;

            if (!Directory.Exists(MainDir))
                return null;

            return Directory.GetDirectories(MainDir)
                .Where(d => !string.Equals(Path.GetFileName(d), "Save", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(d).EndsWith("_old", StringComparison.OrdinalIgnoreCase) &&
                            IsValidHomeDockManifest(d))
                .OrderByDescending(d => ParseVersion(ReadManifest(d).Version))
                .FirstOrDefault();
        }

        private static bool IsValidHomeDockManifest(string dir)
        {
            string manifestPath = Path.Combine(dir, "manifest.json");
            if (!File.Exists(manifestPath))
                return false;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var r = doc.RootElement;
                return r.TryGetProperty("name", out var n) &&
                       string.Equals(n.GetString()?.Trim(), "Home DOCK", StringComparison.OrdinalIgnoreCase) &&
                       r.TryGetProperty("version", out _);
            }
            catch
            {
                return false;
            }
        }

        public VersionManifest ReadManifest(string versionDir)
        {
            var m = new VersionManifest();
            string manifestPath = Path.Combine(versionDir, "manifest.json");
            if (!File.Exists(manifestPath))
                return m;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var r = doc.RootElement;
                if (r.TryGetProperty("name", out var name)) m.Name = name.GetString() ?? m.Name;
                if (r.TryGetProperty("version", out var ver)) m.Version = ver.GetString()?.TrimStart('v', 'V') ?? m.Version;
                if (r.TryGetProperty("author", out var auth)) m.Author = auth.GetString() ?? m.Author;
                if (r.TryGetProperty("host", out var host)) m.Host = host.GetString() ?? m.Host;
                if (r.TryGetProperty("port", out var port) && port.TryGetInt32(out int p)) m.Port = p;
                if (r.TryGetProperty("run_status", out var status)) m.RunStatus = status.GetString() ?? m.RunStatus;
                if (r.TryGetProperty("repository", out var repo)) m.Repository = repo.GetString() ?? m.Repository;
                if (r.TryGetProperty("update_branch", out var br)) m.UpdateBranch = br.GetString() ?? m.UpdateBranch;

                if (r.TryGetProperty("update_manifest_url_win", out var muw)) m.UpdateManifestUrlWin = muw.GetString() ?? string.Empty;
                if (r.TryGetProperty("update_manifest_url_linux", out var mul)) m.UpdateManifestUrlLinux = mul.GetString() ?? string.Empty;
                if (r.TryGetProperty("update_zip_url_win", out var zuw)) m.UpdateZipUrlWin = zuw.GetString() ?? string.Empty;
                if (r.TryGetProperty("update_zip_url_linux", out var zul)) m.UpdateZipUrlLinux = zul.GetString() ?? string.Empty;
            }
            catch { }
            return m;
        }

        public string ResolveActiveSaveDir()
        {
            if (File.Exists(BootstrapPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(BootstrapPath));
                    if (doc.RootElement.TryGetProperty("customSavePath", out var p))
                    {
                        string custom = p.GetString()?.Trim() ?? string.Empty;
                        if (!string.IsNullOrEmpty(custom))
                        {
                            Directory.CreateDirectory(custom);
                            return custom;
                        }
                    }
                }
                catch { }
            }

            Directory.CreateDirectory(DefaultSaveDir);
            return DefaultSaveDir;
        }

        public LauncherSettings LoadUserSettings(VersionManifest manifest)
        {
            var cfg = new LauncherSettings
            {
                Host = manifest.Host,
                Port = manifest.Port
            };

            string activeSaveDir = ResolveActiveSaveDir();
            if (!string.Equals(activeSaveDir, DefaultSaveDir, StringComparison.OrdinalIgnoreCase))
                cfg.CustomSavePath = activeSaveDir;

            string settingsPath = Path.Combine(activeSaveDir, "settings.json");
            if (!File.Exists(settingsPath))
                return cfg;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                var r = doc.RootElement;
                if (r.TryGetProperty("launcher", out var launcher) && launcher.ValueKind == JsonValueKind.Object &&
                    launcher.TryGetProperty("windowMode", out var wm) &&
                    Enum.TryParse<WindowDisplayMode>(wm.GetString(), true, out var parsedMode))
                {
                    cfg.WindowMode = parsedMode;
                }
                else if (r.TryGetProperty("windowMode", out var wmFlat) &&
                    Enum.TryParse<WindowDisplayMode>(wmFlat.GetString(), true, out var parsedFlat))
                {
                    cfg.WindowMode = parsedFlat;
                }
            }
            catch { }
            return cfg;
        }

        public void SaveLauncherSettings(LauncherSettings cfg)
        {
            string targetSaveDir = string.IsNullOrWhiteSpace(cfg.CustomSavePath)
                ? DefaultSaveDir
                : Path.GetFullPath(cfg.CustomSavePath.Trim());

            Directory.CreateDirectory(targetSaveDir);
            Directory.CreateDirectory(Path.Combine(targetSaveDir, "data"));

            var bootObj = new JsonObject
            {
                ["customSavePath"] = string.Equals(targetSaveDir, DefaultSaveDir, StringComparison.OrdinalIgnoreCase)
                    ? ""
                    : targetSaveDir
            };
            var jsonOpts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            File.WriteAllText(BootstrapPath, bootObj.ToJsonString(jsonOpts));

            string settingsPath = Path.Combine(targetSaveDir, "settings.json");
            JsonObject rootObj = File.Exists(settingsPath)
                ? JsonNode.Parse(File.ReadAllText(settingsPath))?.AsObject() ?? new JsonObject()
                : new JsonObject();

            rootObj.Remove("windowMode");

            if (rootObj["launcher"] is not JsonObject launcherObj)
            {
                launcherObj = new JsonObject();
                rootObj["launcher"] = launcherObj;
            }
            launcherObj["windowMode"] = cfg.WindowMode.ToString();

            File.WriteAllText(settingsPath, rootObj.ToJsonString(jsonOpts));
        }

        public async Task<(bool HasUpdate, string RemoteVersion, VersionManifest LocalManifest, string RawJson)> CheckUpdateAsync()
        {
            string? currentDir = FindActiveAppDir();
            var local = currentDir != null ? ReadManifest(currentDir) : new VersionManifest();

            string manifestUrl;
            if (OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(local.UpdateManifestUrlWin))
                manifestUrl = local.UpdateManifestUrlWin.Trim();
            else if (!OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(local.UpdateManifestUrlLinux))
                manifestUrl = local.UpdateManifestUrlLinux.Trim();
            else if (!string.IsNullOrWhiteSpace(local.UpdateManifestUrl))
                manifestUrl = local.UpdateManifestUrl.Trim();
            else
                manifestUrl = $"{local.Repository.TrimEnd('/')}/raw/refs/heads/{local.UpdateBranch}/Main/HomeDock/manifest.json";

            using var req = new HttpRequestMessage(HttpMethod.Get, $"{manifestUrl}?nocache={Guid.NewGuid():N}");
            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
            req.Headers.Add("Pragma", "no-cache");

            using var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(json);
            string remoteVer = doc.RootElement.TryGetProperty("version", out var v)
                ? (v.GetString()?.TrimStart('v', 'V') ?? "0.0.0")
                : "0.0.0";

            bool hasUpdate = currentDir == null || ParseVersion(remoteVer) > ParseVersion(local.Version);
            return (hasUpdate, remoteVer, local, json);
        }

        /// <summary>
        /// Скачивает новую версию, переименовывает текущую папку в HomeDock_old,
        /// разворачивает чистую папку HomeDock и восстанавливает вкладки из Save.
        /// </summary>
        public async Task<string> DownloadAndStageUpdateAsync(VersionManifest currentManifest, string? currentActiveDir, Action<string> onStatus)
        {
            string repo = currentManifest.Repository.TrimEnd('/');
            string zipUrl;
            if (OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(currentManifest.UpdateZipUrlWin))
                zipUrl = currentManifest.UpdateZipUrlWin.Trim();
            else if (!OperatingSystem.IsWindows() && !string.IsNullOrWhiteSpace(currentManifest.UpdateZipUrlLinux))
                zipUrl = currentManifest.UpdateZipUrlLinux.Trim();
            else if (!string.IsNullOrWhiteSpace(currentManifest.UpdateZipUrl))
                zipUrl = currentManifest.UpdateZipUrl.Trim();
            else
                zipUrl = $"{repo}/archive/refs/heads/{currentManifest.UpdateBranch}.zip";

            string tempRoot = Path.Combine(Path.GetTempPath(), $"HomeDock_upd_{Guid.NewGuid():N}");
            string zipFile = Path.Combine(tempRoot, "release.zip");
            string extractDir = Path.Combine(tempRoot, "extracted");
            Directory.CreateDirectory(extractDir);
            try
            {
                onStatus("Скачивание релиза с GitHub...");
                byte[] bytes = await _http.GetByteArrayAsync($"{zipUrl}?nocache={Guid.NewGuid():N}");
                await File.WriteAllBytesAsync(zipFile, bytes);
                onStatus("Распаковка архива...");
                ZipFile.ExtractToDirectory(zipFile, extractDir);
                string? sourceRoot = FindProjectRoot(extractDir);
                if (sourceRoot == null)
                    throw new InvalidOperationException("В архиве не найдены index.html и manifest.json.");
                // Чистим старый бэкап, если он остался от прошлых запусков
                if (Directory.Exists(OldAppDir))
                {
                    try { Directory.Delete(OldAppDir, true); } catch { }
                }
                // Переименовываем текущую рабочую папку в HomeDock_old
                if (!string.IsNullOrEmpty(currentActiveDir) && Directory.Exists(currentActiveDir))
                {
                    onStatus("Резервное переименование в HomeDock_old...");
                    Directory.Move(currentActiveDir, OldAppDir);
                }
                if (Directory.Exists(AppDir))
                    Directory.Delete(AppDir, true);
                onStatus("Развертывание новой версии в Main/HomeDock...");
                CopyDirectoryRecursive(sourceRoot, AppDir);
                // Если в архиве не было бинарника BrowserBridge, копируем его из HomeDock_old
                string bridgeName = OperatingSystem.IsWindows() ? "BrowserBridge.exe" : "BrowserBridge";
                string newBridge = Path.Combine(AppDir, bridgeName);
                string oldBridge = Path.Combine(OldAppDir, bridgeName);
                if (!File.Exists(newBridge) && File.Exists(oldBridge))
                {
                    File.Copy(oldBridge, newBridge, true);
                }
                // На Linux обязательно выдаем права на выполнение
                if (!OperatingSystem.IsWindows() && File.Exists(newBridge))
                {
                    File.SetUnixFileMode(newBridge,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
                onStatus("Восстановление вкладок из Save...");
                string activeSaveDir = ResolveActiveSaveDir();
                RestoreTabsFromSave(AppDir, activeSaveDir);
                return AppDir;
            }
            catch
            {
                // При ошибке распаковки возвращаем HomeDock_old обратно
                RollbackOldVersion();
                throw;
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }
        public void CleanupOldVersion()
        {
            if (Directory.Exists(OldAppDir))
            {
                try { Directory.Delete(OldAppDir, true); } catch { }
            }
        }
        public void RollbackOldVersion()
        {
            if (!Directory.Exists(OldAppDir))
                return;
            try
            {
                if (Directory.Exists(AppDir))
                    Directory.Delete(AppDir, true);
                Directory.Move(OldAppDir, AppDir);
            }
            catch { }
        }
        private void RestoreTabsFromSave(string newVersionDir, string saveDir)
        {
            string manifestFile = Path.Combine(saveDir, "tabs_manifest.json");
            string saveDataDir = Path.Combine(saveDir, "data");
            string newTabsDir = Path.Combine(newVersionDir, "tabs");
            string templatesDir = Path.Combine(newVersionDir, "templates");
            Directory.CreateDirectory(newTabsDir);
            if (!File.Exists(manifestFile))
                return;
            var templateIndex = BuildTemplateIndex(templatesDir);
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestFile));
                if (!doc.RootElement.TryGetProperty("tabs", out var tabsArr) || tabsArr.ValueKind != JsonValueKind.Array)
                    return;
                foreach (var item in tabsArr.EnumerateArray())
                {
                    string folderName = item.TryGetProperty("id", out var idP) ? idP.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(folderName)) continue;
                    string templateId = item.TryGetProperty("template_id", out var tidP) ? tidP.GetString() ?? "" : "";
                    string title = item.TryGetProperty("title", out var tP) ? tP.GetString() ?? folderName : folderName;
                    string targetTabFolder = Path.Combine(newTabsDir, folderName);
                    Directory.CreateDirectory(targetTabFolder);
                    if (!string.IsNullOrWhiteSpace(templateId) && templateIndex.TryGetValue(templateId, out string? archivePath))
                    {
                        ExtractTemplateArchive(archivePath, targetTabFolder);
                        UpdateTabHtmlTitle(Path.Combine(targetTabFolder, "tab.html"), title);
                    }
                    string savedTabDataFolder = Path.Combine(saveDataDir, folderName);
                    if (Directory.Exists(savedTabDataFolder))
                    {
                        CopyDirectoryRecursive(savedTabDataFolder, targetTabFolder);
                    }
                }
            }
            catch { }
        }
        private static Dictionary<string, string> BuildTemplateIndex(string templatesDir)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(templatesDir))
                return map;
            foreach (string file in Directory.GetFiles(templatesDir))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".zip") continue;
                try
                {
                    using var archive = ZipFile.OpenRead(file);
                    var entry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase));
                    if (entry != null)
                    {
                        using var stream = entry.Open();
                        using var doc = JsonDocument.Parse(stream);
                        if (doc.RootElement.TryGetProperty("id", out var idProp))
                        {
                            string? id = idProp.GetString();
                            if (!string.IsNullOrWhiteSpace(id))
                                map[id] = file;
                        }
                    }
                }
                catch { }
            }
            return map;
        }
        private static void ExtractTemplateArchive(string archivePath, string targetDir)
        {
            if (Path.GetExtension(archivePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                ZipFile.ExtractToDirectory(archivePath, targetDir, overwriteFiles: true);
            }
        }
        private static void UpdateTabHtmlTitle(string tabHtmlPath, string title)
        {
            if (!File.Exists(tabHtmlPath)) return;
            string html = File.ReadAllText(tabHtmlPath);
            string safeTitle = title.Replace("\"", "&quot;");
            var rx = new Regex(@"(<meta\s+name=[""']tab-title[""']\s+content=[""'])(.*?)([""'])", RegexOptions.IgnoreCase);

            html = rx.IsMatch(html)
                ? rx.Replace(html, m => m.Groups[1].Value + safeTitle + m.Groups[3].Value, 1)
                : $"<meta name=\"tab-title\" content=\"{safeTitle}\">\n" + html;

            File.WriteAllText(tabHtmlPath, html);
        }

        private static string? FindProjectRoot(string dir, int depth = 0)
        {
            if (depth > 5 || !Directory.Exists(dir)) return null;
            if (File.Exists(Path.Combine(dir, "index.html")) && File.Exists(Path.Combine(dir, "manifest.json")))
                return dir;
            foreach (var sub in Directory.GetDirectories(dir))
            {
                var found = FindProjectRoot(sub, depth + 1);
                if (found != null) return found;
            }
            return null;
        }
        public static void CopyDirectoryRecursive(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string sub in Directory.GetDirectories(src))
                CopyDirectoryRecursive(sub, Path.Combine(dst, Path.GetFileName(sub)));
        }
        public static Version ParseVersion(string ver)
        {
            string clean = Regex.Replace(ver.TrimStart('v', 'V'), @"[^0-9.]", "");
            return Version.TryParse(clean, out var parsed) ? parsed : new Version(0, 0, 0);
        }
    }
}