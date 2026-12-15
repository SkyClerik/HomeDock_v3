using System;
using System.Collections.Generic;
using Tab_20_sprite_editor.Models;

namespace Tab_20_sprite_editor.Core
{
    public static class AtlasSlicer
    {
        /// <summary>
        /// Нарезка атласа по точному размеру ячейки в пикселях (Cell Size X / Y).
        /// </summary>
        public static List<SpriteEntry> SliceByCellSize(string basePrefix, int imgW, int imgH, int cellW, int cellH, int offsetX = 0, int offsetY = 0, int padX = 0, int padY = 0)
        {
            var result = new List<SpriteEntry>();
            if (cellW <= 0 || cellH <= 0 || imgW <= 0 || imgH <= 0) return result;

            int index = 0;
            for (int y = offsetY; y + cellH <= imgH; y += cellH + padY)
            {
                for (int x = offsetX; x + cellW <= imgW; x += cellW + padX)
                {
                    result.Add(new SpriteEntry
                    {
                        Name = $"{basePrefix}_{index}",
                        X = x,
                        Y = y,
                        W = cellW,
                        H = cellH
                    });
                    index++;
                }
            }
            return result;
        }

        /// <summary>
        /// Нарезка атласа по количеству столбцов и строк (Grid By Cell Count).
        /// </summary>
        public static List<SpriteEntry> SliceByGridCount(string basePrefix, int imgW, int imgH, int cols, int rows)
        {
            var result = new List<SpriteEntry>();
            if (cols <= 0 || rows <= 0 || imgW <= 0 || imgH <= 0) return result;

            int cellW = imgW / cols;
            int cellH = imgH / rows;
            if (cellW <= 0 || cellH <= 0) return result;

            int index = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    result.Add(new SpriteEntry
                    {
                        Name = $"{basePrefix}_{index}",
                        X = c * cellW,
                        Y = r * cellH,
                        W = cellW,
                        H = cellH
                    });
                    index++;
                }
            }
            return result;
        }
    }
}
