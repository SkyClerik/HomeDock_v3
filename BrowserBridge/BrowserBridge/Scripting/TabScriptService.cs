using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace HomeDockServer
{
    public class TabScriptResult
    {
        public bool Success { get; set; }
        public string? Data { get; set; }
        public string? Error { get; set; }
    }

    public class TabScriptService
    {
        private readonly ConcurrentDictionary<string, Dictionary<string, object>> _persistentStates = new ConcurrentDictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
        private readonly object _buildLock = new object();
        private DateTime _lastMaxWriteUtc = DateTime.MinValue;
        private Dictionary<string, ITabModule> _modules = new Dictionary<string, ITabModule>(StringComparer.OrdinalIgnoreCase);

        public Task<TabScriptResult> ExecuteTabScriptAsync(string moduleKey, string action, string payloadJson)
        {
            try
            {
                if (!EnsureModulesBuilt(out string buildError))
                {
                    return Task.FromResult(new TabScriptResult { Success = false, Error = buildError });
                }

                string safeKey = moduleKey.Trim();
                if (!_modules.TryGetValue(safeKey, out ITabModule? module))
                {
                    return Task.FromResult(new TabScriptResult { Success = false, Error = "Модуль '" + safeKey + "' не зарегистрирован в Main.cs" });
                }

                // Находим реальную директорию модуля (если она есть в tabs/ или в корне) для работы с локальными файлами
                string moduleDir = ResolveModuleDirectory(safeKey);
                Dictionary<string, object> stateDict = _persistentStates.GetOrAdd(safeKey, CreateStateDictionary);
                TabScriptContext context = new TabScriptContext(moduleDir, action, payloadJson, stateDict);

                string resultData = module.Execute(context);
                return Task.FromResult(new TabScriptResult { Success = true, Data = resultData });
            }
            catch (Exception ex)
            {
                return Task.FromResult(new TabScriptResult { Success = false, Error = "Ошибка выполнения модуля: " + ex.Message });
            }
        }

        private static string ResolveModuleDirectory(string moduleKey)
        {
            string baseDir = AppContext.BaseDirectory;
            string tabCandidate = Path.Combine(baseDir, ServerConfig.TabsDir, moduleKey);
            if (Directory.Exists(tabCandidate)) return tabCandidate;

            string rootCandidate = Path.Combine(baseDir, moduleKey);
            if (Directory.Exists(rootCandidate)) return rootCandidate;

            return baseDir;
        }

        private static Dictionary<string, object> CreateStateDictionary(string key)
        {
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        private bool EnsureModulesBuilt(out string error)
        {
            error = string.Empty;
            List<string> allCsFiles = new List<string>();
            CollectAllScriptFiles(AppContext.BaseDirectory, allCsFiles);

            if (allCsFiles.Count == 0)
            {
                error = "Не найдено ни одного .cs файла в папках scripts";
                return false;
            }

            DateTime maxWrite = DateTime.MinValue;
            for (int i = 0; i < allCsFiles.Count; i++)
            {
                DateTime dt = File.GetLastWriteTimeUtc(allCsFiles[i]);
                if (dt > maxWrite) maxWrite = dt;
            }

            lock (_buildLock)
            {
                if (_modules.Count > 0 && _lastMaxWriteUtc == maxWrite)
                {
                    return true;
                }

                CSharpParseOptions parseOptions = new CSharpParseOptions(preprocessorSymbols: new[] { "SERVER_RUNTIME" });

                List<SyntaxTree> trees = new List<SyntaxTree>();
                for (int i = 0; i < allCsFiles.Count; i++)
                {
                    string source = File.ReadAllText(allCsFiles[i]);
                    trees.Add(CSharpSyntaxTree.ParseText(source, parseOptions, path: allCsFiles[i]));
                }

                CSharpCompilation compilation = CSharpCompilation.Create(
                    "HomeDockModules_" + Guid.NewGuid().ToString("N"),
                    trees,
                    GetDefaultMetadataReferences(),
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                );

                using (MemoryStream ms = new MemoryStream())
                {
                    EmitResult emitResult = compilation.Emit(ms);
                    if (!emitResult.Success)
                    {
                        List<string> errors = new List<string>();
                        for (int i = 0; i < emitResult.Diagnostics.Length; i++)
                        {
                            if (emitResult.Diagnostics[i].Severity == DiagnosticSeverity.Error)
                            {
                                errors.Add(emitResult.Diagnostics[i].GetMessage());
                            }
                        }
                        error = "Ошибка компиляции: " + string.Join("; ", errors);
                        return false;
                    }

                    ms.Seek(0, SeekOrigin.Begin);
                    Assembly compiledAssembly = Assembly.Load(ms.ToArray());

                    Type? mainType = compiledAssembly.GetType("HomeDockGlobal.Main");
                    MethodInfo? registerMethod = mainType?.GetMethod("RegisterModules", BindingFlags.Public | BindingFlags.Static);
                    if (registerMethod == null)
                    {
                        error = "В scripts/Main.cs не найден статический метод HomeDockGlobal.Main.RegisterModules()";
                        return false;
                    }

                    object? resultObj = registerMethod.Invoke(null, null);
                    if (resultObj is Dictionary<string, ITabModule> registered)
                    {
                        _modules = new Dictionary<string, ITabModule>(registered, StringComparer.OrdinalIgnoreCase);
                        _lastMaxWriteUtc = maxWrite;
                        return true;
                    }

                    error = "Метод RegisterModules() вернул неверный тип";
                    return false;
                }
            }
        }

        // Рекурсивный обход всех папок проекта: собирает .cs из любой директории с именем "scripts"
        private static void CollectAllScriptFiles(string currentDir, List<string> resultFiles)
        {
            string dirName = Path.GetFileName(currentDir);

            // Игнорируем служебные папки компилятора и бэкапов
            if (dirName.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                dirName.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                dirName.Equals("backups", StringComparison.OrdinalIgnoreCase) ||
                dirName.StartsWith("."))
            {
                return;
            }

            if (dirName.Equals("scripts", StringComparison.OrdinalIgnoreCase))
            {
                string[] csFiles = Directory.GetFiles(currentDir, "*.cs", SearchOption.AllDirectories);
                resultFiles.AddRange(csFiles);
                return;
            }

            string[] subDirs = Directory.GetDirectories(currentDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                CollectAllScriptFiles(subDirs[i], resultFiles);
            }
        }

        private static unsafe List<MetadataReference> GetDefaultMetadataReferences()
        {
            Assembly[] assemblies = new Assembly[]
            {
                typeof(object).Assembly,
                typeof(Console).Assembly,
                typeof(List<>).Assembly,
                typeof(TabScriptContext).Assembly,
                typeof(System.Text.Json.JsonSerializer).Assembly,
                Assembly.Load("System.Runtime"),
                Assembly.Load("System.Collections"),
                Assembly.Load("netstandard")
            };

            List<MetadataReference> references = new List<MetadataReference>();
            for (int i = 0; i < assemblies.Length; i++)
            {
                if (assemblies[i].TryGetRawMetadata(out byte* blob, out int length))
                {
                    ModuleMetadata moduleMetadata = ModuleMetadata.CreateFromMetadata((IntPtr)blob, length);
                    AssemblyMetadata assemblyMetadata = AssemblyMetadata.Create(moduleMetadata);
                    references.Add(assemblyMetadata.GetReference());
                }
            }
            return references;
        }
    }
}
