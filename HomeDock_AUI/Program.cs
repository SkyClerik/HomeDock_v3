using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace HomeDockLauncher
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .LogToTrace();
    }

    public sealed class App : Application
    {
        private readonly ReleaseManager _releaseMgr = new();
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };

        private Process? _bridgeProcess;
        private LauncherSettings _settings = new();
        private VersionManifest _manifest = new();
        private string _activeVersionDir = string.Empty;
        private bool _hasUpdateAvailable = false;
        private bool _isExiting = false;

        private Window? _mainWindow;
        private TrayIcon? _trayIcon;

        private TextBlock _lblServerStatus = null!;
        private TextBlock _lblVersionStatus = null!;
        private TextBox _txtRawResponse = null!;
        private Button _btnCheckUpdate = null!;
        private Button _btnInstallUpdate = null!;
        private Button _btnToggleServer = null!;
        private Button _btnOpenBrowser = null!;
        private Button _btnExit = null!;
        private ComboBox _cmbWindowMode = null!;
        private TextBox _txtSavePath = null!;
        private Button _btnSaveSettings = null!;
        private Button _btnAutostart = null!;

        private const string AutostartShortcutName = "HomeDock.lnk";
        private const string AutostartDesktopName = "HomeDock.desktop";

        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
            RequestedThemeVariant = ThemeVariant.Dark;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Не завершать приложение при закрытии/скрытии окна в трей
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                var appIcon = LoadWindowIcon();
                SetupTrayIcon(appIcon);
                _mainWindow = BuildMainWindow(appIcon);
                desktop.MainWindow = _mainWindow;

                _mainWindow.Opened += async (_, _) => await InitializeLauncherAsync();
                _mainWindow.Show();
            }

            base.OnFrameworkInitializationCompleted();
        }

        private void SetupTrayIcon(WindowIcon? appIcon)
        {
            var openLauncherItem = new NativeMenuItem("Открыть лаунчер");
            openLauncherItem.Click += (_, _) => ShowFromTray();

            var openBrowserItem = new NativeMenuItem("Открыть в браузере");
            openBrowserItem.Click += (_, _) => OpenBrowserUrl();

            var exitItem = new NativeMenuItem("Выход");
            exitItem.Click += async (_, _) => await ExitAppAsync();

            var menu = new NativeMenu();
            menu.Items.Add(openLauncherItem);
            menu.Items.Add(openBrowserItem);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                ToolTipText = "Home DOCK",
                Icon = appIcon,
                Menu = menu,
                IsVisible = true
            };
            _trayIcon.Clicked += (_, _) => ShowFromTray();

            TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });
        }

        private Window BuildMainWindow(WindowIcon? appIcon)
        {
            var win = new Window
            {
                Title = "Home DOCK — Лаунчер",
                Width = 520,
                Height = 560,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = Brush.Parse("#14161B"),
                Foreground = Brush.Parse("#E6E9F0"),
                Icon = appIcon
            };

            var root = new StackPanel
            {
                Margin = new Thickness(18, 14, 18, 16),
                Spacing = 8
            };

            var lblHeader = new TextBlock
            {
                Text = "🏠 Home DOCK",
                FontSize = 20,
                FontWeight = FontWeight.Bold,
                Foreground = Brush.Parse("#F8FAFC")
            };

            _lblServerStatus = new TextBlock
            {
                Text = "Инициализация...",
                FontSize = 13,
                Foreground = Brush.Parse("#94A3B8")
            };

            _lblVersionStatus = new TextBlock
            {
                Text = "Проверка версии...",
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                Foreground = Brush.Parse("#E2E8F0"),
                Margin = new Thickness(0, 4, 0, 0)
            };

            _txtRawResponse = new TextBox
            {
                Height = 115,
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Background = Brush.Parse("#0F1115"),
                Foreground = Brush.Parse("#86EFAC"),
                BorderBrush = Brush.Parse("#2A303C"),
                FontFamily = new FontFamily("Consolas, Monospace"),
                FontSize = 12,
                Text = "Ожидание ответа от GitHub..."
            };

            // Ряд 1: Обновления + автозагрузка
            var rowUpdates = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,10,*"),
                Margin = new Thickness(0, 4, 0, 0)
            };

            _btnCheckUpdate = CreateButton("🔄 Проверить обновления", "#2A303C");
            _btnCheckUpdate.Click += async (_, _) => await CheckUpdatesAsync(silent: false);
            Grid.SetColumn(_btnCheckUpdate, 0);

            _btnInstallUpdate = CreateButton("⬇️ Установить обновление", "#2563EB");
            _btnInstallUpdate.IsVisible = false;
            _btnInstallUpdate.Click += async (_, _) => await InstallUpdateAsync();
            Grid.SetColumn(_btnInstallUpdate, 2);

            _btnAutostart = CreateButton("🚀 Автозагрузка", "#2A303C");
            _btnAutostart.Click += (_, _) => ToggleAutostart();
            Grid.SetColumn(_btnAutostart, 2);

            rowUpdates.Children.Add(_btnCheckUpdate);
            rowUpdates.Children.Add(_btnInstallUpdate);
            rowUpdates.Children.Add(_btnAutostart);

            // Ряд 2: Сервер и браузер
            var rowServer = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,10,*")
            };

            _btnToggleServer = CreateButton("⏹ Остановить сервер", "#2A303C");
            _btnToggleServer.Click += async (_, _) =>
            {
                if (IsBridgeRunning())
                    await StopBridgeAsync();
                else
                    StartBridgeServer();
            };
            Grid.SetColumn(_btnToggleServer, 0);

            _btnOpenBrowser = CreateButton("🌐 Открыть в браузере", "#2A303C");
            _btnOpenBrowser.Click += (_, _) => OpenBrowserUrl();
            Grid.SetColumn(_btnOpenBrowser, 2);

            rowServer.Children.Add(_btnToggleServer);
            rowServer.Children.Add(_btnOpenBrowser);

            // Ряд 3: Выход
            _btnExit = CreateButton("🚪 Выход (остановить всё)", "#991B1B");
            _btnExit.Click += async (_, _) => await ExitAppAsync();

            // Настройки
            var lblMode = new TextBlock
            {
                Text = "Режим отображения лаунчера:",
                FontSize = 12.5,
                Foreground = Brush.Parse("#94A3B8"),
                Margin = new Thickness(0, 8, 0, 0)
            };

            _cmbWindowMode = new ComboBox
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = new[]
                {
            "Только трей (TrayOnly)",
            "Только панель задач (TaskbarOnly)",
            "И значок на панели, и трей (TrayAndTaskbar)"
                }
            };

            var lblSave = new TextBlock
            {
                Text = "Путь к папке Save (пусто = Main/Save):",
                FontSize = 12.5,
                Foreground = Brush.Parse("#94A3B8"),
                Margin = new Thickness(0, 4, 0, 0)
            };

            _txtSavePath = new TextBox
            {
                Background = Brush.Parse("#1E222B"),
                Foreground = Brushes.White,
                BorderBrush = Brush.Parse("#2A303C")
            };

            _btnSaveSettings = CreateButton("💾 Сохранить настройки", "#2A303C");
            _btnSaveSettings.Margin = new Thickness(0, 4, 0, 0);
            _btnSaveSettings.Click += (_, _) =>
            {
                _settings.WindowMode = _cmbWindowMode.SelectedIndex switch
                {
                    0 => WindowDisplayMode.TrayOnly,
                    1 => WindowDisplayMode.TaskbarOnly,
                    _ => WindowDisplayMode.TrayAndTaskbar
                };
                _settings.CustomSavePath = _txtSavePath.Text?.Trim() ?? string.Empty;
                _releaseMgr.SaveLauncherSettings(_settings);
                ApplyDisplayMode();
                _lblServerStatus.Text = "Настройки сохранены";
            };

            root.Children.Add(lblHeader);
            root.Children.Add(_lblServerStatus);
            root.Children.Add(_lblVersionStatus);
            root.Children.Add(_txtRawResponse);
            root.Children.Add(rowUpdates);
            root.Children.Add(rowServer);
            root.Children.Add(_btnExit);
            root.Children.Add(lblMode);
            root.Children.Add(_cmbWindowMode);
            root.Children.Add(lblSave);
            root.Children.Add(_txtSavePath);
            root.Children.Add(_btnSaveSettings);

            win.Content = root;
            win.Closing += async (_, e) =>
            {
                if (_isExiting) return;
                if (_settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar)
                {
                    e.Cancel = true;
                    HideToTray();
                    return;
                }
                e.Cancel = true;
                await ExitAppAsync();
            };
            return win;
        }
        private async Task InitializeLauncherAsync()
        {
            _releaseMgr.CleanupOldVersion();
            _activeVersionDir = _releaseMgr.FindActiveAppDir() ?? string.Empty;
            if (!string.IsNullOrEmpty(_activeVersionDir))
                _manifest = _releaseMgr.ReadManifest(_activeVersionDir);
            _settings = _releaseMgr.LoadUserSettings(_manifest);

            _cmbWindowMode.SelectedIndex = _settings.WindowMode switch
            {
                WindowDisplayMode.TrayOnly => 0,
                WindowDisplayMode.TaskbarOnly => 1,
                _ => 2
            };
            _txtSavePath.Text = _settings.CustomSavePath;

            ApplyDisplayMode();

            _btnAutostart.Content = IsAutostartEnabled()
                ? "🚀 Убрать автозагрузку"
                : "🚀 Автозагрузка";

            if (!string.IsNullOrEmpty(_activeVersionDir) &&
                !string.Equals(_manifest.RunStatus, "blocked", StringComparison.OrdinalIgnoreCase))
            {
                StartBridgeServer();
                _ = Task.Run(async () =>
                {
                    if (await WaitForServerAsync(10000))
                        Dispatcher.UIThread.Post(() => OpenBrowserUrl());
                    else
                        Dispatcher.UIThread.Post(() => _lblServerStatus.Text = "Сервер не ответил за 10 сек");
                });
            }
            else if (string.IsNullOrEmpty(_activeVersionDir))
            {
                _lblServerStatus.Text = "Папка Main/HomeDock не найдена";
            }
            else
            {
                _lblServerStatus.Text = "Версия заблокирована (blocked)";
            }

            UpdateUiState();
            await CheckUpdatesAsync(silent: true);
        }
        private bool IsBridgeRunning()
        {
            if (_bridgeProcess != null && !_bridgeProcess.HasExited)
                return true;
            var existing = Process.GetProcessesByName("BrowserBridge").FirstOrDefault();
            if (existing != null && !existing.HasExited)
            {
                _bridgeProcess = existing;
                return true;
            }
            return false;
        }
        private void StartBridgeServer()
        {
            if (IsBridgeRunning())
            {
                UpdateUiState();
                return;
            }
            string bridgeExe = OperatingSystem.IsWindows() ? "BrowserBridge.exe" : "BrowserBridge";
            string bridgePath = Path.Combine(_activeVersionDir, bridgeExe);
            if (!File.Exists(bridgePath))
            {
                _lblServerStatus.Text = $"Не найден {bridgeExe} в {_activeVersionDir}";
                UpdateUiState();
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
            UpdateUiState();
        }
        private async Task StopBridgeAsync()
        {
            _lblServerStatus.Text = "Остановка сервера и сохранение вкладок...";
            try
            {
                await _http.PostAsync($"http://{_settings.Host}:{_settings.Port}/api/shutdown", null);
            }
            catch { }
            if (_bridgeProcess != null && !_bridgeProcess.HasExited)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                try { await _bridgeProcess.WaitForExitAsync(cts.Token); }
                catch { try { _bridgeProcess.Kill(true); } catch { } }
            }
            foreach (var p in Process.GetProcessesByName("BrowserBridge"))
            {
                try { p.Kill(true); } catch { }
            }
            _bridgeProcess = null;
            UpdateUiState();
        }
        private async Task CheckUpdatesAsync(bool silent)
        {
            _btnCheckUpdate.IsEnabled = false;
            if (!silent)
                _txtRawResponse.Text = "Запрос к GitHub...";
            try
            {
                // Локальный манифест — показываем его в поле
                string localManifestPath = Path.Combine(_activeVersionDir, "manifest.json");
                string localJson = File.Exists(localManifestPath)
                    ? File.ReadAllText(localManifestPath)
                    : "(локальный manifest.json не найден)";

                var (hasUpdate, remoteVer, local, rawJson) = await _releaseMgr.CheckUpdateAsync();
                _hasUpdateAvailable = hasUpdate;
                _txtRawResponse.Text = localJson;
                _lblVersionStatus.Text = hasUpdate
                ? $"Доступна новая версия v{remoteVer} (локальная v{local.Version})"
                : $"Установлена актуальная версия v{local.Version}";
            }
            catch (Exception ex)
            {
                _hasUpdateAvailable = false;
                _lblVersionStatus.Text = "Ошибка проверки обновлений";
                _txtRawResponse.Text = ex.ToString();
            }
            finally
            {
                _btnCheckUpdate.IsEnabled = true;
                UpdateUiState();
            }
        }
        private async Task InstallUpdateAsync()
        {
            _btnInstallUpdate.IsEnabled = false;
            _btnCheckUpdate.IsEnabled = false;
            try
            {
                // 1. Останавливаем текущий сервер, чтобы освободить файлы перед переименованием/очисткой
                await StopBridgeAsync();
                // 2. Переименовываем старую папку в HomeDock_old и разворачиваем чистую Main/HomeDock
                string newDir = await _releaseMgr.DownloadAndStageUpdateAsync(_manifest, _activeVersionDir, msg =>
                {
                    Dispatcher.UIThread.Post(() => _lblServerStatus.Text = msg);
                });
                _activeVersionDir = newDir;
                _manifest = _releaseMgr.ReadManifest(_activeVersionDir);
                // 3. Запускаем обновленный сервер и проверяем, что он успешно стартовал
                _lblServerStatus.Text = "Проверка запуска новой версии...";
                StartBridgeServer();
                await Task.Delay(1500);
                if (IsBridgeRunning())
                {
                    // Запуск подтвержден — удаляем HomeDock_old
                    _releaseMgr.CleanupOldVersion();
                    _hasUpdateAvailable = false;
                    _lblVersionStatus.Text = $"Обновлено до v{_manifest.Version} (старая версия удалена)";
                }
                else
                {
                    // Новый билд не стартовал — откатываемся на HomeDock_old
                    _lblServerStatus.Text = "Сбой запуска новой версии, откат на предыдущую...";
                    _releaseMgr.RollbackOldVersion();
                    _activeVersionDir = _releaseMgr.AppDir;
                    _manifest = _releaseMgr.ReadManifest(_activeVersionDir);
                    StartBridgeServer();
                    _lblVersionStatus.Text = "Откат выполнен: восстановлена предыдущая версия";
                }
            }
            catch (Exception ex)
            {
                _txtRawResponse.Text = $"Ошибка установки:\n{ex}";
                if (!IsBridgeRunning() && Directory.Exists(_activeVersionDir))
                    StartBridgeServer();
            }
            finally
            {
                _btnInstallUpdate.IsEnabled = true;
                _btnCheckUpdate.IsEnabled = true;
                UpdateUiState();
            }
        }
        private async Task ExitAppAsync()
        {
            _isExiting = true;
            await StopBridgeAsync();
            if (_trayIcon != null)
            {
                _trayIcon.IsVisible = false;
                _trayIcon.Dispose();
            }
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown();
        }
        private void UpdateUiState()
        {
            bool running = IsBridgeRunning();
            _lblServerStatus.Text = running
                ? $"Сервер работает (http://{_settings.Host}:{_settings.Port}) | Версия: v{_manifest.Version}"
                : $"Сервер остановлен | Версия: v{_manifest.Version}";
            _btnToggleServer.Content = running ? "⏹ Остановить сервер" : "▶️ Запустить сервер";
            _btnInstallUpdate.IsVisible = _hasUpdateAvailable;
            _btnAutostart.IsVisible = !_hasUpdateAvailable;
        }
        private void ApplyDisplayMode()
        {
            if (_trayIcon != null)
                _trayIcon.IsVisible = _settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar;

            if (_settings.WindowMode == WindowDisplayMode.TrayOnly)
                HideToTray();
            else
                ShowFromTray();
        }
        private void HideToTray()
        {
            if (_mainWindow == null) return;
            _mainWindow.ShowInTaskbar = false;
            _mainWindow.Hide();
        }
        private void ShowFromTray()
        {
            if (_mainWindow == null) return;
            _mainWindow.ShowInTaskbar = _settings.WindowMode != WindowDisplayMode.TrayOnly;
            _mainWindow.Show();
            _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        }
        private void OpenBrowserUrl()
        {
            string url = $"http://{_settings.Host}:{_settings.Port}/index.html";
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                else if (OperatingSystem.IsLinux())
                {
                    Process.Start("xdg-open", url);
                }
                else if (OperatingSystem.IsMacOS())
                {
                    Process.Start("open", url);
                }
            }
            catch { }
        }

        private static string GetAutostartShortcutPath()
        {
            if (OperatingSystem.IsWindows())
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                return Path.Combine(startup, AutostartShortcutName);
            }
            // Linux: ~/.config/autostart/HomeDock.desktop
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, ".config", "autostart", AutostartDesktopName);
        }

        private bool IsAutostartEnabled()
        {
            string path = GetAutostartShortcutPath();
            if (!File.Exists(path)) return false;

            string exePath = Environment.ProcessPath
                ?? Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "HomeDock.exe" : "HomeDock");

            if (OperatingSystem.IsWindows())
                return ShortcutTargetsCurrentExe(path, exePath);

            // Linux: проверяем, что .desktop содержит актуальный Exec=
            try
            {
                foreach (var line in File.ReadLines(path))
                {
                    if (line.StartsWith("Exec=", StringComparison.Ordinal))
                    {
                        string exec = line["Exec=".Length..].Trim().Trim('"');
                        return string.Equals(Path.GetFullPath(exec), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            return false;
        }

        private void ToggleAutostart()
        {
            try
            {
                string path = GetAutostartShortcutPath();
                string exePath = Environment.ProcessPath
                    ?? Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "HomeDock.exe" : "HomeDock");

                bool exists = File.Exists(path);
                bool current = exists && IsAutostartEnabled();

                if (exists && current)
                {
                    File.Delete(path);
                    _btnAutostart.Content = "🚀 Автозагрузка";
                    _lblServerStatus.Text = "Удалено из автозагрузки";
                    return;
                }

                if (exists)
                    File.Delete(path);

                if (OperatingSystem.IsWindows())
                {
                    string ps = $@"
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut('{path.Replace("'", "''")}')
$sc.TargetPath = '{exePath.Replace("'", "''")}'
$sc.WorkingDirectory = '{Path.GetDirectoryName(exePath)!.Replace("'", "''")}'
$sc.IconLocation = '{exePath.Replace("'", "''")},0'
$sc.Description = 'Home DOCK'
$sc.Save()
";
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{ps.Replace("\"", "\\\"")}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    proc?.WaitForExit(5000);
                }
                else
                {
                    // Linux: .desktop в ~/.config/autostart
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    string desktop = $@"[Desktop Entry]
Type=Application
Name=Home DOCK
Comment=Home DOCK Launcher
Exec=""{exePath}""
Path={Path.GetDirectoryName(exePath)}
Terminal=false
X-GNOME-Autostart-enabled=true
";
                    File.WriteAllText(path, desktop);
                }

                if (File.Exists(path))
                {
                    _btnAutostart.Content = "🚀 Убрать автозагрузку";
                    _lblServerStatus.Text = "Добавлено в автозагрузку";
                }
                else
                {
                    _lblServerStatus.Text = "Не удалось создать ярлык автозагрузки";
                }
            }
            catch (Exception ex)
            {
                _lblServerStatus.Text = $"Ошибка автозагрузки: {ex.Message}";
            }
        }

        private static bool ShortcutTargetsCurrentExe(string shortcutPath, string exePath)
        {
            try
            {
                string ps = $@"
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut('{shortcutPath.Replace("'", "''")}')
Write-Output $sc.TargetPath
";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{ps.Replace("\"", "\\\"")}\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) return false;
                string target = proc.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit(3000);
                return string.Equals(Path.GetFullPath(target), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
        private async Task<bool> WaitForServerAsync(int timeoutMs = 10000)
        {
            string url = $"http://{_settings.Host}:{_settings.Port}/index.html";
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using var resp = await _http.GetAsync(url);
                    if (resp.IsSuccessStatusCode)
                        return true;
                }
                catch { }
                await Task.Delay(200);
            }
            return false;
        }
        private static Button CreateButton(string text, string hexBg)
        {
            return new Button
            {
                Content = text,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Height = 36,
                Background = Brush.Parse(hexBg),
                Foreground = Brushes.White,
                CornerRadius = new CornerRadius(6)
            };
        }
        private static WindowIcon? LoadWindowIcon()
        {
            try
            {
                var asm = typeof(Program).Assembly;
                string? icoRes = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("home.ico", StringComparison.OrdinalIgnoreCase));
                if (icoRes != null)
                {
                    using var stream = asm.GetManifestResourceStream(icoRes);
                    if (stream != null)
                        return new WindowIcon(stream);
                }
            }
            catch { }
            return null;
        }
    }
}