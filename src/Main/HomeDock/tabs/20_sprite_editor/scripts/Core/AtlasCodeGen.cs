using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using HomeDockGlobal;
using Tab_20_sprite_editor.Models;

namespace Tab_20_sprite_editor.Core
{
    public static class AtlasCodeGen
    {
        public static (string jsonPath, string csPath) SaveAtlasAndGenerateCs(AtlasProjectData project)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string outDir = Path.Combine(baseDir, "assets", "atlases");
            if (!Directory.Exists(outDir))
                Directory.CreateDirectory(outDir);

            string rawName = Path.GetFileNameWithoutExtension(project.ImageName);
            if (string.IsNullOrWhiteSpace(rawName)) rawName = "CustomAtlas";

            string safeBaseName = SanitizeIdentifier(rawName);
            string pascalBaseName = ToPascalCase(safeBaseName);

            string jsonFileName = $"{safeBaseName}.atlas.json";
            string csFileName = $"{pascalBaseName}Atlas.cs";

            string jsonFullPath = Path.Combine(outDir, jsonFileName);
            string csFullPath = Path.Combine(outDir, csFileName);
            string relJsonUrl = $"assets/atlases/{jsonFileName}";

            // 1. Сохраняем .atlas.json
            var jsonOpts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(jsonFullPath, JsonSerializer.Serialize(project, jsonOpts), Encoding.UTF8);
            SpriteAtlasRenderer.ClearCache(relJsonUrl);

            // 2. Генерируем C# файл с enum и хелпером отрисовки
            string enumName = $"{pascalBaseName}Sprite";
            string className = $"{pascalBaseName}Atlas";

            var sb = new StringBuilder();
            sb.AppendLine("// Автоматически сгенерировано в Sprite Editor Home DOCK");
            sb.AppendLine("using HomeDockGlobal;");
            sb.AppendLine("using HomeDockUi;");
            sb.AppendLine();
            sb.AppendLine("namespace HomeDockGlobal.Atlases");
            sb.AppendLine("{");
            sb.AppendLine($"    public enum {enumName}");
            sb.AppendLine("    {");

            var usedNames = new HashSet<string>();
            for (int i = 0; i < project.Sprites.Count; i++)
            {
                string memberName = SanitizeIdentifier(project.Sprites[i].Name);
                if (usedNames.Contains(memberName))
                    memberName = $"{memberName}_{i}";
                usedNames.Add(memberName);

                string comma = (i < project.Sprites.Count - 1) ? "," : "";
                sb.AppendLine($"        {memberName} = {i}{comma}");
            }

            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    public static class {className}");
            sb.AppendLine("    {");
            sb.AppendLine($"        public const string AtlasJsonPath = \"{relJsonUrl}\";");
            sb.AppendLine();
            sb.AppendLine($"        public static VisualElement GetIcon({enumName} sprite, int sizePx = 44)");
            sb.AppendLine("        {");
            sb.AppendLine("            return SpriteAtlasRenderer.Render(AtlasJsonPath, (int)sprite, sizePx);");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            File.WriteAllText(csFullPath, sb.ToString(), Encoding.UTF8);
            return (relJsonUrl, $"assets/atlases/{csFileName}");
        }

        private static string SanitizeIdentifier(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Sprite_Item";
            var sb = new StringBuilder();
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (char.IsLetterOrDigit(c) || c == '_') sb.Append(c);
                else sb.Append('_');
            }
            string res = sb.ToString();
            if (res.Length > 0 && char.IsDigit(res[0]))
                res = "_" + res;
            return res;
        }

        private static string ToPascalCase(string input)
        {
            var parts = input.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            foreach (var p in parts)
            {
                sb.Append(char.ToUpperInvariant(p[0]));
                if (p.Length > 1) sb.Append(p.Substring(1));
            }
            return sb.Length > 0 ? sb.ToString() : "Custom";
        }
    }
}
