using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace HomeDockServer
{
    /// <summary>
    /// Сервис системных вызовов ОС: диалоги выбора файлов, запуск приложений, прокси-запросы.
    /// </summary>
    public class SystemInteractionService
    {
#if WINDOWS
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
#endif

        private readonly HttpClient _httpClient = new(new HttpClientHandler { UseProxy = false })
        {
            Timeout = TimeSpan.FromSeconds(8)
        };

        public SystemInteractionService()
        {
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
        }

        /// <summary>
        /// Открывает системный диалог выбора файла или папки.
        /// На Windows — WinForms-диалог, на Linux — zenity / kdialog (если установлены).
        /// </summary>
        public string ShowPickDialog(string mode)
        {
#if WINDOWS
            if (OperatingSystem.IsWindows())
                return ShowPickDialogWindows(mode);
#endif
            return ShowPickDialogLinux(mode);
        }

#if WINDOWS
        private string ShowPickDialogWindows(string mode)
        {
            string result = string.Empty;

            Action showDialogAction = () =>
            {
                using var ownerForm = new Form
                {
                    TopMost = true,
                    StartPosition = FormStartPosition.CenterScreen,
                    Width = 1,
                    Height = 1,
                    Opacity = 0,
                    FormBorderStyle = FormBorderStyle.None,
                    ShowInTaskbar = false
                };

                IntPtr fgHwnd = GetForegroundWindow();
                uint fgThread = fgHwnd != IntPtr.Zero ? GetWindowThreadProcessId(fgHwnd, out _) : 0;
                uint curThread = GetCurrentThreadId();
                bool attached = false;

                if (fgThread != 0 && fgThread != curThread)
                    attached = AttachThreadInput(curThread, fgThread, true);

                try
                {
                    ownerForm.Show();
                    SetForegroundWindow(ownerForm.Handle);
                    ownerForm.Activate();
                }
                finally
                {
                    if (attached)
                        AttachThreadInput(curThread, fgThread, false);
                }

                if (mode == "dir")
                {
                    using var fbd = new FolderBrowserDialog
                    {
                        Description = "Выберите директорию",
                        UseDescriptionForTitle = true
                    };
                    if (fbd.ShowDialog(ownerForm) == DialogResult.OK)
                        result = fbd.SelectedPath;
                }
                else
                {
                    bool isMultiImg = mode == "imgs";
                    using var ofd = new OpenFileDialog
                    {
                        Title = isMultiImg ? "Выберите изображения для обоев" : "Выберите файл",
                        CheckFileExists = true,
                        DereferenceLinks = false,
                        Multiselect = isMultiImg,
                        Filter = mode switch
                        {
                            "img" or "imgs" => "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.ico;*.svg|Все файлы|*.*",
                            "server" => "Скрипты запуска сервера (*.bat, *.cmd, *.py)|*.bat;*.cmd;*.py|Все файлы|*.*",
                            _ => "Все файлы|*.*"
                        }
                    };
                    if (ofd.ShowDialog(ownerForm) == DialogResult.OK)
                    {
                        result = isMultiImg
                            ? string.Join("|", ofd.FileNames.Select(Path.GetFullPath))
                            : Path.GetFullPath(ofd.FileName);
                    }
                }
            };

            var staThread = new Thread(() => showDialogAction());
            staThread.SetApartmentState(ApartmentState.STA);
            staThread.Start();
            staThread.Join();

            return result;
        }
#endif

        private string ShowPickDialogLinux(string mode)
        {
            // На Linux используем zenity (GNOME) или kdialog (KDE).
            // Если ни одного нет — возвращаем пустую строку.
            string? tool = FindLinuxDialogTool();
            if (tool == null) return string.Empty;

            try
            {
                bool isDir = mode == "dir";
                bool isMultiImg = mode == "imgs";

                var psi = new ProcessStartInfo
                {
                    FileName = tool,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                if (Path.GetFileName(tool) == "zenity")
                {
                    psi.ArgumentList.Add("--file-selection");
                    if (isDir) psi.ArgumentList.Add("--directory");
                    if (isMultiImg) psi.ArgumentList.Add("--multiple");
                    if (isMultiImg) psi.ArgumentList.Add("--separator=|");
                }
                else // kdialog
                {
                    if (isDir)
                    {
                        psi.ArgumentList.Add("--getexistingdirectory");
                    }
                    else
                    {
                        psi.ArgumentList.Add("--getopenfilename");
                        if (isMultiImg) psi.ArgumentList.Add("--multiple");
                        if (isMultiImg) psi.ArgumentList.Add("--separate-output");
                    }
                }

                using var proc = Process.Start(psi);
                if (proc == null) return string.Empty;
                string stdout = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(60_000);
                if (proc.ExitCode != 0) return string.Empty;

                var lines = stdout.Split(new[] { '\n', '\r', '|' }, StringSplitOptions.RemoveEmptyEntries);
                return isMultiImg || isDir
                    ? string.Join("|", lines.Select(l => l.Trim()).Where(l => l.Length > 0))
                    : (lines.FirstOrDefault()?.Trim() ?? string.Empty);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string? FindLinuxDialogTool()
        {
            foreach (string name in new[] { "zenity", "kdialog" })
            {
                string? path = FindExecutableInPath(name);
                if (path != null) return path;
            }
            return null;
        }

        private static string? FindExecutableInPath(string name)
        {
            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrEmpty(pathEnv)) return null;
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrEmpty(dir)) continue;
                string candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        /// <summary>
        /// Открывает указанную папку в файловом менеджере.
        /// </summary>
        public (bool Success, string Message) OpenDirectory(string? dirPath)
        {
            if (string.IsNullOrWhiteSpace(dirPath))
                return (false, "Путь к директории не указан в карточке.");

            if (!Directory.Exists(dirPath))
                return (false, $"Указанная директория не найдена на диске:\n{dirPath}");

            try
            {
                string full = Path.GetFullPath(dirPath);
                if (OperatingSystem.IsWindows())
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = full,
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                }
                else
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "xdg-open",
                        ArgumentList = { full },
                        UseShellExecute = false
                    };
                    Process.Start(psi);
                }
                return (true, "Папка открыта");
            }
            catch (Exception ex)
            {
                return (false, $"Не удалось открыть папку: {ex.Message}");
            }
        }

        /// <summary>
        /// Запускает исполняемый файл или скрипт с поддержкой флага --hidden.
        /// </summary>
        // public (bool Success, string Message) RunApplication(RunAppRequest req)
        // {
        //     string appPath = req.Path?.Trim() ?? string.Empty;
        //     string dirPath = req.Dir?.Trim() ?? string.Empty;
        //     string appArgs = req.Args?.Trim() ?? string.Empty;

        //     if (string.IsNullOrEmpty(appPath))
        //         return (false, "Путь до файла запуска не указан в карточке.");

        //     if (!Path.IsPathRooted(appPath))
        //     {
        //         string batsDir = Path.Combine(AppContext.BaseDirectory, "bats");
        //         if (Directory.Exists(batsDir))
        //         {
        //             string fileName = Path.GetFileName(appPath);
        //             string? foundFile = Directory.EnumerateFiles(batsDir, fileName, SearchOption.AllDirectories)
        //                                          .FirstOrDefault();
        //             if (!string.IsNullOrEmpty(foundFile))
        //                 appPath = foundFile;
        //         }
        //     }

        //     if (!File.Exists(appPath))
        //         return (false, $"Файл запуска не найден на диске:\n{appPath}");
        //     if (!string.IsNullOrEmpty(dirPath) && !Directory.Exists(dirPath))
        //         return (false, $"Указанная рабочая директория не найдена:\n{dirPath}");

        //     try
        //     {
        //         string workDir = !string.IsNullOrEmpty(dirPath) ? dirPath : Path.GetDirectoryName(appPath)!;
        //         string ext = Path.GetExtension(appPath).ToLowerInvariant();
        //         bool isHidden = appArgs.Contains("--hidden", StringComparison.OrdinalIgnoreCase);
        //         string cleanArgs = appArgs.Replace("--hidden", "", StringComparison.OrdinalIgnoreCase).Trim();

        //         if (OperatingSystem.IsWindows() && ext is ".bat" or ".cmd")
        //         {
        //             var psi = new ProcessStartInfo
        //             {
        //                 FileName = "cmd.exe",
        //                 WorkingDirectory = workDir,
        //                 Arguments = isHidden
        //                     ? $"/c \"\"{appPath}\" {cleanArgs}\""
        //                     : $"/c start \"\" cmd /c \"\"{appPath}\" {cleanArgs}\"",
        //                 CreateNoWindow = isHidden,
        //                 UseShellExecute = !isHidden
        //             };
        //             Process.Start(psi);
        //             return (true, "Запущено");
        //         }

        //         // Обычный запуск (и на Windows, и на Linux)
        //         var direct = new ProcessStartInfo
        //         {
        //             FileName = appPath,
        //             WorkingDirectory = workDir,
        //             Arguments = cleanArgs,
        //             CreateNoWindow = isHidden,
        //             UseShellExecute = !isHidden
        //         };
        //         Process.Start(direct);
        //         return (true, "Запущено");
        //     }
        //     catch (Exception ex)
        //     {
        //         return (false, $"Ошибка запуска: {ex.Message}");
        //     }
        // }
        public (bool Success, string Message) RunApplication(RunAppRequest req)
        {
            string appPath = req.Path?.Trim() ?? string.Empty;
            string dirPath = req.Dir?.Trim() ?? string.Empty;
            string appArgs = req.Args?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(appPath))
                return (false, "Путь до файла запуска не указан в карточке.");

            // Относительный путь: сначала ищем в bats рядом с бинарником, потом относительно dirPath
            if (!Path.IsPathRooted(appPath))
            {
                string batsDir = Path.Combine(AppContext.BaseDirectory, "bats");
                if (Directory.Exists(batsDir))
                {
                    string fileName = Path.GetFileName(appPath);
                    string? found = Directory.EnumerateFiles(batsDir, fileName, SearchOption.AllDirectories).FirstOrDefault();
                    if (!string.IsNullOrEmpty(found))
                        appPath = found;
                }
            }

            if (!File.Exists(appPath) && !string.IsNullOrEmpty(dirPath))
            {
                string candidate = Path.Combine(dirPath, appPath);
                if (File.Exists(candidate))
                    appPath = candidate;
            }

            if (!File.Exists(appPath))
                return (false, $"Файл запуска не найден на диске:\n{appPath}");
            if (!string.IsNullOrEmpty(dirPath) && !Directory.Exists(dirPath))
                return (false, $"Указанная рабочая директория не найдена:\n{dirPath}");

            try
            {
                string workDir = !string.IsNullOrEmpty(dirPath) ? dirPath : Path.GetDirectoryName(appPath)!;
                string ext = Path.GetExtension(appPath).ToLowerInvariant();
                bool isHidden = appArgs.Contains("--hidden", StringComparison.OrdinalIgnoreCase);
                string cleanArgs = appArgs.Replace("--hidden", "", StringComparison.OrdinalIgnoreCase).Trim();

                // Windows: .bat / .cmd
                if (OperatingSystem.IsWindows() && ext is ".bat" or ".cmd")
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        WorkingDirectory = workDir,
                        Arguments = isHidden
                            ? $"/c \"\"{appPath}\" {cleanArgs}\""
                            : $"/c start \"\" cmd /c \"\"{appPath}\" {cleanArgs}\"",
                        CreateNoWindow = isHidden,
                        UseShellExecute = !isHidden
                    };
                    Process.Start(psi);
                    return (true, "Запущено");
                }

                // Linux / macOS: .sh — запускаем через /bin/sh
                if (!OperatingSystem.IsWindows() && (ext == ".sh" || ext == ".bash"))
                {
                    // Гарантируем +x (иначе /bin/sh всё равно выполнит, но для прямого запуска нужно)
                    try
                    {
                        var mode = File.GetUnixFileMode(appPath);
                        File.SetUnixFileMode(appPath, mode | UnixFileMode.UserExecute);
                    }
                    catch { }

                    var psi = new ProcessStartInfo
                    {
                        FileName = "/bin/sh",
                        WorkingDirectory = workDir,
                        CreateNoWindow = isHidden,
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add(appPath);
                    if (!string.IsNullOrEmpty(cleanArgs))
                    {
                        foreach (var a in SplitArgs(cleanArgs))
                            psi.ArgumentList.Add(a);
                    }
                    Process.Start(psi);
                    return (true, "Запущено");
                }

                // Обычный запуск (бинарь / .exe)
                var direct = new ProcessStartInfo
                {
                    FileName = appPath,
                    WorkingDirectory = workDir,
                    CreateNoWindow = isHidden,
                    UseShellExecute = !isHidden
                };
                if (!string.IsNullOrEmpty(cleanArgs))
                {
                    // На Linux аргументы через ArgumentList (корректно с пробелами и кавычками)
                    if (OperatingSystem.IsWindows())
                    {
                        direct.Arguments = cleanArgs;
                    }
                    else
                    {
                        foreach (var a in SplitArgs(cleanArgs))
                            direct.ArgumentList.Add(a);
                    }
                }
                Process.Start(direct);
                return (true, "Запущено");
            }
            catch (Exception ex)
            {
                return (false, $"Ошибка запуска: {ex.Message}");
            }
        }
        private static IEnumerable<string> SplitArgs(string args)
        {
            // Простой разбор строки аргументов с учётом кавычек
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool inQuotes = false;
            foreach (char c in args)
            {
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (sb.Length > 0) { list.Add(sb.ToString()); sb.Clear(); }
                }
                else sb.Append(c);
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }

        /// <summary>
        /// Проксирует запрос к YouTube oEmbed для обхода CORS в браузере.
        /// </summary>
        public async Task<(bool Success, object? Data, string? Error)> GetYoutubeOembedAsync(string watchUrl)
        {
            string apiUrl = $"https://youtube.com/oembed?url={Uri.EscapeDataString(watchUrl)}&format=json";

            try
            {
                string rawJson = await _httpClient.GetStringAsync(apiUrl);
                var parsed = JsonSerializer.Deserialize<JsonElement>(rawJson);
                return (true, parsed, null);
            }
            catch (Exception ex)
            {
                return (false, null, $"{ex.Message} [URL: {apiUrl}]");
            }
        }

        // Получение информации о системе
        public object GetDetailedSystemInfo()
        {
#if WINDOWS
            if (OperatingSystem.IsWindows())
                return GetDetailedSystemInfoWindows();
#endif
            return GetDetailedSystemInfoLinux();
        }

