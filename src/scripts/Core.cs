using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HomeDockServer;

#if !SERVER_RUNTIME
namespace HomeDockServer
{
    public interface ITabModule
    {
        string ModuleKey { get; }
        string Execute(TabScriptContext ctx);
    }

    public class TabScriptContext
    {
        public string TabDirectory { get; }
        public string Action { get; }
        public string PayloadJson { get; }
        public Dictionary<string, object> TabState { get; }

        public TabScriptContext(string tabDirectory, string action, string payloadJson, Dictionary<string, object> tabState)
        {
            TabDirectory = tabDirectory;
            Action = action;
            PayloadJson = payloadJson;
            TabState = tabState;
        }

        public T GetOrCreateState<T>(string key) where T : new() { return default!; }
        public string ReadTabFile(string relativePath) { return string.Empty; }
        public void WriteTabFile(string relativePath, string content) { }
        public List<string[]> ReadCsv(string relativePath) { return new List<string[]>(); }
    }
}
#endif

namespace HomeDockGlobal
{
    public abstract class TabModuleBase : ITabModule
    {
        private string _autoKey = string.Empty;

        public virtual string ModuleKey
        {
            get { return _autoKey; }
        }

        internal void SetAutoKey(string key)
        {
            _autoKey = key;
        }

        protected TabScriptContext Context { get; private set; } = null!;

        public virtual string Execute(TabScriptContext ctx)
        {
            Context = ctx;

            if (!string.IsNullOrEmpty(ctx.Action) && ctx.Action != "init")
            {
                MethodInfo? handler = GetType().GetMethod(
                    ctx.Action,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                );

                if (handler != null)
                {
                    ParameterInfo[] parameters = handler.GetParameters();
                    if (parameters.Length == 0)
                    {
                        handler.Invoke(this, null);
                    }
                    else if (parameters.Length == 1)
                    {
                        string rawVal = GetFieldValue("__value");
                        Type paramType = parameters[0].ParameterType;
                        object? converted = ConvertValue(rawVal, paramType);
                        handler.Invoke(this, new object?[] { converted });
                    }
                }
            }

            return Render(ctx);
        }

        protected string GetFieldValue(string fieldName, string defaultValue = "")
        {
            if (Context == null || string.IsNullOrWhiteSpace(Context.PayloadJson)) return defaultValue;
            string pattern = "\"" + fieldName + "\":\"";
            int idx = Context.PayloadJson.IndexOf(pattern, StringComparison.Ordinal);
            if (idx < 0) return defaultValue;

            int start = idx + pattern.Length;
            int end = start;
            while (end < Context.PayloadJson.Length)
            {
                if (Context.PayloadJson[end] == '"' && Context.PayloadJson[end - 1] != '\\') break;
                end++;
            }
            if (end <= start) return defaultValue;
            return Context.PayloadJson.Substring(start, end - start).Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        protected int GetFieldInt(string fieldName, int defaultValue = 0)
        {
            string raw = GetFieldValue(fieldName, "");
            if (int.TryParse(raw, out int res)) return res;
            return defaultValue;
        }

        private static object? ConvertValue(string raw, Type targetType)
        {
            if (targetType == typeof(string)) return raw;
            if (targetType == typeof(int))
            {
                int.TryParse(raw, out int i);
                return i;
            }
            if (targetType == typeof(float))
            {
                float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f);
                return f;
            }
            if (targetType == typeof(bool))
            {
                return raw.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            return raw;
        }

        protected virtual string Render(TabScriptContext ctx)
        {
            return "{}";
        }
    }

    public static class Main
    {
        public static Dictionary<string, ITabModule> RegisterModules()
        {
            Dictionary<string, ITabModule> modules = new Dictionary<string, ITabModule>(StringComparer.OrdinalIgnoreCase);

            List<string> scriptFiles = new List<string>();
            CollectScriptFiles(AppContext.BaseDirectory, scriptFiles);

            Assembly currentAssembly = Assembly.GetExecutingAssembly();
            Type[] allTypes = currentAssembly.GetTypes();
            Type baseType = typeof(TabModuleBase);

            for (int i = 0; i < allTypes.Length; i++)
            {
                Type t = allTypes[i];
                if (!t.IsAbstract && baseType.IsAssignableFrom(t))
                {
                    object? instance = Activator.CreateInstance(t);
                    TabModuleBase? module = instance as TabModuleBase;
                    if (module != null)
                    {
                        string folderKey = FindFolderKeyForClass(t.Name, scriptFiles);
                        module.SetAutoKey(folderKey);
                        modules[module.ModuleKey] = module;
                    }
                }
            }

            return modules;
        }

        private static string FindFolderKeyForClass(string className, List<string> scriptFiles)
        {
            for (int i = 0; i < scriptFiles.Count; i++)
            {
                string content = File.ReadAllText(scriptFiles[i]);
                if (content.Contains("class " + className))
                {
                    string[] parts = scriptFiles[i].Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int j = parts.Length - 1; j >= 1; j--)
                    {
                        if (parts[j].Equals("scripts", StringComparison.OrdinalIgnoreCase))
                        {
                            return parts[j - 1];
                        }
                    }
                }
            }
            return "module_" + className;
        }

        private static void CollectScriptFiles(string currentDir, List<string> resultFiles)
        {
            string dirName = Path.GetFileName(currentDir);
            if (dirName.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                dirName.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                dirName.Equals("backups", StringComparison.OrdinalIgnoreCase) ||
                dirName.StartsWith("."))
            {
                return;
            }

            if (dirName.Equals("scripts", StringComparison.OrdinalIgnoreCase))
            {
                resultFiles.AddRange(Directory.GetFiles(currentDir, "*.cs", SearchOption.AllDirectories));
                return;
            }

            string[] subDirs = Directory.GetDirectories(currentDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                CollectScriptFiles(subDirs[i], resultFiles);
            }
        }
    }
}
