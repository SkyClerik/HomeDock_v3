using System.IO;

namespace HomeDockServer
{
    public record TabInfo(string Id, string Dir, string File, string Title);
    public record ToggleModuleRequest(string FolderId = "", bool Enabled = true);
    public record TabOrderItem(string Id, string Title);
    public record SaveTabsOrderRequest(List<TabOrderItem> Tabs);
    public record DeleteTabRequest(string Id, string Mode = "trash");
    public record PickPathRequest(string Mode = "file");
    public record SaveDataRequest(string Path, object Data);
    public record OpenDirRequest(string Path);
    public record RunAppRequest(string Path, string? Dir, string? Args);
    public record CreateTabRequest(string Template, string? Title, string? Folder);
    public record BrowserTabInfo(string Title, string Url);
    public record PickWallpaperRequest(string TabId = "");
    public record DeleteWallpaperRequest(string TabId = "", string FileName = "");

    public sealed class FolderLockedException : IOException
    {
        public string FolderName { get; }

        public FolderLockedException(string folderName, Exception? inner = null)
            : base($"Folder '{folderName}' is locked.", inner)
        {
            FolderName = folderName;
        }
    }
}