#if WINDOWS
        private object GetDetailedSystemInfoWindows()
        {
            var info = new Dictionary<string, object>();

            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT Caption, Version, OSArchitecture, LastBootUpTime, TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    var bootTime = System.Management.ManagementDateTimeConverter.ToDateTime(obj["LastBootUpTime"].ToString()!);
                    var uptime = DateTime.Now - bootTime;
                    double totalRamGb = Math.Round(Convert.ToDouble(obj["TotalVisibleMemorySize"]) / (1024 * 1024), 2);
                    double freeRamGb = Math.Round(Convert.ToDouble(obj["FreePhysicalMemory"]) / (1024 * 1024), 2);

                    info["os"] = new
                    {
                        name = obj["Caption"]?.ToString()?.Trim(),
                        version = obj["Version"]?.ToString(),
                        arch = obj["OSArchitecture"]?.ToString(),
                        uptime = $"{uptime.Days}д {uptime.Hours}ч {uptime.Minutes}м",
                        totalRamGb,
                        usedRamGb = Math.Round(totalRamGb - freeRamGb, 2),
                        ramLoadPercent = Math.Round(((totalRamGb - freeRamGb) / totalRamGb) * 100, 1)
                    };
                }
            }

            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, LoadPercentage FROM Win32_Processor"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    info["cpu"] = new
                    {
                        name = obj["Name"]?.ToString()?.Trim(),
                        cores = obj["NumberOfCores"],
                        threads = obj["NumberOfLogicalProcessors"],
                        maxClockMhz = obj["MaxClockSpeed"],
                        loadPercent = obj["LoadPercentage"] ?? 0
                    };
                }
            }

            var gpus = new List<object>();
            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT Name, DriverVersion, DriverDate, AdapterRAM, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    double vramGb = obj["AdapterRAM"] != null ? Math.Round(Convert.ToDouble(obj["AdapterRAM"]) / (1024 * 1024 * 1024), 2) : 0;
                    string rawDate = obj["DriverDate"]?.ToString() ?? "";
                    string driverDate = rawDate.Length >= 8 ? $"{rawDate[6..8]}.{rawDate[4..6]}.{rawDate[0..4]}" : "Н/Д";

                    gpus.Add(new
                    {
                        name = obj["Name"]?.ToString(),
                        driverVersion = obj["DriverVersion"]?.ToString(),
                        driverDate,
                        vramGb,
                        resolution = $"{obj["CurrentHorizontalResolution"]}x{obj["CurrentVerticalResolution"]} @ {obj["CurrentRefreshRate"]}Hz"
                    });
                }
            }
            info["gpus"] = gpus;

            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT Manufacturer, Product FROM Win32_BaseBoard"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                    info["motherboard"] = $"{obj["Manufacturer"]} {obj["Product"]}";
            }

            var drives = new List<object>();
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                double totalGb = Math.Round(d.TotalSize / (1024.0 * 1024 * 1024), 1);
                double freeGb = Math.Round(d.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1);
                drives.Add(new
                {
                    name = d.Name,
                    label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Локальный диск" : d.VolumeLabel,
                    format = d.DriveFormat,
                    type = d.DriveType.ToString(),
                    totalGb,
                    freeGb,
                    usedPercent = Math.Round(((totalGb - freeGb) / totalGb) * 100, 1)
                });
            }
            info["drives"] = drives;

            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT CPUScore, MemoryScore, GraphicsScore, D3DScore, DiskScore, WinSPRLevel FROM Win32_WinSAT"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    info["winsat"] = new
                    {
                        baseScore = obj["WinSPRLevel"],
                        cpu = obj["CPUScore"],
                        memory = obj["MemoryScore"],
                        graphics = obj["GraphicsScore"],
                        gamingGraphics = obj["D3DScore"],
                        disk = obj["DiskScore"]
                    };
                }
            }

            var problemDevices = new List<object>();
            using (var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
            {
                foreach (System.Management.ManagementObject obj in searcher.Get())
                {
                    problemDevices.Add(new
                    {
                        name = obj["Name"]?.ToString(),
                        errorCode = obj["ConfigManagerErrorCode"]
                    });
                }
            }
            info["problemDevices"] = problemDevices;

            return info;
        }
