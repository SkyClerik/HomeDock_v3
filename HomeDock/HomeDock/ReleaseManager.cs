//using System.Diagnostics;
//using System.IO.Compression;
//using System.Text.Json;
//using System.Text.Json.Nodes;
//using System.Text.RegularExpressions;

//namespace HomeDockLauncher
//{
//    public sealed class ReleaseManager
//    {
//        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

//        public string RootDir { get; }
//        public string MainDir { get; }
//        public string DefaultSaveDir { get; }

//        public ReleaseManager()
//        {
//            RootDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
//            MainDir = Path.Combine(RootDir, "Main");
//            DefaultSaveDir = Path.Combine(MainDir, "Save");

//            Directory.CreateDirectory(MainDir);
//            Directory.CreateDirectory(DefaultSaveDir);
//            Directory.CreateDirectory(Path.Combine(DefaultSaveDir, "data"));
//        }

//        public string? FindLatestVersionDir()
//        {
//            if (!Directory.Exists(MainDir))
//                return null;

//            return Directory.GetDirectories(MainDir)
//                .Where(d => !string.Equals(Path.GetFileName(d), "Save", StringComparison.OrdinalIgnoreCase) &&
//                            IsValidHomeDockManifest(d))
//                .OrderByDescending(d => ParseVersion(ReadManifest(d).Version))
//                .FirstOrDefault();
//        }

//        private static bool IsValidHomeDockManifest(string dir)
//        {
//            string manifestPath = Path.Combine(dir, "manifest.json");
//            if (!File.Exists(manifestPath))
//                return false;

//            try
//            {
//                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
//                var r = doc.RootElement;
//                return r.TryGetProperty("name", out var n) &&
//                       string.Equals(n.GetString()?.Trim(), "Home DOCK", StringComparison.OrdinalIgnoreCase) &&
//                       r.TryGetProperty("version", out _);
//            }
//            catch
//            {
//                return false;
//            }
//        }


//        public VersionManifest ReadManifest(string versionDir)
//        {
//            string manifestPath = Path.Combine(versionDir, "manifest.json");
//            var m = new VersionManifest();
//            if (!File.Exists(manifestPath))
//                return m;

//            try
//            {
//                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
//                var r = doc.RootElement;

//                if (r.TryGetProperty("name", out var n)) m.Name = n.GetString() ?? m.Name;
//                if (r.TryGetProperty("version", out var v)) m.Version = v.GetString()?.TrimStart('v', 'V') ?? m.Version;
//                if (r.TryGetProperty("author", out var a)) m.Author = a.GetString() ?? m.Author;
//                if (r.TryGetProperty("host", out var h)) m.Host = h.GetString() ?? m.Host;
//                if (r.TryGetProperty("port", out var p) && p.ValueKind == JsonValueKind.Number) m.Port = p.GetInt32();
//                if (r.TryGetProperty("run_status", out var rs)) m.RunStatus = rs.GetString() ?? m.RunStatus;
//                if (r.TryGetProperty("repository", out var repo)) m.Repository = repo.GetString()?.TrimEnd('/') ?? m.Repository;
//                if (r.TryGetProperty("update_branch", out var br) && !string.IsNullOrWhiteSpace(br.GetString()))
//                    m.UpdateBranch = br.GetString()!.Trim();
//                if (r.TryGetProperty("update_manifest_url", out var mu)) m.UpdateManifestUrl = mu.GetString() ?? "";
//                if (r.TryGetProperty("update_zip_url", out var zu)) m.UpdateZipUrl = zu.GetString() ?? "";
//            }
//            catch { }

//            return m;
//        }

//        public LauncherSettings LoadUserSettings(VersionManifest fallbackManifest)
//        {
//            var settings = new LauncherSettings
//            {
//                Host = fallbackManifest.Host,
//                Port = fallbackManifest.Port
//            };

//            string saveDir = ResolveActiveSaveDir();
//            string settingsFile = Path.Combine(saveDir, "settings.json");
//            if (!File.Exists(settingsFile))
//                return settings;

//            try
//            {
//                using var doc = JsonDocument.Parse(File.ReadAllText(settingsFile));
//                var root = doc.RootElement;

