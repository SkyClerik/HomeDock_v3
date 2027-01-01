using System.Diagnostics;

namespace HomeDockLauncher
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new LauncherForm());
        }
    }

    public sealed class LauncherForm : Form
    {
        private readonly ReleaseManager _releaseMgr = new();
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };

        private Process? _bridgeProcess;
        private LauncherSettings _settings = new();
        private VersionManifest _manifest = new();
        private string _activeVersionDir = string.Empty;
        private bool _hasUpdateAvailable = false;
        private bool _isExiting = false;

        private readonly NotifyIcon _trayIcon;
        private readonly Label _lblHeader;
        private readonly Label _lblServerStatus;
        private readonly Label _lblVersionStatus;
        private readonly TextBox _txtRawResponse;
        private readonly Button _btnCheckUpdate;
        private readonly Button _btnInstallUpdate;
        private readonly Button _btnToggleServer;
        private readonly Button _btnOpenBrowser;
        private readonly Button _btnExit;
        private readonly ComboBox _cmbWindowMode;
        private readonly TextBox _txtSavePath;
        private readonly Button _btnSaveSettings;

        public LauncherForm()
        {
            Text = "Home DOCK — Лаунчер";
            Size = new Size(520, 560);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(20, 22, 27);
            ForeColor = Color.FromArgb(230, 233, 240);
            Font = new Font("Segoe UI", 9.5f);

            Icon appIcon = LoadEmbeddedIcon();
            Icon = appIcon;

            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Открыть лаунчер", null, (_, _) => ShowFromTray());
            trayMenu.Items.Add("Открыть в браузере", null, (_, _) => OpenBrowserUrl());
            trayMenu.Items.Add("-");
            trayMenu.Items.Add("Выход", null, async (_, _) => await ExitAppAsync());

            _trayIcon = new NotifyIcon
            {
                Text = "Home DOCK",
                Icon = appIcon,
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (_, _) => ShowFromTray();

            _lblHeader = new Label
            {
                Text = "🏠 Home DOCK",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                Location = new Point(16, 12),
                AutoSize = true
            };

            _lblServerStatus = new Label
            {
                Text = "Инициализация...",
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 42),
                Size = new Size(465, 20)
            };

            _lblVersionStatus = new Label
            {
                Text = "Проверка версии...",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Location = new Point(18, 72),
                Size = new Size(465, 22)
            };

            _txtRawResponse = new TextBox
            {
                Location = new Point(18, 98),
                Size = new Size(468, 110),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(15, 17, 21),
                ForeColor = Color.FromArgb(134, 239, 172),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
                Text = "Ожидание ответа от GitHub..."
            };

            _btnCheckUpdate = CreateButton("🔄 Проверить обновления", 18, 218, 228, Color.FromArgb(42, 48, 60));
            _btnCheckUpdate.Click += async (_, _) => await CheckUpdatesAsync(silent: false);

            _btnInstallUpdate = CreateButton("⬇️ Установить обновление", 258, 218, 228, Color.FromArgb(37, 99, 235));
            _btnInstallUpdate.Visible = false;
            _btnInstallUpdate.Click += async (_, _) => await InstallUpdateAsync();

            _btnToggleServer = CreateButton("⏹ Остановить сервер", 18, 260, 228, Color.FromArgb(42, 48, 60));
            _btnToggleServer.Click += async (_, _) =>
            {
                if (IsBridgeRunning())
                    await StopBridgeAsync();
                else
                    StartBridgeServer();
            };

            _btnOpenBrowser = CreateButton("🌐 Открыть в браузере", 258, 260, 228, Color.FromArgb(42, 48, 60));
            _btnOpenBrowser.Click += (_, _) => OpenBrowserUrl();

            _btnExit = CreateButton("🚪 Выход (остановить всё)", 18, 302, 468, Color.FromArgb(153, 27, 27));
            _btnExit.Click += async (_, _) => await ExitAppAsync();

            var lblMode = new Label
            {
                Text = "Режим отображения лаунчера:",
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 352),
                AutoSize = true
            };

            _cmbWindowMode = new ComboBox
            {
                Location = new Point(18, 374),
                Size = new Size(468, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(30, 34, 43),
                ForeColor = Color.White
            };
            _cmbWindowMode.Items.AddRange(new object[]
            {
                "Только трей (TrayOnly)",
                "Только панель задач (TaskbarOnly)",
                "И значок на панели, и трей (TrayAndTaskbar)"
            });

            var lblSave = new Label
            {
                Text = "Путь к папке Save (пусто = Main/Save):",
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(18, 412),
                AutoSize = true
            };

            _txtSavePath = new TextBox
            {
                Location = new Point(18, 434),
                Size = new Size(468, 25),
                BackColor = Color.FromArgb(30, 34, 43),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            _btnSaveSettings = CreateButton("💾 Сохранить настройки", 18, 470, 468, Color.FromArgb(42, 48, 60));
            _btnSaveSettings.Click += (_, _) =>
            {
                _settings.WindowMode = _cmbWindowMode.SelectedIndex switch
                {
                    0 => WindowDisplayMode.TrayOnly,
                    1 => WindowDisplayMode.TaskbarOnly,
                    _ => WindowDisplayMode.TrayAndTaskbar
                };
                _settings.CustomSavePath = _txtSavePath.Text.Trim();
                _releaseMgr.SaveLauncherSettings(_settings);
                ApplyDisplayMode();
                _lblServerStatus.Text = "Настройки сохранены";
            };

            Controls.AddRange(new Control[]
            {
                _lblHeader, _lblServerStatus, _lblVersionStatus, _txtRawResponse,
                _btnCheckUpdate, _btnInstallUpdate, _btnToggleServer, _btnOpenBrowser, _btnExit,
                lblMode, _cmbWindowMode, lblSave, _txtSavePath, _btnSaveSettings
            });

            FormClosing += async (_, e) =>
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

            Load += async (_, _) => await InitializeLauncherAsync();
        }

        private async Task InitializeLauncherAsync()
        {
            _activeVersionDir = _releaseMgr.FindLatestVersionDir() ?? string.Empty;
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

            if (!string.IsNullOrEmpty(_activeVersionDir) &&
                !string.Equals(_manifest.RunStatus, "blocked", StringComparison.OrdinalIgnoreCase))
            {
                StartBridgeServer();
                OpenBrowserUrl();
            }
            else if (string.IsNullOrEmpty(_activeVersionDir))
            {
                _lblServerStatus.Text = "Папка версии в Main/ не найдена";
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
            _btnCheckUpdate.Enabled = false;
            if (!silent)
                _txtRawResponse.Text = "Запрос к GitHub...";

            try
            {
                var (hasUpdate, remoteVer, local, rawJson) = await _releaseMgr.CheckUpdateAsync();
                _hasUpdateAvailable = hasUpdate;
                _txtRawResponse.Text = rawJson;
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
                _btnCheckUpdate.Enabled = true;
                UpdateUiState();
            }
        }

        private async Task InstallUpdateAsync()
        {
            _btnInstallUpdate.Enabled = false;
            _btnCheckUpdate.Enabled = false;
            try
            {
                string newDir = await _releaseMgr.DownloadAndBuildNewVersionAsync(_manifest, msg =>
                {
                    if (InvokeRequired) Invoke(() => _lblServerStatus.Text = msg);
                    else _lblServerStatus.Text = msg;
                });

                await StopBridgeAsync();

                if (!string.IsNullOrEmpty(_activeVersionDir) &&
                    !string.Equals(_activeVersionDir, newDir, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(_activeVersionDir))
                {
                    try
                    {
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                            _activeVersionDir,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    }
                    catch { }
                }

                _activeVersionDir = newDir;
                _manifest = _releaseMgr.ReadManifest(_activeVersionDir);
                _hasUpdateAvailable = false;
                _lblVersionStatus.Text = $"Обновлено до v{_manifest.Version}";

                StartBridgeServer();
            }
            catch (Exception ex)
            {
                _txtRawResponse.Text = $"Ошибка установки:\r\n{ex}";
            }
            finally
            {
                _btnInstallUpdate.Enabled = true;
                _btnCheckUpdate.Enabled = true;
                UpdateUiState();
            }
        }

        private async Task ExitAppAsync()
        {
            _isExiting = true;
            await StopBridgeAsync();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            Application.Exit();
        }

        private void UpdateUiState()
        {
            bool running = IsBridgeRunning();
            _lblServerStatus.Text = running
                ? $"Сервер работает (http://{_settings.Host}:{_settings.Port}) | Версия: v{_manifest.Version}"
                : $"Сервер остановлен | Версия: v{_manifest.Version}";

            _btnToggleServer.Text = running ? "⏹ Остановить сервер" : "▶️ Запустить сервер";
            _btnInstallUpdate.Visible = _hasUpdateAvailable;
        }

        private void ApplyDisplayMode()
        {
            _trayIcon.Visible = _settings.WindowMode is WindowDisplayMode.TrayOnly or WindowDisplayMode.TrayAndTaskbar;
            if (_settings.WindowMode == WindowDisplayMode.TrayOnly)
                HideToTray();
            else
                ShowFromTray();
        }

        private void HideToTray()
        {
            ShowInTaskbar = false;
            Hide();
        }

        private void ShowFromTray()
        {
            ShowInTaskbar = _settings.WindowMode != WindowDisplayMode.TrayOnly;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void OpenBrowserUrl()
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

        private static Button CreateButton(string text, int x, int y, int width, Color bg)
        {
            return new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
        }

        private static Icon LoadEmbeddedIcon()
        {
            var asm = typeof(Program).Assembly;
            string? icoRes = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("home.ico", StringComparison.OrdinalIgnoreCase));
            if (icoRes != null)
            {
                using var stream = asm.GetManifestResourceStream(icoRes);
                if (stream != null) return new Icon(stream);
            }
            return SystemIcons.Application;
        }
    }
}
