namespace HomeDockLauncher
{
    public enum WindowDisplayMode
    {
        TrayOnly,
        TaskbarOnly,
        TrayAndTaskbar
    }

    public sealed class LauncherSettings
    {
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 8686;
        public WindowDisplayMode WindowMode { get; set; } = WindowDisplayMode.TrayAndTaskbar;
        public string CustomSavePath { get; set; } = string.Empty;
    }

    public sealed class VersionManifest
{
    public string Name { get; set; } = "Home DOCK";
    public string Version { get; set; } = "0.0.0";
    public string Author { get; set; } = "SkyClerik";
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 8686;
    public string RunStatus { get; set; } = "user";
    public string Repository { get; set; } = "https://github.com/SkyClerik/HomeDock_v3";
    public string UpdateBranch { get; set; } = "release";
    public string UpdateManifestUrl { get; set; } = string.Empty;
    public string UpdateZipUrl { get; set; } = string.Empty;
    public string UpdateManifestUrlWin { get; set; } = string.Empty;
    public string UpdateManifestUrlLinux { get; set; } = string.Empty;
    public string UpdateZipUrlWin { get; set; } = string.Empty;
    public string UpdateZipUrlLinux { get; set; } = string.Empty;
}
}