//                if (root.TryGetProperty("server", out var srv) && srv.ValueKind == JsonValueKind.Object)
//                {
//                    if (srv.TryGetProperty("host", out var h) && !string.IsNullOrWhiteSpace(h.GetString()))
//                        settings.Host = h.GetString()!.Trim();
//                    if (srv.TryGetProperty("port", out var p) && p.ValueKind == JsonValueKind.Number)
//                        settings.Port = p.GetInt32();
//                }

//                if (root.TryGetProperty("launcher", out var lnc) && lnc.ValueKind == JsonValueKind.Object)
//                {
//                    if (lnc.TryGetProperty("windowMode", out var wm) &&
//                        Enum.TryParse<WindowDisplayMode>(wm.GetString(), true, out var parsedMode))
//                    {
//                        settings.WindowMode = parsedMode;
//                    }
//                    if (lnc.TryGetProperty("customSavePath", out var csp))
//                        settings.CustomSavePath = csp.GetString()?.Trim() ?? "";
//                }
//            }
//            catch { }

//            return settings;
//        }

//        public void SaveLauncherSettings(LauncherSettings settings)
//        {
//            string bootstrapPath = Path.Combine(MainDir, "bootstrap.json");
//            var bootObj = new JsonObject { ["customSavePath"] = settings.CustomSavePath };
//            File.WriteAllText(bootstrapPath, bootObj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

//            string saveDir = ResolveActiveSaveDir();
//            Directory.CreateDirectory(saveDir);
//            string settingsFile = Path.Combine(saveDir, "settings.json");

//            JsonObject root;
//            if (File.Exists(settingsFile))
//                root = JsonNode.Parse(File.ReadAllText(settingsFile))?.AsObject() ?? new JsonObject();
//            else
//                root = new JsonObject { ["theme"] = "styles-ubuntu.css", ["lastSeenVersion"] = false };

//            root["server"] = new JsonObject
//            {
//                ["host"] = settings.Host,
//                ["port"] = settings.Port
//            };
//            root["launcher"] = new JsonObject
//            {
//                ["windowMode"] = settings.WindowMode.ToString(),
//                ["customSavePath"] = settings.CustomSavePath
//            };

//            var opts = new JsonSerializerOptions
//            {
//                WriteIndented = true,
//                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
//            };
//            File.WriteAllText(settingsFile, root.ToJsonString(opts));
//        }

//        public string ResolveActiveSaveDir()
//        {
//            string bootstrapPath = Path.Combine(MainDir, "bootstrap.json");
//            if (File.Exists(bootstrapPath))
//            {
//                try
//                {
//                    using var doc = JsonDocument.Parse(File.ReadAllText(bootstrapPath));
//                    if (doc.RootElement.TryGetProperty("customSavePath", out var csp))
//                    {
//                        string? custom = csp.GetString()?.Trim();
//                        if (!string.IsNullOrWhiteSpace(custom))
//                            return Path.GetFullPath(custom);
//                    }
//                }
//                catch { }
//            }
//            return DefaultSaveDir;
//        }

//        public async Task<(bool HasUpdate, string RemoteVersion, VersionManifest LocalManifest, string RawJson)> CheckUpdateAsync()
//        {
//            string? currentDir = FindLatestVersionDir();
//            var local = currentDir != null ? ReadManifest(currentDir) : new VersionManifest();

//            string manifestUrl = !string.IsNullOrWhiteSpace(local.UpdateManifestUrl)
//                ? local.UpdateManifestUrl.Trim()
//                : $"{local.Repository.TrimEnd('/')}/raw/refs/heads/{local.UpdateBranch}/Main/HomeDock/manifest.json";

//            if (!Uri.TryCreate(manifestUrl, UriKind.Absolute, out _))
//                throw new InvalidOperationException($"Некорректный URL манифеста: '{manifestUrl}'");

//            using var req = new HttpRequestMessage(HttpMethod.Get, $"{manifestUrl}?nocache={Guid.NewGuid():N}");
//            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
//            req.Headers.Add("Pragma", "no-cache");

//            using var resp = await _http.SendAsync(req);
//            resp.EnsureSuccessStatusCode();
//            string json = await resp.Content.ReadAsStringAsync();