#endif

        private object GetDetailedSystemInfoLinux()
        {
            var info = new Dictionary<string, object>();

            // OS + RAM
            string osName = ReadOsPrettyName();
            var (totalRamKb, freeRamKb) = ReadMemInfo();
            double totalRamGb = Math.Round(totalRamKb / (1024.0 * 1024.0), 2);
            double freeRamGb = Math.Round(freeRamKb / (1024.0 * 1024.0), 2);
            var uptime = ReadUptime();

            info["os"] = new
            {
                name = osName,
                version = Environment.OSVersion.VersionString,
                arch = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(),
                uptime = $"{uptime.Days}д {uptime.Hours}ч {uptime.Minutes}м",
                totalRamGb,
                usedRamGb = Math.Round(totalRamGb - freeRamGb, 2),
                ramLoadPercent = totalRamGb > 0
                    ? Math.Round(((totalRamGb - freeRamGb) / totalRamGb) * 100, 1)
                    : 0
            };

            // CPU
            string cpuName = "Unknown CPU";
            try
            {
                if (File.Exists("/proc/cpuinfo"))
                {
                    var line = File.ReadLines("/proc/cpuinfo")
                        .FirstOrDefault(l => l.StartsWith("model name", StringComparison.OrdinalIgnoreCase));
                    if (line != null)
                    {
                        int idx = line.IndexOf(':');
                        if (idx >= 0) cpuName = line[(idx + 1)..].Trim();
                    }
                }
            }
            catch { }

            info["cpu"] = new
            {
                name = cpuName,
                cores = Environment.ProcessorCount,
                threads = Environment.ProcessorCount,
                maxClockMhz = 0,
                loadPercent = 0
            };

            // GPU — из /sys/class/drm или lspci
            var gpus = new List<object>();
            try
            {
                string? lspci = FindExecutableInPath("lspci");
                if (lspci != null)
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = lspci,
                        Arguments = "-mm",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    if (proc != null)
                    {
                        string output = proc.StandardOutput.ReadToEnd();
                        proc.WaitForExit(3000);
                        foreach (var line in output.Split('\n'))
                        {
                            if (line.Contains("VGA", StringComparison.OrdinalIgnoreCase) ||
                                line.Contains("3D", StringComparison.OrdinalIgnoreCase) ||
                                line.Contains("Display", StringComparison.OrdinalIgnoreCase))
                            {
                                gpus.Add(new
                                {
                                    name = line.Trim(),
                                    driverVersion = "N/A",
                                    driverDate = "N/A",
                                    vramGb = 0.0,
                                    resolution = "N/A"
                                });
                            }
                        }
                    }
                }
            }
            catch { }
            info["gpus"] = gpus;

            // Motherboard — из DMI
            string mb = "N/A";
            try
            {
                string vendor = ReadTextFileOrEmpty("/sys/class/dmi/id/board_vendor");
                string product = ReadTextFileOrEmpty("/sys/class/dmi/id/board_name");
                if (!string.IsNullOrEmpty(vendor) || !string.IsNullOrEmpty(product))
                    mb = $"{vendor} {product}".Trim();
            }
            catch { }
            info["motherboard"] = mb;

            // Drives
            var drives = new List<object>();
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                double totalGb = Math.Round(d.TotalSize / (1024.0 * 1024 * 1024), 1);
                double freeGb = Math.Round(d.AvailableFreeSpace / (1024.0 * 1024 * 1024), 1);
                drives.Add(new
                {
                    name = d.Name,
                    label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Раздел" : d.VolumeLabel,
                    format = d.DriveFormat,
                    type = d.DriveType.ToString(),
                    totalGb,
                    freeGb,
                    usedPercent = totalGb > 0 ? Math.Round(((totalGb - freeGb) / totalGb) * 100, 1) : 0
                });
            }
            info["drives"] = drives;

            // WinSAT и PnP-ошибки на Linux не применимы — отдаём пустые
            info["winsat"] = null;
            info["problemDevices"] = new List<object>();

            return info;
        }

        private static string ReadOsPrettyName()
        {
            try
            {
                if (File.Exists("/etc/os-release"))
                {
                    foreach (var line in File.ReadLines("/etc/os-release"))
                    {
                        if (line.StartsWith("PRETTY_NAME=", StringComparison.Ordinal))
                            return line["PRETTY_NAME=".Length..].Trim().Trim('"');
                    }
                }
            }
            catch { }
            return "Linux";
        }

        private static (long totalKb, long freeKb) ReadMemInfo()
        {
            long total = 0, free = 0;
            try
            {
                if (File.Exists("/proc/meminfo"))
                {
                    foreach (var line in File.ReadLines("/proc/meminfo"))
                    {
                        if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                            total = ParseKb(line);
                        else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                            free = ParseKb(line);
                    }
                }
            }
            catch { }
            return (total, free);
        }

        private static long ParseKb(string line)
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && long.TryParse(parts[1], out long val))
                return val;
            return 0;
        }

        private static TimeSpan ReadUptime()
        {
            try
            {
                if (File.Exists("/proc/uptime"))
                {
                    string text = File.ReadAllText("/proc/uptime").Trim();
                    string first = text.Split(' ')[0];
                    if (double.TryParse(first, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out double secs))
                        return TimeSpan.FromSeconds(secs);
                }
            }
            catch { }
            return TimeSpan.Zero;
        }

        private static string ReadTextFileOrEmpty(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path).Trim() : ""; }
            catch { return ""; }
        }
    }
}