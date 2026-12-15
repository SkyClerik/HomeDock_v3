using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using HomeDockGlobal;
using HomeDockServer;
using Tab_19_pet_cs.Models;

namespace Tab_19_pet_cs
{
    public class PetRuntimeSession
    {
        public GameState State { get; set; } = new();
        public InventoryGrid BagGrid { get; } = new("bag", 4, 6);
        public Dictionary<string, ItemConfig> Items { get; set; } = new();
        public List<LocationConfig> Locations { get; set; } = new();
        public List<LootConfig> Loot { get; set; } = new();

        public string ActiveSubTab { get; set; } = "gear_inv";
        public string? EnhanceSlot { get; set; } = null;
        public string EnhanceBannerMsg { get; set; } = string.Empty;
        public bool EnhanceBannerOk { get; set; } = true;
        public DebugState Log { get; } = new();
        public bool IsLoaded { get; set; } = false;
    }

    public partial class PetGameModule : TabModuleBase
    {
        private static bool _busSubscribed = false;

        private string ResolveActualTabDir()
        {
            string clientTabDir = GetPayloadString("tabDir", "");
            if (!string.IsNullOrWhiteSpace(clientTabDir))
            {
                string relPath = clientTabDir.Trim().TrimStart('\\', '/').Replace('/', Path.DirectorySeparatorChar);
                string candidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, relPath));
                if (Directory.Exists(candidate))
                    return candidate;
            }
            return Context.TabDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        public string GetImagesBaseUrl()
        {
            string folderName = Path.GetFileName(ResolveActualTabDir());
            return $"tabs/{folderName}/img/";
        }

        private PetRuntimeSession GetSession()
        {
            var session = Context.GetOrCreateState<PetRuntimeSession>("pet_cs_session");
            if (!session.IsLoaded)
            {
                LoadConfigsAndState(session);
                session.IsLoaded = true;
            }

            if (!_busSubscribed)
            {
                EventBus.Subscribe<ItemDropEvent>(OnItemDroppedEvent);
                _busSubscribed = true;
            }

            return session;
        }

        private void LoadConfigsAndState(PetRuntimeSession session)
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            string actualTabDir = ResolveActualTabDir();

            try
            {
                string itemsPath = Path.Combine(actualTabDir, "config", "items.json");
                if (File.Exists(itemsPath))
                    session.Items = JsonSerializer.Deserialize<Dictionary<string, ItemConfig>>(File.ReadAllText(itemsPath), opts) ?? new();

                string locsPath = Path.Combine(actualTabDir, "config", "locations.json");
                if (File.Exists(locsPath))
                    session.Locations = JsonSerializer.Deserialize<List<LocationConfig>>(File.ReadAllText(locsPath), opts) ?? new();

                string lootPath = Path.Combine(actualTabDir, "config", "loot.json");
                if (File.Exists(lootPath))
                    session.Loot = JsonSerializer.Deserialize<List<LootConfig>>(File.ReadAllText(lootPath), opts) ?? new();

                string dataPath = GetSaveDataFilePath();
                string legacyLocalData = Path.Combine(actualTabDir, "data.json");

                if (!File.Exists(dataPath) && File.Exists(legacyLocalData))
                {
                    File.Copy(legacyLocalData, dataPath, true);
                    File.Delete(legacyLocalData);
                }

                if (File.Exists(dataPath))
                    session.State = JsonSerializer.Deserialize<GameState>(File.ReadAllText(dataPath), opts) ?? new();

            }
            catch (Exception ex)
            {
                session.Log.AddLog("⚠️ Ошибка загрузки JSON: " + ex.Message);
            }
            session.Log.AddLog($"[DEBUG] tabDir='{GetPayloadString("tabDir")}' | actualTabDir='{actualTabDir}' | dataPath='{GetSaveDataFilePath()}' (exists={File.Exists(GetSaveDataFilePath())})");

            EnsureEquipmentKeys(session.State);
            session.BagGrid.SyncFromState(session.State);
            session.Log.AddLog($"🐾 C#-движок загружен (предметов: {session.Items.Count}, локаций: {session.Locations.Count}).");
        }

        private void EnsureEquipmentKeys(GameState s)
        {
            string[] keys = { "rod", "pickaxe", "axe", "sickle", "shovel" };
            foreach (var k in keys)
            {
                if (!s.Equipment.ContainsKey(k))
                    s.Equipment[k] = null;
            }
        }

        public void SaveState(PetRuntimeSession session)
        {
            session.BagGrid.FlushToState(session.State);
            string dataPath = GetSaveDataFilePath();
            var json = JsonSerializer.Serialize(session.State, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dataPath, json);
        }

        public void OnNavCharacter() { GetSession().ActiveSubTab = "character"; }
        public void OnNavGeneral() { GetSession().ActiveSubTab = "general"; }
        public void OnNavGearInv() { GetSession().ActiveSubTab = "gear_inv"; }
        public void OnNavShop() { GetSession().ActiveSubTab = "shop"; }

        private Dictionary<string, object>? ParsePayloadDict()
        {
            if (string.IsNullOrWhiteSpace(Context.PayloadJson))
                return null;
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, object>>(Context.PayloadJson);
            }
            catch
            {
                return null;
            }
        }

        private string GetPayloadString(string prop, string def = "")
        {
            var dict = ParsePayloadDict();
            if (dict != null && dict.TryGetValue(prop, out var val) && val != null)
                return val.ToString() ?? def;
            return def;
        }

        private int GetPayloadInt(string prop, int def = -1)
        {
            var dict = ParsePayloadDict();
            if (dict != null && dict.TryGetValue(prop, out var val) && val != null)
            {
                if (int.TryParse(val.ToString(), out int parsed)) return parsed;
            }
            return def;
        }

        private string GetSaveDataFilePath()
        {
            string tabDir = ResolveActualTabDir();
            string tabFolderName = Path.GetFileName(tabDir);

            // Поднимаемся из Main/HomeDock/tabs/<tab_id> в корень Main/
            DirectoryInfo? tabsParent = Directory.GetParent(tabDir);        // Main/HomeDock/tabs
            DirectoryInfo? versionParent = tabsParent?.Parent;              // Main/HomeDock
            DirectoryInfo? mainDir = versionParent?.Parent;                 // Main

            string saveRoot = mainDir != null
                ? Path.Combine(mainDir.FullName, "Save")
                : Path.Combine(tabDir, "..", "..", "Save");

            // Учитываем bootstrap.json без JsonDocument (через обычный JsonSerializer)
            string bootstrapFile = mainDir != null ? Path.Combine(mainDir.FullName, "bootstrap.json") : "";
            if (!string.IsNullOrEmpty(bootstrapFile) && File.Exists(bootstrapFile))
            {
                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(bootstrapFile));
                    if (dict != null && dict.TryGetValue("customSavePath", out var custom) && !string.IsNullOrWhiteSpace(custom))
                        saveRoot = custom.Trim();
                }
                catch { }
            }

            string targetDir = Path.Combine(saveRoot, "data", tabFolderName);
            Directory.CreateDirectory(targetDir);
            return Path.Combine(targetDir, "data.json");
        }

    }
}