//            using var doc = JsonDocument.Parse(json);
//            string remoteVer = doc.RootElement.TryGetProperty("version", out var v)
//                ? (v.GetString()?.TrimStart('v', 'V') ?? "0.0.0")
//                : "0.0.0";

//            bool hasUpdate = currentDir == null || ParseVersion(remoteVer) > ParseVersion(local.Version);
//            return (hasUpdate, remoteVer, local, json);
//        }


//        public async Task<string> DownloadAndBuildNewVersionAsync(VersionManifest localManifest, Action<string> onStatus)
//        {
//            string zipUrl = !string.IsNullOrWhiteSpace(localManifest.UpdateZipUrl)
//                ? localManifest.UpdateZipUrl
//                : $"{localManifest.Repository}/archive/refs/heads/{localManifest.UpdateBranch}.zip";

//            string tempRoot = Path.Combine(Path.GetTempPath(), $"HomeDock_Update_{Guid.NewGuid():N}");
//            Directory.CreateDirectory(tempRoot);
//            string zipFile = Path.Combine(tempRoot, "release.zip");

//            try
//            {
//                onStatus($"Скачивание ветки {localManifest.UpdateBranch}...");
//                byte[] bytes = await _http.GetByteArrayAsync(zipUrl);
//                await File.WriteAllBytesAsync(zipFile, bytes);

//                onStatus("Распаковка релиза...");
//                string extractDir = Path.Combine(tempRoot, "extracted");
//                ZipFile.ExtractToDirectory(zipFile, extractDir);

//                string sourceRoot = FindProjectRoot(extractDir)
//                    ?? throw new DirectoryNotFoundException("В архиве не найден index.html + manifest.json.");

//                var newManifest = ReadManifest(sourceRoot);
//                string cleanVer = Regex.Replace(newManifest.Version, @"[^0-9a-zA-Z._-]", "");
//                string targetVersionDir = Path.Combine(MainDir, $"HomeDock_v{cleanVer}");

//                if (Directory.Exists(targetVersionDir))
//                    Directory.Delete(targetVersionDir, true);

//                onStatus($"Сборка HomeDock_v{cleanVer}...");
//                CopyDirectoryRecursive(sourceRoot, targetVersionDir);

//                onStatus("Восстановление вкладок из Save/tabs...");
//                RestoreTabsFromSave(targetVersionDir, ResolveActiveSaveDir());

//                return targetVersionDir;
//            }
//            finally
//            {
//                try { Directory.Delete(tempRoot, true); } catch { }
//            }
//        }

//        private void RestoreTabsFromSave(string newVersionDir, string saveDir)
//        {
//            string manifestFile = Path.Combine(saveDir, "tabs_manifest.json");
//            string saveDataDir = Path.Combine(saveDir, "data");
//            string newTabsDir = Path.Combine(newVersionDir, "tabs");
//            string templatesDir = Path.Combine(newVersionDir, "templates");
//            Directory.CreateDirectory(newTabsDir);

//            if (!File.Exists(manifestFile))
//                return;

//            var templateIndex = BuildTemplateIndex(templatesDir);

//            try
//            {
//                using var doc = JsonDocument.Parse(File.ReadAllText(manifestFile));
//                if (!doc.RootElement.TryGetProperty("tabs", out var tabsArr) || tabsArr.ValueKind != JsonValueKind.Array)
//                    return;

//                foreach (var item in tabsArr.EnumerateArray())
//                {
//                    string folderName = item.TryGetProperty("id", out var idP) ? idP.GetString() ?? "" : "";
//                    if (string.IsNullOrWhiteSpace(folderName)) continue;

//                    string templateId = item.TryGetProperty("template_id", out var tidP) ? tidP.GetString() ?? "" : "";
//                    string title = item.TryGetProperty("title", out var tP) ? tP.GetString() ?? folderName : folderName;

//                    string targetTabFolder = Path.Combine(newTabsDir, folderName);
//                    Directory.CreateDirectory(targetTabFolder);

//                    if (!string.IsNullOrWhiteSpace(templateId) && templateIndex.TryGetValue(templateId, out string? archivePath))
//                    {
//                        ExtractTemplateArchive(archivePath, targetTabFolder);
//                        UpdateTabHtmlTitle(Path.Combine(targetTabFolder, "tab.html"), title);
//                    }

