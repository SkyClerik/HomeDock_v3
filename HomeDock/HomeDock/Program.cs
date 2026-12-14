using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Photino.NET;

namespace HomeDockLauncher
{
    public class Program
    {
        private static readonly ReleaseManager _releaseMgr = new();
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };

        private static Process? _bridgeProcess;
        private static PhotinoWindow? _window;
        private static LauncherSettings _settings = new();
        private static VersionManifest _manifest = new();
        private static string _activeVersionDir = string.Empty;
        private static string _statusText = "Инициализация...";
        private static string _updateInfo = "Проверка не выполнялась";
        private static bool _hasUpdateAvailable = false;
        private static bool _isExiting = false;

#if WINDOWS
        private static System.Windows.Forms.NotifyIcon? _trayIcon;
        private static System.Windows.Forms.Control? _trayInvoker;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_APPWINDOW = 0x00040000L;
#endif

        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                _statusText = $"Критическая ошибка: {(e.ExceptionObject as Exception)?.Message}";
                PushStateToUi();
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                e.SetObserved();
                _statusText = $"Ошибка фоновой задачи: {e.Exception.InnerException?.Message ?? e.Exception.Message}";
                PushStateToUi();
            };

            _activeVersionDir = _releaseMgr.FindLatestVersionDir() ?? string.Empty;

            if (!string.IsNullOrEmpty(_activeVersionDir))
                _manifest = _releaseMgr.ReadManifest(_activeVersionDir);

            _settings = _releaseMgr.LoadUserSettings(_manifest);

            if (!string.IsNullOrEmpty(_activeVersionDir) &&
                !string.Equals(_manifest.RunStatus, "blocked", StringComparison.OrdinalIgnoreCase))
            {
                StartBridgeServer();
                OpenBrowserUrl();
            }
            else if (string.IsNullOrEmpty(_activeVersionDir))
            {
                _statusText = "Папка версии не найдена — нажмите «Проверить обновления»";
            }
            else
            {
                _statusText = "Версия заблокирована (blocked) — требуется обновление";
            }

            _ = RunHourlyUpdateLoopAsync();

#if WINDOWS
            StartTrayThread();
#endif

            _window = new PhotinoWindow()
                .SetTitle("Home DOCK — Лаунчер")
                .SetSize(480, 480)
                .SetResizable(false)
                .Center();

            _window.WebMessageReceived += OnWebMessageReceived;
            _window.WindowCreated += (_, _) => ApplyWindowStylesAndState();
            _window.WindowClosing += (sender, e) =>
            {
                if (_isExiting || _settings.WindowMode == WindowDisplayMode.TaskbarOnly)
                {
                    _ = ExitApplicationAsync();
                    return true;
                }

                // В режимах с треем отменяем закрытие и сворачиваем без значка на панели задач
                MinimizeToTray();
                return true;
            };

            _window.LoadRawString(BuildLauncherHtml());
            _window.WaitForClose();
        }

#if WINDOWS
        private static void StartTrayThread()
        {
            var trayThread = new Thread(() =>
            {
                System.Windows.Forms.Application.EnableVisualStyles();
                System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

                _trayInvoker = new System.Windows.Forms.Control();
                _trayInvoker.CreateControl();

                System.Drawing.Icon trayIconImage = System.Drawing.SystemIcons.Application;
                var asm = typeof(Program).Assembly;
                string? icoRes = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("home.ico", StringComparison.OrdinalIgnoreCase));

                if (icoRes != null)
                {
                    using var stream = asm.GetManifestResourceStream(icoRes);
                    if (stream != null) trayIconImage = new System.Drawing.Icon(stream);
                }

                var menu = new System.Windows.Forms.ContextMenuStrip();
                menu.Items.Add("Открыть лаунчер", null, (_, _) => RestoreFromTray());
                menu.Items.Add("Открыть в браузере", null, (_, _) => OpenBrowserUrl());
                menu.Items.Add("-");
                menu.Items.Add("Выход", null, (_, _) => _ = ExitApplicationAsync());

                _trayIcon = new System.Windows.Forms.NotifyIcon
                {
                    Text = "Home DOCK",
                    Icon = trayIconImage,
                    ContextMenuStrip = menu,
                    Visible = _settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar
                };

                _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
                System.Windows.Forms.Application.Run();
            });

            trayThread.SetApartmentState(ApartmentState.STA);
            trayThread.IsBackground = true;
            trayThread.Start();
        }
