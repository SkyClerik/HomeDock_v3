using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HomeDockServer
{
    public sealed class TabManifestEntry
    {
        public string Id { get; set; } = string.Empty;
        public string TemplateId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    public partial class TabService
    {
        private static readonly List<string> ImageExtensions = new() { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

        private static readonly Regex MetaTitleReadRegex = new(
            "<meta\\s+name=[\"']tab-title[\"']\\s+content=[\"'](.*?)[\"']",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex MetaTitleReplaceRegex = new(
            "(<meta\\s+name=[\"']tab-title[\"']\\s+content=[\"'])(.*?)([\"'])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private string ActiveTabsPath => Path.Combine(ServerConfig.AppVersionDir, ServerConfig.TabsDir);
        private string ActiveTemplatesPath => Path.Combine(ServerConfig.AppVersionDir, ServerConfig.TemplatesDir);

        public TabService()
        {
            EnsureMigratedToUnifiedManifest();
        }

        public List<TabInfo> GetTabs()
        {
            var result = new List<TabInfo>();
            if (!Directory.Exists(ActiveTabsPath))
                return result;

            var disabledModules = ReadDisabledModulesSet();

            foreach (string folderPath in Directory.GetDirectories(ActiveTabsPath).OrderBy(x => x))
            {
                string folderName = Path.GetFileName(folderPath);
                if (disabledModules.Contains(folderName))
                    continue;

                string tabFile = Path.Combine(folderPath, "tab.html");
                if (!File.Exists(tabFile))
                    continue;

                string title = ExtractTabTitle(tabFile, folderName);

                result.Add(new TabInfo(
                    Id: folderName,
                    Dir: $"{ServerConfig.TabsDir}/{folderName}",
                    File: $"{ServerConfig.TabsDir}/{folderName}/tab.html",
                    Title: title
                ));
            }
            return result;
        }

        public string GetRandomWallpaperUrl(string? tabDir)
        {
            if (string.IsNullOrWhiteSpace(tabDir))
                return string.Empty;

            string folderName = Path.GetFileName(tabDir.TrimEnd('/', '\\'));
            string saveWpDir = Path.Combine(ServerConfig.SaveDataDir, folderName, "wallpapers");
            string activeWpDir = Path.Combine(ActiveTabsPath, folderName, "wallpapers");

            string targetWpDir = Directory.Exists(saveWpDir) ? saveWpDir : activeWpDir;
            if (!Directory.Exists(targetWpDir))
                return string.Empty;

            string[] images = Directory.GetFiles(targetWpDir)
                .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .ToArray();

            if (images.Length == 0)
                return string.Empty;

            string chosenFile = Path.GetFileName(images[Random.Shared.Next(images.Length)]);
            return $"/save-tabs/{Uri.EscapeDataString(folderName)}/wallpapers/{Uri.EscapeDataString(chosenFile)}";
        }

        public JsonArray GetTemplates()
        {
            var list = new JsonArray();
            if (!Directory.Exists(ActiveTemplatesPath))
                return list;

            foreach (string filePath in Directory.GetFiles(ActiveTemplatesPath).OrderBy(x => x))
            {
                string ext = Path.GetExtension(filePath).ToLowerInvariant();
                if (ext is not (".zip" or ".rar"))
                    continue;

                string fileName = Path.GetFileName(filePath);
                string defaultName = Path.GetFileNameWithoutExtension(filePath);
                JsonObject manifestObj = ReadRawTemplateManifest(filePath, ext, defaultName);
                manifestObj["file"] = fileName;

                list.Add(manifestObj);
            }
            return list;
        }

        public string ToggleSingleInstanceModule(ToggleModuleRequest req)
        {
            string folderId = Path.GetFileName(req.FolderId.Trim());
            if (string.IsNullOrWhiteSpace(folderId))
                throw new ArgumentException("Не указан id модуля.");

            JsonObject settingsObj = File.Exists(ServerConfig.SaveSettingsPath)
                ? JsonNode.Parse(File.ReadAllText(ServerConfig.SaveSettingsPath))?.AsObject() ?? new JsonObject()
                : new JsonObject();

            var disabledArr = settingsObj["disabledModules"] as JsonArray ?? new JsonArray();
            var list = disabledArr.Select(x => x?.ToString() ?? "")
                                  .Where(x => !string.IsNullOrWhiteSpace(x))
                                  .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (req.Enabled)
                list.Remove(folderId);
            else
                list.Add(folderId);

            var newArr = new JsonArray();
            foreach (var item in list.OrderBy(x => x))
                newArr.Add(item);

            settingsObj["disabledModules"] = newArr;

            var jsonOpts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()
            };
            File.WriteAllText(ServerConfig.SaveSettingsPath, settingsObj.ToJsonString(jsonOpts));

            return req.Enabled ? "Модуль включен" : "Модуль отключен (данные сохранены)";
        }

        public List<JsonObject> GetBuiltInModules()
        {
            var result = new List<JsonObject>();
            if (!Directory.Exists(ActiveTabsPath))
                return result;

            var disabled = ReadDisabledModulesSet();

            foreach (string dir in Directory.GetDirectories(ActiveTabsPath).OrderBy(x => x))
            {
                string folderName = Path.GetFileName(dir);
                string manifestPath = Path.Combine(dir, "manifest.json");
                if (!File.Exists(manifestPath)) continue;

                try
                {
                    var obj = JsonNode.Parse(File.ReadAllText(manifestPath))?.AsObject();
                    if (obj != null && obj["singleInstance"]?.GetValue<bool>() == true)
                    {
                        obj["folderId"] = folderName;
                        obj["enabled"] = !disabled.Contains(folderName);
                        result.Add(obj);
                    }
                }
                catch { }
            }
            return result;
        }

        private static HashSet<string> ReadDisabledModulesSet()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(ServerConfig.SaveSettingsPath)) return set;
            try
            {
                var obj = JsonNode.Parse(File.ReadAllText(ServerConfig.SaveSettingsPath))?.AsObject();
                if (obj?["disabledModules"] is JsonArray arr)
                {
                    foreach (var item in arr)
                    {
                        string val = item?.ToString() ?? "";
                        if (!string.IsNullOrWhiteSpace(val)) set.Add(val);
                    }
                }
            }
            catch { }
            return set;
        }

        public Dictionary<string, string> SaveTabsOrder(List<TabOrderItem> tabs)
        {
            if (!Directory.Exists(ActiveTabsPath))
                throw new DirectoryNotFoundException("Директория вкладок не найдена.");

            Directory.CreateDirectory(ServerConfig.SaveDataDir);

            var existingEntries = ReadTabsManifest().ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
            var tempItems = new List<(int Index, string OldId, string OldActivePath, string TmpActivePath, string? OldDataPath, string? TmpDataPath, string NewTitle, string TemplateId)>();

            try
            {
                // Фаза 1: Переносим во временные имена
                for (int i = 0; i < tabs.Count; i++)
                {
                    var item = tabs[i];
                    string oldId = Path.GetFileName(item.Id.Trim());
                    string oldActivePath = Path.Combine(ActiveTabsPath, oldId);
                    if (string.IsNullOrEmpty(oldId) || !Directory.Exists(oldActivePath))
                        continue;

                    string tmpActive = Path.Combine(ActiveTabsPath, $"__tmp_reorder_{i}_{oldId}");
                    try
                    {
                        Directory.Move(oldActivePath, tmpActive);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        throw new FolderLockedException(oldId, ex);
                    }

                    string oldDataPath = Path.Combine(ServerConfig.SaveDataDir, oldId);
                    string? tmpData = null;
                    if (Directory.Exists(oldDataPath))
                    {
                        tmpData = Path.Combine(ServerConfig.SaveDataDir, $"__tmp_reorder_{i}_{oldId}");
                        try
                        {
                            Directory.Move(oldDataPath, tmpData);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            if (Directory.Exists(tmpActive))
                                Directory.Move(tmpActive, oldActivePath);
                            throw new FolderLockedException(oldId, ex);
                        }
                    }

                    string templateId = existingEntries.TryGetValue(oldId, out var prev) && !string.IsNullOrWhiteSpace(prev.TemplateId)
                        ? prev.TemplateId
                        : ReadTemplateIdFromFolder(tmpActive);

                    tempItems.Add((i, oldId, oldActivePath, tmpActive, Directory.Exists(oldDataPath) ? oldDataPath : (tmpData != null ? oldDataPath : null), tmpData, item.Title.Trim(), templateId));
                }

                // Даём Windows 100 мс отпустить дескрипторы после массового переименования
                System.Threading.Thread.Sleep(100);

                // Фаза 2: Присваиваем финальные имена
                var renamedMap = new Dictionary<string, string>();
                var updatedManifestList = new List<TabManifestEntry>();

                foreach (var (index, oldId, _, tmpActive, _, tmpData, newTitle, templateId) in tempItems)
                {
                    string baseSlug = Regex.Replace(oldId, @"^\d+_", "");
                    string newId = $"{10 + index}_{baseSlug}";

                    string newActivePath = Path.Combine(ActiveTabsPath, newId);
                    Directory.Move(tmpActive, newActivePath);

                    string newDataPath = Path.Combine(ServerConfig.SaveDataDir, newId);
                    if (tmpData != null)
                        Directory.Move(tmpData, newDataPath);
                    else
                        Directory.CreateDirectory(newDataPath);

                    renamedMap[oldId] = newId;

                    string effectiveTitle = !string.IsNullOrEmpty(newTitle)
                        ? newTitle
                        : ExtractTabTitle(Path.Combine(newActivePath, "tab.html"), newId);

                    UpdateTabMetaTitle(newActivePath, effectiveTitle);

                    updatedManifestList.Add(new TabManifestEntry
                    {
                        Id = newId,
                        TemplateId = templateId,
                        Title = effectiveTitle
                    });
                }

                WriteTabsManifest(updatedManifestList);
                return renamedMap;
            }
            catch
            {
                // Если что-то пошло не так — возвращаем все временные папки обратно на свои места
                foreach (var item in tempItems)
                {
                    try
                    {
                        if (Directory.Exists(item.TmpActivePath) && !Directory.Exists(item.OldActivePath))
                            Directory.Move(item.TmpActivePath, item.OldActivePath);

                        if (item.TmpDataPath != null && item.OldDataPath != null &&
                            Directory.Exists(item.TmpDataPath) && !Directory.Exists(item.OldDataPath))
                            Directory.Move(item.TmpDataPath, item.OldDataPath);
                    }
                    catch { }
                }
                throw;
            }
        }

        public string DeleteTab(string id, string mode)
        {
            string tabId = Path.GetFileName(id.Trim());
            string activeTarget = Path.Combine(ActiveTabsPath, tabId);
            string dataTarget = Path.Combine(ServerConfig.SaveDataDir, tabId);

            if (string.IsNullOrEmpty(tabId) || (!Directory.Exists(activeTarget) && !Directory.Exists(dataTarget)))
                throw new DirectoryNotFoundException("Папка вкладки не найдена.");

            // Удаляем запись из единого реестра tabs_manifest.json
            var list = ReadTabsManifest();
            list.RemoveAll(x => string.Equals(x.Id, tabId, StringComparison.OrdinalIgnoreCase));
            WriteTabsManifest(list);

            if (mode == "permanent")
            {
                if (Directory.Exists(activeTarget)) Directory.Delete(activeTarget, true);
                if (Directory.Exists(dataTarget)) Directory.Delete(dataTarget, true);
                return "Вкладка удалена навсегда";
            }

            Directory.CreateDirectory(ServerConfig.TrashDir);
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string destPath = Path.Combine(ServerConfig.TrashDir, $"{tabId}__{timestamp}");

            if (Directory.Exists(dataTarget))
            {
                Directory.Move(dataTarget, destPath);
                if (Directory.Exists(activeTarget))
                    Directory.Delete(activeTarget, true);
            }
            else if (Directory.Exists(activeTarget))
            {
                Directory.Move(activeTarget, destPath);
            }

            Directory.SetLastWriteTime(destPath, DateTime.Now);
            return $"Перемещено в {destPath}";
        }

        public void SaveJsonData(string relPath, object data)
        {
            string cleanRel = relPath.Replace('\\', '/').TrimStart('/');
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            string serialized = JsonSerializer.Serialize(data, options);

            if (string.Equals(cleanRel, "settings.json", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(ServerConfig.SaveRootDir);
                File.WriteAllText(ServerConfig.SaveSettingsPath, serialized);
                return;
            }

            if (cleanRel.StartsWith("tabs/", StringComparison.OrdinalIgnoreCase) &&
                cleanRel.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                string subPath = cleanRel["tabs/".Length..];
                string saveDest = Path.GetFullPath(Path.Combine(ServerConfig.SaveDataDir, subPath));
                string activeDest = Path.GetFullPath(Path.Combine(ActiveTabsPath, subPath));

                if (!saveDest.StartsWith(Path.GetFullPath(ServerConfig.SaveDataDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Недопустимый путь сохранения.");

                Directory.CreateDirectory(Path.GetDirectoryName(saveDest)!);
                File.WriteAllText(saveDest, serialized);

                if (Directory.Exists(Path.GetDirectoryName(activeDest)))
                    File.WriteAllText(activeDest, serialized);

                return;
            }

            throw new UnauthorizedAccessException("Недопустимый путь сохранения.");
        }

        public string CreateTabFromTemplate(CreateTabRequest req)
        {
            string archivePath = Path.Combine(ActiveTemplatesPath, Path.GetFileName(req.Template.Trim()));
            if (string.IsNullOrWhiteSpace(req.Template) || !File.Exists(archivePath))
                throw new FileNotFoundException("Файл шаблона не найден.");

            string folderName = string.IsNullOrWhiteSpace(req.Folder)
                ? $"tab_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"
                : req.Folder.Trim();

            folderName = Regex.Replace(folderName, @"[^a-zA-Z0-9_\-]", "_");
            string activeTargetDir = Path.Combine(ActiveTabsPath, folderName);
            string dataTargetDir = Path.Combine(ServerConfig.SaveDataDir, folderName);

            if (Directory.Exists(activeTargetDir) || Directory.Exists(dataTargetDir))
                throw new InvalidOperationException($"Папка \"{folderName}\" уже существует!");

            Directory.CreateDirectory(activeTargetDir);
            ExtractArchive(archivePath, activeTargetDir);

            string title = !string.IsNullOrWhiteSpace(req.Title)
                ? req.Title.Trim()
                : ExtractTabTitle(Path.Combine(activeTargetDir, "tab.html"), folderName);

            UpdateTabMetaTitle(activeTargetDir, title);

            Directory.CreateDirectory(dataTargetDir);
            string templateId = ReadTemplateIdFromFolder(activeTargetDir);
            if (string.IsNullOrWhiteSpace(templateId))
                templateId = Path.GetFileNameWithoutExtension(archivePath);

            var manifestList = ReadTabsManifest();
            manifestList.RemoveAll(x => string.Equals(x.Id, folderName, StringComparison.OrdinalIgnoreCase));
            manifestList.Add(new TabManifestEntry
            {
                Id = folderName,
                TemplateId = templateId,
                Title = title
            });
            WriteTabsManifest(manifestList);

            string initialData = Path.Combine(activeTargetDir, "data.json");
            if (File.Exists(initialData))
                File.Copy(initialData, Path.Combine(dataTargetDir, "data.json"), true);

            return folderName;
        }

        private void EnsureMigratedToUnifiedManifest()
        {
            var manifestList = ReadTabsManifest();
            var knownIds = new HashSet<string>(manifestList.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            Directory.CreateDirectory(ServerConfig.SaveDataDir);

            string legacySaveTabs = Path.Combine(ServerConfig.SaveRootDir, "tabs");
            var candidateFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (Directory.Exists(ActiveTabsPath))
            {
                foreach (var d in Directory.GetDirectories(ActiveTabsPath))
                    candidateFolders.Add(Path.GetFileName(d));
            }
            if (Directory.Exists(legacySaveTabs))
            {
                foreach (var d in Directory.GetDirectories(legacySaveTabs))
                    candidateFolders.Add(Path.GetFileName(d));
            }

            bool changed = false;

            foreach (string folderName in candidateFolders.OrderBy(x => x))
            {
                string activeDir = Path.Combine(ActiveTabsPath, folderName);
                string legacyDir = Path.Combine(legacySaveTabs, folderName);
                string targetDataDir = Path.Combine(ServerConfig.SaveDataDir, folderName);

                Directory.CreateDirectory(targetDataDir);

                // Переносим пользовательские файлы в Save/data/<id> и удаляем дубли из activeDir
                MoveUserAssetsToDataDir(activeDir, targetDataDir, deleteFromSource: true);
                MoveUserAssetsToDataDir(legacyDir, targetDataDir, deleteFromSource: true);

                if (!knownIds.Contains(folderName))
                {
                    string title = File.Exists(Path.Combine(activeDir, "tab.html"))
                        ? ExtractTabTitle(Path.Combine(activeDir, "tab.html"), folderName)
                        : folderName;

                    string templateId = Directory.Exists(activeDir)
                        ? ReadTemplateIdFromFolder(activeDir)
                        : string.Empty;

                    manifestList.Add(new TabManifestEntry
                    {
                        Id = folderName,
                        TemplateId = templateId,
                        Title = title
                    });
                    knownIds.Add(folderName);
                    changed = true;
                }
            }

            if (changed || !File.Exists(ServerConfig.TabsManifestPath))
                WriteTabsManifest(manifestList);
        }

        private static void MoveUserAssetsToDataDir(string sourceDir, string targetDataDir, bool deleteFromSource)
        {
            if (!Directory.Exists(sourceDir))
                return;

            string dataJson = Path.Combine(sourceDir, "data.json");
            if (File.Exists(dataJson))
            {
                string dstJson = Path.Combine(targetDataDir, "data.json");
                if (!File.Exists(dstJson))
                    File.Copy(dataJson, dstJson, true);
                if (deleteFromSource)
                    File.Delete(dataJson);
            }

            foreach (string subFolderName in new[] { "wallpapers", "images" })
            {
                string srcSub = Path.Combine(sourceDir, subFolderName);
                if (Directory.Exists(srcSub))
                {
                    CopyDirectoryRecursive(srcSub, Path.Combine(targetDataDir, subFolderName));
                    if (deleteFromSource)
                        Directory.Delete(srcSub, true);
                }
            }
        }

        private static void CopyDirectoryRecursive(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string sub in Directory.GetDirectories(src))
                CopyDirectoryRecursive(sub, Path.Combine(dst, Path.GetFileName(sub)));
        }

        public static List<TabManifestEntry> ReadTabsManifest()
        {
            var list = new List<TabManifestEntry>();
            if (!File.Exists(ServerConfig.TabsManifestPath))
                return list;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(ServerConfig.TabsManifestPath));
                if (doc.RootElement.TryGetProperty("tabs", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in arr.EnumerateArray())
                    {
                        string id = el.TryGetProperty("id", out var idP) ? idP.GetString() ?? "" : "";
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        list.Add(new TabManifestEntry
                        {
                            Id = id,
                            TemplateId = el.TryGetProperty("template_id", out var tidP) ? tidP.GetString() ?? "" : "",
                            Title = el.TryGetProperty("title", out var tP) ? tP.GetString() ?? id : id
                        });
                    }
                }
            }
            catch { }

            return list;
        }

        public static void WriteTabsManifest(List<TabManifestEntry> entries)
        {
            Directory.CreateDirectory(ServerConfig.SaveRootDir);
            var arr = new JsonArray();
            foreach (var item in entries)
            {
                arr.Add(new JsonObject
                {
                    ["id"] = item.Id,
                    ["template_id"] = item.TemplateId,
                    ["title"] = item.Title
                });
            }

            var root = new JsonObject { ["tabs"] = arr };
            var opts = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            File.WriteAllText(ServerConfig.TabsManifestPath, root.ToJsonString(opts));
        }

        private static string ReadTemplateIdFromFolder(string tabDir)
        {
            string manifestPath = Path.Combine(tabDir, "manifest.json");
            if (!File.Exists(manifestPath))
                return string.Empty;

            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                if (doc.RootElement.TryGetProperty("id", out var idProp))
                    return idProp.GetString() ?? string.Empty;
            }
            catch { }
            return string.Empty;
        }

        private string ExtractTabTitle(string tabFile, string fallbackTitle)
        {
            try
            {
                string headChunk = File.ReadAllText(tabFile);
                if (headChunk.Length > 1024)
                    headChunk = headChunk.Substring(0, 1024);

                var match = MetaTitleReadRegex.Match(headChunk);
                if (match.Success && match.Groups.Count > 1)
                    return match.Groups[1].Value;

                return fallbackTitle;
            }
            catch
            {
                return fallbackTitle;
            }
        }

        private void UpdateTabMetaTitle(string tabFolderPath, string newTitle)
        {
            string tabHtmlPath = Path.Combine(tabFolderPath, "tab.html");
            if (!File.Exists(tabHtmlPath))
                return;

            string htmlText = File.ReadAllText(tabHtmlPath);
            string safeTitle = newTitle.Replace("\"", "&quot;");

            if (MetaTitleReplaceRegex.IsMatch(htmlText))
            {
                htmlText = MetaTitleReplaceRegex.Replace(
                    htmlText,
                    m => m.Groups[1].Value + safeTitle + m.Groups[3].Value,
                    1);
            }
            else
            {
                htmlText = $"<meta name=\"tab-title\" content=\"{safeTitle}\">\n" + htmlText;
            }

            File.WriteAllText(tabHtmlPath, htmlText);
        }

        private JsonObject ReadRawTemplateManifest(string filePath, string ext, string defaultName)
        {
            try
            {
                string? jsonText = null;
                if (ext == ".zip")
                {
                    using ZipArchive archive = ZipFile.OpenRead(filePath);
                    var entry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase));
                    if (entry != null)
                    {
                        using var reader = new StreamReader(entry.Open());
                        jsonText = reader.ReadToEnd();
                    }
                }
                else if (ext == ".rar")
                {
                    foreach (string exe in new[] { "unrar", "rar" })
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = exe,
                            Arguments = $"p -inul \"{filePath}\" manifest.json",
                            RedirectStandardOutput = true,
                            CreateNoWindow = true
                        };
                        using var proc = Process.Start(psi);
                        if (proc != null)
                        {
                            string output = proc.StandardOutput.ReadToEnd();
                            proc.WaitForExit();
                            if (proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
                            {
                                jsonText = output;
                                break;
                            }
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(jsonText))
                {
                    var parsed = JsonNode.Parse(jsonText)?.AsObject();
                    if (parsed != null)
                    {
                        if (!parsed.ContainsKey("id")) parsed["id"] = defaultName;
                        if (!parsed.ContainsKey("name")) parsed["name"] = defaultName;
                        return parsed;
                    }
                }
            }
            catch { }

            return new JsonObject
            {
                ["id"] = defaultName,
                ["name"] = defaultName,
                ["description"] = ""
            };
        }

        private void ExtractArchive(string archivePath, string targetDir)
        {
            string ext = Path.GetExtension(archivePath).ToLowerInvariant();
            if (ext == ".zip")
            {
                ZipFile.ExtractToDirectory(archivePath, targetDir);
                return;
            }

            if (ext == ".rar")
            {
                foreach (string exe in new[] { "unrar", "rar" })
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = $"x -y \"{archivePath}\" \"{targetDir}{Path.DirectorySeparatorChar}\"",
                        CreateNoWindow = true
                    };

                    using var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        proc.WaitForExit();
                        if (proc.ExitCode == 0)
                            return;
                    }
                }
                throw new InvalidOperationException("Для распаковки .rar нужен WinRAR/UnRAR в PATH. Используйте .zip.");
            }
        }

        public List<string> GetTabWallpapersList(string tabId)
        {
            string cleanId = Path.GetFileName(tabId.Trim());
            string wpDir = Path.Combine(ServerConfig.SaveDataDir, cleanId, "wallpapers");
            if (!Directory.Exists(wpDir))
                return new List<string>();

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp" };

            return Directory.GetFiles(wpDir)
                .Where(f => allowed.Contains(Path.GetExtension(f)))
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrEmpty(n))
                .OrderBy(n => n)
                .ToList()!;
        }

        public List<string> AddTabWallpapers(string tabId, string[] sourcePaths)
        {
            string cleanId = Path.GetFileName(tabId.Trim());
            if (string.IsNullOrWhiteSpace(cleanId))
                throw new ArgumentException("Не указана вкладка.");

            string wpDir = Path.Combine(ServerConfig.SaveDataDir, cleanId, "wallpapers");
            Directory.CreateDirectory(wpDir);

            var added = new List<string>();
            foreach (string src in sourcePaths)
            {
                if (string.IsNullOrWhiteSpace(src) || !File.Exists(src)) continue;
                string fileName = Path.GetFileName(src);
                string dst = Path.Combine(wpDir, fileName);

                // Если файл с таким именем уже есть — добавляем суффикс, чтобы не перезатереть
                if (File.Exists(dst))
                {
                    string stem = Path.GetFileNameWithoutExtension(fileName);
                    string ext = Path.GetExtension(fileName);
                    fileName = $"{stem}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 10000}{ext}";
                    dst = Path.Combine(wpDir, fileName);
                }

                File.Copy(src, dst, true);
                added.Add(fileName);
            }
            return added;
        }

        public void DeleteTabWallpaper(string tabId, string fileName)
        {
            string cleanId = Path.GetFileName(tabId.Trim());
            string cleanFile = Path.GetFileName(fileName.Trim());
            string target = Path.Combine(ServerConfig.SaveDataDir, cleanId, "wallpapers", cleanFile);
            if (File.Exists(target))
                File.Delete(target);
        }

    }
}