//                    string savedTabDataFolder = Path.Combine(saveDataDir, folderName);
//                    if (Directory.Exists(savedTabDataFolder))
//                    {
//                        CopyDirectoryRecursive(savedTabDataFolder, targetTabFolder);
//                    }
//                }
//            }
//            catch { }
//        }

//        private Dictionary<string, string> BuildTemplateIndex(string templatesDir)
//        {
//            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
//            if (!Directory.Exists(templatesDir))
//                return map;

//            foreach (string file in Directory.GetFiles(templatesDir))
//            {
//                string ext = Path.GetExtension(file).ToLowerInvariant();
//                if (ext == ".zip")
//                {
//                    try
//                    {
//                        using var zf = ZipFile.OpenRead(file);
//                        var entry = zf.Entries.FirstOrDefault(e => e.FullName.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase));
//                        if (entry != null)
//                        {
//                            using var s = entry.Open();
//                            using var doc = JsonDocument.Parse(s);
//                            if (doc.RootElement.TryGetProperty("id", out var idProp) && !string.IsNullOrWhiteSpace(idProp.GetString()))
//                            {
//                                map[idProp.GetString()!] = file;
//                                continue;
//                            }
//                        }
//                    }
//                    catch { }
//                }
//                map[Path.GetFileNameWithoutExtension(file)] = file;
//            }
//            return map;
//        }

//        private static void ExtractTemplateArchive(string archivePath, string targetDir)
//        {
//            if (archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
//            {
//                ZipFile.ExtractToDirectory(archivePath, targetDir, true);
//                return;
//            }

//            foreach (string exe in new[] { "unrar", "rar" })
//            {
//                try
//                {
//                    var psi = new ProcessStartInfo
//                    {
//                        FileName = exe,
//                        Arguments = $"x -y \"{archivePath}\" \"{targetDir}{Path.DirectorySeparatorChar}\"",
//                        CreateNoWindow = true
//                    };
//                    using var p = Process.Start(psi);
//                    if (p != null)
//                    {
//                        p.WaitForExit();
//                        if (p.ExitCode == 0) return;
//                    }
//                }
//                catch { }
//            }
//        }

//        private static void UpdateTabHtmlTitle(string tabHtmlPath, string title)
//        {
//            if (!File.Exists(tabHtmlPath) || string.IsNullOrWhiteSpace(title))
//                return;

//            string html = File.ReadAllText(tabHtmlPath);
//            string safeTitle = title.Replace("\"", "&quot;");
//            var rx = new Regex("(<meta\\s+name=[\"']tab-title[\"']\\s+content=[\"'])(.*?)([\"'])", RegexOptions.IgnoreCase);

//            html = rx.IsMatch(html)
//                ? rx.Replace(html, m => m.Groups[1].Value + safeTitle + m.Groups[3].Value, 1)
//                : $"<meta name=\"tab-title\" content=\"{safeTitle}\">\n" + html;

//            File.WriteAllText(tabHtmlPath, html);
//        }

//        private static string? FindProjectRoot(string dir, int depth = 0)
//        {
//            if (depth > 5 || !Directory.Exists(dir)) return null;
//            if (File.Exists(Path.Combine(dir, "index.html")) && File.Exists(Path.Combine(dir, "manifest.json")))
//                return dir;

//            foreach (var sub in Directory.GetDirectories(dir))
//            {
//                var found = FindProjectRoot(sub, depth + 1);
//                if (found != null) return found;
//            }
//            return null;
//        }

//        public static void CopyDirectoryRecursive(string src, string dst)
//        {
//            Directory.CreateDirectory(dst);
//            foreach (string file in Directory.GetFiles(src))
//                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
//            foreach (string sub in Directory.GetDirectories(src))
//                CopyDirectoryRecursive(sub, Path.Combine(dst, Path.GetFileName(sub)));
//        }

//        public static Version ParseVersion(string ver)
//        {
//            string clean = Regex.Replace(ver.TrimStart('v', 'V'), @"[^0-9.]", "");
//            return Version.TryParse(clean, out var parsed) ? parsed : new Version(0, 0, 0);
//        }
//    }
//}




