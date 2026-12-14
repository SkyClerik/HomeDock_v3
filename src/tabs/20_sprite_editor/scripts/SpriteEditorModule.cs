using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using HomeDockGlobal;
using HomeDockGlobal.Signals;
using HomeDockServer;
using Tab_20_sprite_editor.Core;
using Tab_20_sprite_editor.Models;

namespace Tab_20_sprite_editor
{
    public class SpriteEditorSession
    {
        public AtlasProjectData Project { get; set; } = new();
        public int SelectedIndex { get; set; } = -1;

        // Параметры нарезки по размеру ячейки (Cell Size)
        public int CellW { get; set; } = 64;
        public int CellH { get; set; } = 64;
        public int OffsetX { get; set; } = 0;
        public int OffsetY { get; set; } = 0;
        public int PadX { get; set; } = 0;
        public int PadY { get; set; } = 0;

        // Параметры нарезки по количеству столбцов/строк (Grid Count)
        public int GridCols { get; set; } = 4;
        public int GridRows { get; set; } = 4;

        public string StatusMessage { get; set; } = "Выберите картинку с компьютера или готовый атлас из assets/atlases/";
    }

    public partial class SpriteEditorModule : TabModuleBase
    {
        private SpriteEditorSession GetSession()
        {
            return Context.GetOrCreateState<SpriteEditorSession>("sprite_editor_session");
        }

        private Dictionary<string, object>? ParsePayloadDict()
        {
            if (string.IsNullOrWhiteSpace(Context.PayloadJson)) return null;
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, object>>(Context.PayloadJson);
            }
            catch
            {
                return null;
            }
        }

        private string GetPayloadString(string key, string def = "")
        {
            var dict = ParsePayloadDict();
            if (dict != null && dict.TryGetValue(key, out var val) && val != null)
                return val.ToString() ?? def;
            return def;
        }

        private int GetPayloadInt(string key, int def = 0)
        {
            string raw = GetPayloadString(key, "");
            return int.TryParse(raw, out int res) ? res : def;
        }

        private void SyncSpritesFromPayloadIfPresent(SpriteEditorSession session)
        {
            string spritesJson = GetPayloadString("spritesJson", "");
            if (string.IsNullOrWhiteSpace(spritesJson)) return;

            try
            {
                var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var list = JsonSerializer.Deserialize<List<SpriteEntry>>(spritesJson, opts);
                if (list != null)
                    session.Project.Sprites = list;
            }
            catch { }
        }

        // --- Загрузка изображения с компьютера в assets/atlases/ ---
        public void OnUploadAtlasImage()
        {
            var session = GetSession();
            string fileName = Path.GetFileName(GetPayloadString("fileName", "atlas.png"));
            string base64Data = GetPayloadString("base64Data", "");
            int width = Math.Max(1, GetPayloadInt("width", 512));
            int height = Math.Max(1, GetPayloadInt("height", 512));

            if (string.IsNullOrEmpty(base64Data)) return;

            int commaIdx = base64Data.IndexOf(',');
            if (commaIdx >= 0)
                base64Data = base64Data.Substring(commaIdx + 1);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string outDir = Path.Combine(baseDir, "assets", "atlases");
            if (!Directory.Exists(outDir))
                Directory.CreateDirectory(outDir);

            string fullImgPath = Path.Combine(outDir, fileName);
            byte[] bytes = Convert.FromBase64String(base64Data);
            File.WriteAllBytes(fullImgPath, bytes);

            session.Project = new AtlasProjectData
            {
                ImageName = fileName,
                ImageUrl = $"assets/atlases/{fileName}",
                ImageWidth = width,
                ImageHeight = height,
                Sprites = new List<SpriteEntry>()
            };
            session.SelectedIndex = -1;

            // Если для этой картинки уже сохранялся .atlas.json — подгружаем его!
            string rawBase = Path.GetFileNameWithoutExtension(fileName);
            string existingJson = Path.Combine(outDir, $"{rawBase}.atlas.json");
            if (File.Exists(existingJson))
            {
                try
                {
                    var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var loaded = JsonSerializer.Deserialize<AtlasProjectData>(File.ReadAllText(existingJson), opts);
                    if (loaded != null && loaded.Sprites != null)
                    {
                        session.Project.Sprites = loaded.Sprites;
                        session.StatusMessage = $"📂 Загружен существующий атлас: {fileName} ({loaded.Sprites.Count} спрайтов)";
                        return;
                    }
                }
                catch { }
            }

            session.StatusMessage = $"🖼️ Изображение загружено: {fileName} ({width}×{height} px)";
        }

