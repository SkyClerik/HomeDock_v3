using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using HomeDockUi;

namespace HomeDockGlobal
{
    public struct AtlasSpriteRect
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    public class AtlasManifestData
    {
        public string ImageUrl { get; set; } = string.Empty;
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        public List<AtlasSpriteRect> Sprites { get; set; } = new();
    }

    /// <summary>
    /// Глобальный рендерер спрайтов из атласов для HomeDockUi.
    /// Позволяет отрисовать любой спрайт по индексу из сгенерированного enum.
    /// </summary>
    public static class SpriteAtlasRenderer
    {
        private static readonly Dictionary<string, AtlasManifestData> Cache = new();

        public static AtlasManifestData? LoadAtlas(string atlasJsonRelativePath)
        {
            if (Cache.TryGetValue(atlasJsonRelativePath, out var cached))
                return cached;

            try
            {
                string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, atlasJsonRelativePath);
                if (!File.Exists(fullPath))
                    fullPath = Path.GetFullPath(atlasJsonRelativePath);

                if (!File.Exists(fullPath)) return null;

                var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var data = JsonSerializer.Deserialize<AtlasManifestData>(File.ReadAllText(fullPath), opts);
                if (data != null)
                {
                    Cache[atlasJsonRelativePath] = data;
                    return data;
                }
            }
            catch { }

            return null;
        }

        public static void ClearCache(string? atlasJsonRelativePath = null)
        {
            if (string.IsNullOrEmpty(atlasJsonRelativePath)) Cache.Clear();
            else Cache.Remove(atlasJsonRelativePath);
        }

        /// <summary>
        /// Создаёт VisualElement с вырезанным спрайтом по его индексу (из enum) и масштабирует до sizePx.
        /// </summary>
        public static VisualElement Render(string atlasJsonRelativePath, int spriteIndex, int sizePx = 44)
        {
            var box = new VisualElement("div");
            var atlas = LoadAtlas(atlasJsonRelativePath);

            if (atlas == null || spriteIndex < 0 || spriteIndex >= atlas.Sprites.Count || atlas.ImageWidth <= 0 || atlas.ImageHeight <= 0)
            {
                box.style.customCss = $"display:inline-flex; align-items:center; justify-content:center; width:{sizePx}px; height:{sizePx}px; opacity:0.5;";
                box.text = "🖼️";
                return box;
            }

            var sp = atlas.Sprites[spriteIndex];
            int maxSide = Math.Max(1, Math.Max(sp.W, sp.H));
            double scale = (double)sizePx / maxSide;

            int renderW = Math.Max(1, (int)Math.Round(sp.W * scale));
            int renderH = Math.Max(1, (int)Math.Round(sp.H * scale));
            double bgW = atlas.ImageWidth * scale;
            double bgH = atlas.ImageHeight * scale;
            double posX = -sp.X * scale;
            double posY = -sp.Y * scale;

            string fBgW = bgW.ToString("0.##", CultureInfo.InvariantCulture);
            string fBgH = bgH.ToString("0.##", CultureInfo.InvariantCulture);
            string fPosX = posX.ToString("0.##", CultureInfo.InvariantCulture);
            string fPosY = posY.ToString("0.##", CultureInfo.InvariantCulture);

            box.style.customCss =
                $"display:inline-block; width:{renderW}px; height:{renderH}px; flex-shrink:0; pointer-events:none; " +
                $"background-image:url('{atlas.ImageUrl}'); background-repeat:no-repeat; " +
                $"background-size:{fBgW}px {fBgH}px; background-position:{fPosX}px {fPosY}px;";

            return box;
        }
    }
}