using System.Diagnostics;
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
        public string DefaultSaveDir { get; }

        private string BootstrapPath => Path.Combine(MainDir, "bootstrap.json");

        public ReleaseManager()
        {
            RootDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            MainDir = Path.Combine(RootDir, "Main");
            DefaultSaveDir = Path.Combine(MainDir, "Save");

            Directory.CreateDirectory(MainDir);
            Directory.CreateDirectory(DefaultSaveDir);
            Directory.CreateDirectory(Path.Combine(DefaultSaveDir, "data"));
        }

        public string? FindLatestVersionDir()
        {
            if (!Directory.Exists(MainDir))
                return null;

            return Directory.GetDirectories(MainDir)
                .Where(d => !string.Equals(Path.GetFileName(d), "Save", StringComparison.OrdinalIgnoreCase) &&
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
                if (r.TryGetProperty("update_manifest_url", out var mu)) m.UpdateManifestUrl = mu.GetString() ?? m.UpdateManifestUrl;
                if (r.TryGetProperty("update_zip_url", out var zu)) m.UpdateZipUrl = zu.GetString() ?? m.UpdateZipUrl;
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
                if (r.TryGetProperty("host", out var h)) cfg.Host = h.GetString() ?? cfg.Host;
                if (r.TryGetProperty("port", out var port) && port.TryGetInt32(out int p)) cfg.Port = p;
                if (r.TryGetProperty("windowMode", out var wm) &&
                    Enum.TryParse<WindowDisplayMode>(wm.GetString(), true, out var parsedMode))
                {
                    cfg.WindowMode = parsedMode;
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

            rootObj["host"] = cfg.Host;
            rootObj["port"] = cfg.Port;
            rootObj["windowMode"] = cfg.WindowMode.ToString();

            File.WriteAllText(settingsPath, rootObj.ToJsonString(jsonOpts));
        }

        public async Task<(bool HasUpdate, string RemoteVersion, VersionManifest LocalManifest, string RawJson)> CheckUpdateAsync()
        {
            string? currentDir = FindLatestVersionDir();
            var local = currentDir != null ? ReadManifest(currentDir) : new VersionManifest();

            string manifestUrl = !string.IsNullOrWhiteSpace(local.UpdateManifestUrl)
                ? local.UpdateManifestUrl.Trim()
                : $"{local.Repository.TrimEnd('/')}/raw/refs/heads/{local.UpdateBranch}/Main/HomeDock/manifest.json";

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

        public async Task<string> DownloadAndBuildNewVersionAsync(VersionManifest currentManifest, Action<string> onStatus)
        {
            string repo = currentManifest.Repository.TrimEnd('/');
            string zipUrl = !string.IsNullOrWhiteSpace(currentManifest.UpdateZipUrl)
                ? currentManifest.UpdateZipUrl.Trim()
                : $"{repo}/archive/refs/heads/{currentManifest.UpdateBranch}.zip";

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

                var newManifest = ReadManifest(sourceRoot);
                string cleanVer = string.IsNullOrWhiteSpace(newManifest.Version) ? "new" : newManifest.Version;
                string targetVersionDir = Path.Combine(MainDir, $"HomeDock_v{cleanVer}");

                if (Directory.Exists(targetVersionDir))
                    Directory.Delete(targetVersionDir, true);

                onStatus($"Сборка HomeDock_v{cleanVer}...");
                CopyDirectoryRecursive(sourceRoot, targetVersionDir);

                string bridgeName = OperatingSystem.IsWindows() ? "BrowserBridge.exe" : "BrowserBridge";
                string newBridge = Path.Combine(targetVersionDir, bridgeName);
                string? prevDir = FindLatestVersionDir();
                if (!File.Exists(newBridge) && prevDir != null && File.Exists(Path.Combine(prevDir, bridgeName)))
                {
                    File.Copy(Path.Combine(prevDir, bridgeName), newBridge, true);
                }

                onStatus("Восстановление вкладок из Save...");
                string activeSaveDir = ResolveActiveSaveDir();
                RestoreTabsFromSave(targetVersionDir, activeSaveDir);

                return targetVersionDir;
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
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
            var rx = new Regex("(<meta\\s+name=[\"']tab-title[\"']\\s+content=[\"'])(.*?)([\"'])", RegexOptions.IgnoreCase);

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