#endif

        private static void ApplyWindowStylesAndState()
        {
#if WINDOWS
            if (_trayInvoker != null && _trayIcon != null)
            {
                bool showTray = _settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar;
                try { _trayInvoker.Invoke(() => _trayIcon.Visible = showTray); } catch { }
            }

            if (_window != null && _window.WindowHandle != IntPtr.Zero)
            {
                long exStyle = GetWindowLongPtr(_window.WindowHandle, GWL_EXSTYLE).ToInt64();
                if (_settings.WindowMode == WindowDisplayMode.TrayOnly)
                {
                    // Прячем значок из панели задач (Alt+Tab и таскбар)
                    exStyle = (exStyle & ~WS_EX_APPWINDOW) | WS_EX_TOOLWINDOW;
                }
                else
                {
                    // Показываем обычный значок на панели задач
                    exStyle = (exStyle & ~WS_EX_TOOLWINDOW) | WS_EX_APPWINDOW;
                }
                SetWindowLongPtr(_window.WindowHandle, GWL_EXSTYLE, new IntPtr(exStyle));
            }
#endif
            if (_settings.WindowMode == WindowDisplayMode.TrayOnly)
                MinimizeToTray();
            else
                RestoreFromTray();
        }

        private static void MinimizeToTray()
        {
            try { _window?.SetMinimized(true); } catch { }
        }

        private static void RestoreFromTray()
        {
            try
            {
                _window?.SetMinimized(false);
#if WINDOWS
                if (_window != null && _window.WindowHandle != IntPtr.Zero)
                    SetForegroundWindow(_window.WindowHandle);
#endif
            }
            catch { }
        }

        private static void StartBridgeServer()
        {
            if (_bridgeProcess != null && !_bridgeProcess.HasExited)
                return;

            string bridgeExeName = OperatingSystem.IsWindows() ? "BrowserBridge.exe" : "BrowserBridge";
            string bridgePath = Path.Combine(_activeVersionDir, bridgeExeName);

            if (!File.Exists(bridgePath))
            {
                _statusText = $"Не найден {bridgeExeName} в {_activeVersionDir}";
                PushStateToUi();
                return;
            }

            string saveDir = _releaseMgr.ResolveActiveSaveDir();
            var psi = new ProcessStartInfo
            {
                FileName = bridgePath,
                Arguments = $"--app-dir \"{_activeVersionDir}\" --save-dir \"{saveDir}\"",
                WorkingDirectory = _activeVersionDir,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            _bridgeProcess = Process.Start(psi);
            _statusText = $"Сервер работает (http://{_settings.Host}:{_settings.Port})";
            PushStateToUi();
        }

        private static async Task StopBridgeServerGracefullyAsync()
        {
            if (_bridgeProcess == null || _bridgeProcess.HasExited)
            {
                _bridgeProcess = null;
                _statusText = "Сервер остановлен";
                PushStateToUi();
                return;
            }

            _statusText = "Ожидание сохранения вкладок и остановка сервера...";
            PushStateToUi();

            try
            {
                string shutdownUrl = $"http://{_settings.Host}:{_settings.Port}/api/shutdown";
                await _http.PostAsync(shutdownUrl, null);
            }
            catch { }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                await _bridgeProcess.WaitForExitAsync(cts.Token);
            }
            catch
            {
                try { _bridgeProcess.Kill(entireProcessTree: true); } catch { }
            }

            _bridgeProcess = null;
            _statusText = "Сервер остановлен";
            PushStateToUi();
        }

        private static async Task RunHourlyUpdateLoopAsync()
        {
            await CheckUpdatesNowAsync(silent: true);

            using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
            while (await timer.WaitForNextTickAsync())
            {
                await CheckUpdatesNowAsync(silent: true);
            }
        }

        private static async Task CheckUpdatesNowAsync(bool silent)
        {
            if (!silent)
            {
                _updateInfo = "Проверка GitHub...";
                PushStateToUi();
            }

            try
            {
                var (hasUpdate, remoteVer, local, rawJson) = await _releaseMgr.CheckUpdateAsync();
                _hasUpdateAvailable = hasUpdate;
                string preview = rawJson.Replace("\r", "").Replace("\n", " ").Trim();
                if (preview.Length > 140) preview = preview[..140] + "...";

                _updateInfo = hasUpdate ? $"Доступна v{remoteVer} (текущая v{local.Version})" : $"Актуальная v{local.Version}";
            }
            catch (Exception ex)
            {
                _updateInfo = $"Ошибка проверки: {ex.Message}";
            }

            PushStateToUi();
        }


        private static async Task InstallUpdateAsync()
        {
            try
            {
                string newDir = await _releaseMgr.DownloadAndBuildNewVersionAsync(_manifest, msg =>
                {
                    _statusText = msg;
                    PushStateToUi();
                });

                await StopBridgeServerGracefullyAsync();

                if (!string.IsNullOrEmpty(_activeVersionDir) &&
                    !string.Equals(_activeVersionDir, newDir, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(_activeVersionDir))
                {
                    MoveDirectoryToTrash(_activeVersionDir);
                }

                _activeVersionDir = newDir;
                _manifest = _releaseMgr.ReadManifest(_activeVersionDir);
                _hasUpdateAvailable = false;
                _updateInfo = $"Обновлено до v{_manifest.Version}";

                StartBridgeServer();
            }
            catch (Exception ex)
            {
                _statusText = $"Ошибка обновления: {ex.Message}";
                PushStateToUi();
            }
        }

        private static void MoveDirectoryToTrash(string dirPath)
        {
            try
            {
#if WINDOWS
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    dirPath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
#else
                var psi = new ProcessStartInfo
                {
                    FileName = "gio",
                    Arguments = $"trash \"{dirPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                proc?.WaitForExit();

                if (Directory.Exists(dirPath))
                {
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    string trashFiles = Path.Combine(home, ".local", "share", "Trash", "files");
                    Directory.CreateDirectory(trashFiles);
                    string dest = Path.Combine(trashFiles, $"{Path.GetFileName(dirPath)}_{DateTime.Now:yyyyMMdd_HHmmss}");
                    Directory.Move(dirPath, dest);
                }
#endif
            }
            catch { }
        }


        private static async Task ExitApplicationAsync()
        {
            _isExiting = true;
            await StopBridgeServerGracefullyAsync();
#if WINDOWS
            if (_trayInvoker != null && _trayIcon != null)
            {
                try
                {
                    _trayInvoker.Invoke(() =>
                    {
                        _trayIcon.Visible = false;
                        _trayIcon.Dispose();
                    });
                }
                catch { }
            }
#endif
            try { _window?.Close(); } catch { }
            Environment.Exit(0);
        }

        private static async void OnWebMessageReceived(object? sender, string message)
        {
            try
            {
                using var doc = JsonDocument.Parse(message);
                string cmd = doc.RootElement.GetProperty("cmd").GetString() ?? "";

                switch (cmd)
                {
                    case "init":
                        PushStateToUi();
                        break;

                    case "check_update":
                        await CheckUpdatesNowAsync(silent: false);
                        break;

                    case "install_update":
                        await InstallUpdateAsync();
                        break;

                    case "restart_server":
                        await StopBridgeServerGracefullyAsync();
                        StartBridgeServer();
                        break;

                    case "toggle_server":
                        if (_bridgeProcess != null && !_bridgeProcess.HasExited)
                            await StopBridgeServerGracefullyAsync();
                        else
                            StartBridgeServer();
                        break;

                    case "open_browser":
                        OpenBrowserUrl();
                        break;

                    case "save_settings":
                        if (doc.RootElement.TryGetProperty("windowMode", out var wm) &&
                            Enum.TryParse<WindowDisplayMode>(wm.GetString(), out var mode))
                        {
                            _settings.WindowMode = mode;
                        }
                        if (doc.RootElement.TryGetProperty("savePath", out var sp))
                        {
                            _settings.CustomSavePath = sp.GetString()?.Trim() ?? "";
                        }
                        _releaseMgr.SaveLauncherSettings(_settings);
                        ApplyWindowDisplayMode();
                        _statusText = "Настройки лаунчера сохранены";
                        PushStateToUi();
                        break;

                    case "exit":
                        await ExitApplicationAsync();
                        break;
                }
            }
            catch { }
        }

        private static void PushStateToUi()
        {
            var win = _window;
            if (win == null) return;

            string payload = JsonSerializer.Serialize(new
            {
                version = string.IsNullOrEmpty(_manifest.Version) ? "не установлена" : $"v{_manifest.Version}",
                status = _statusText,
                updateInfo = _updateInfo,
                hasUpdate = _hasUpdateAvailable,
                isRunning = _bridgeProcess != null && !_bridgeProcess.HasExited,
                windowMode = _settings.WindowMode.ToString(),
                savePath = _settings.CustomSavePath
            });

            try
            {
                win.Invoke(() =>
                {
                    try { win.SendWebMessage(payload); } catch { }
                });
            }
            catch { }
        }

        private static void OpenBrowserUrl()
        {
            try
            {
                Process.Start(new ProcessStartInfo($"http://{_settings.Host}:{_settings.Port}/index.html")
                {
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private static void ApplyWindowDisplayMode()
        {
#if WINDOWS
            if (_trayInvoker != null && _trayIcon != null)
            {
                bool showTray = _settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar;
                try { _trayInvoker.Invoke(() => _trayIcon.Visible = showTray); } catch { }
            }
#endif
            if (_settings.WindowMode == WindowDisplayMode.TrayOnly)
            {
                try { _window?.Close(); } catch { }
            }
            else
            {
                RestoreFromTray();
            }
        }

        private static string BuildLauncherHtml()
        {
            var asm = typeof(Program).Assembly;
            string? htmlRes = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("launcher.html", StringComparison.OrdinalIgnoreCase));

            if (htmlRes != null)
            {
                using var stream = asm.GetManifestResourceStream(htmlRes);
                if (stream != null)
                {
                    using var reader = new StreamReader(stream);
                    return reader.ReadToEnd();
                }
            }
            return "<html><body style='background:#14161b;color:#fff;font-family:sans-serif;padding:20px;'>Ресурс launcher.html не найден</body></html>";
        }
    }
}
