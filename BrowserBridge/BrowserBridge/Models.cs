namespace HomeDockServer
{
    public record TabInfo(string Id, string Dir, string File, string Title);
    public record ToggleModuleRequest(string TemplateFile, string TemplateId, bool Enabled);
    public record TabOrderItem(string Id, string Title);
    public record SaveTabsOrderRequest(List<TabOrderItem> Tabs);
    public record DeleteTabRequest(string Id, string Mode = "trash");
    public record PickPathRequest(string Mode = "file");
    public record SaveDataRequest(string Path, object Data);
    public record OpenDirRequest(string Path);
    public record RunAppRequest(string Path, string? Dir, string? Args);
    public record CreateTabRequest(string Template, string? Title, string? Folder);
    public record BrowserTabInfo(string Title, string Url);

    public class RunTabScriptRequest
    {
        public string ModuleKey { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string PayloadJson { get; set; } = "{}";
    }
}