        // --- Синхронизация изменений, сделанных мышкой/рычагами на клиенте ---
        public void OnSyncSprites()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);
            int sel = GetPayloadInt("selectedIndex", session.SelectedIndex);
            session.SelectedIndex = sel;
        }

        // --- Нарезка по точному размеру ячейки (Cell Size) ---
        public void OnSliceByCellSize()
        {
            var session = GetSession();
            if (string.IsNullOrEmpty(session.Project.ImageUrl)) return;

            session.CellW = Math.Max(1, GetFieldInt("cellW", session.CellW));
            session.CellH = Math.Max(1, GetFieldInt("cellH", session.CellH));
            session.OffsetX = Math.Max(0, GetFieldInt("offsetX", session.OffsetX));
            session.OffsetY = Math.Max(0, GetFieldInt("offsetY", session.OffsetY));
            session.PadX = Math.Max(0, GetFieldInt("padX", session.PadX));
            session.PadY = Math.Max(0, GetFieldInt("padY", session.PadY));

            string prefix = Path.GetFileNameWithoutExtension(session.Project.ImageName);
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "sprite";

            session.Project.Sprites = AtlasSlicer.SliceByCellSize(
                prefix,
                session.Project.ImageWidth,
                session.Project.ImageHeight,
                session.CellW,
                session.CellH,
                session.OffsetX,
                session.OffsetY,
                session.PadX,
                session.PadY
            );
            session.SelectedIndex = session.Project.Sprites.Count > 0 ? 0 : -1;
            session.StatusMessage = $"✂️ Нарезано по размеру {session.CellW}×{session.CellH}: {session.Project.Sprites.Count} спрайтов.";
        }

        // --- Нарезка по сетке (Columns x Rows) ---
        public void OnSliceByGridCount()
        {
            var session = GetSession();
            if (string.IsNullOrEmpty(session.Project.ImageUrl)) return;

            session.GridCols = Math.Max(1, GetFieldInt("gridCols", session.GridCols));
            session.GridRows = Math.Max(1, GetFieldInt("gridRows", session.GridRows));

            string prefix = Path.GetFileNameWithoutExtension(session.Project.ImageName);
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "sprite";

            session.Project.Sprites = AtlasSlicer.SliceByGridCount(
                prefix,
                session.Project.ImageWidth,
                session.Project.ImageHeight,
                session.GridCols,
                session.GridRows
            );
            session.SelectedIndex = session.Project.Sprites.Count > 0 ? 0 : -1;
            session.StatusMessage = $"✂️ Нарезано по сетке {session.GridCols}×{session.GridRows}: {session.Project.Sprites.Count} спрайтов.";
        }

        // --- Управление списком спрайтов ---
        public void OnAddEmptySprite()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);

            string prefix = Path.GetFileNameWithoutExtension(session.Project.ImageName);
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "sprite";

            int idx = session.Project.Sprites.Count;
            session.Project.Sprites.Add(new SpriteEntry
            {
                Name = $"{prefix}_{idx}",
                X = 0,
                Y = 0,
                W = Math.Min(64, Math.Max(16, session.Project.ImageWidth)),
                H = Math.Min(64, Math.Max(16, session.Project.ImageHeight))
            });
            session.SelectedIndex = idx;
            session.StatusMessage = $"➕ Добавлен спрайт #{idx}.";
        }

        public void OnDeleteSprite()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);

            int idx = GetPayloadInt("index", -1);
            if (idx >= 0 && idx < session.Project.Sprites.Count)
            {
                session.Project.Sprites.RemoveAt(idx);
                if (session.SelectedIndex >= session.Project.Sprites.Count)
                    session.SelectedIndex = session.Project.Sprites.Count - 1;
                session.StatusMessage = $"🗑️ Спрайт #{idx} удалён.";
            }
        }

        public void OnMoveSpriteUp()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);

            int idx = GetPayloadInt("index", -1);
            if (idx > 0 && idx < session.Project.Sprites.Count)
            {
                var item = session.Project.Sprites[idx];
                session.Project.Sprites[idx] = session.Project.Sprites[idx - 1];
                session.Project.Sprites[idx - 1] = item;
                session.SelectedIndex = idx - 1;
            }
        }
        public void OnMoveSpriteDown()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);
            int idx = GetPayloadInt("index", -1);
            if (idx >= 0 && idx < session.Project.Sprites.Count - 1)
            {
                var item = session.Project.Sprites[idx];
                session.Project.Sprites[idx] = session.Project.Sprites[idx + 1];
                session.Project.Sprites[idx + 1] = item;
                session.SelectedIndex = idx + 1;
            }
        }
        public void OnClearAllSprites()
        {
            var session = GetSession();
            session.Project.Sprites.Clear();
            session.SelectedIndex = -1;
            session.StatusMessage = "🧹 Список спрайтов очищен.";
        }
        // --- Сохранение .atlas.json и генерация C# enum ---
        public void OnSaveAtlas()
        {
            var session = GetSession();
            SyncSpritesFromPayloadIfPresent(session);
            if (string.IsNullOrEmpty(session.Project.ImageUrl))
            {
                session.StatusMessage = "⚠️ Сначала выберите изображение!";
                return;
            }
            var (jsonPath, csPath) = AtlasCodeGen.SaveAtlasAndGenerateCs(session.Project);
            session.StatusMessage = $"✅ Сохранено: {jsonPath} и сгенерирован {csPath} ({session.Project.Sprites.Count} шт.)";
            EventBus.Publish(new AssistantNotifySignal
            {
                Title = "✂️ Атлас сохранён!",
                Text = $"Сгенерирован {Path.GetFileName(csPath)} ({session.Project.Sprites.Count} спрайтов). Нажмите 🔄 для компиляции нового enum.",
                Art = "happy",
                DurationMs = 7000
            });
        }
    }
}