namespace HomeDockServer
{
    public interface ITabModule
    {
        // Уникальный ключ модуля (например, "17_cstest" или "combat_engine")
        string ModuleKey { get; }

        // Единый метод обработки действий
        string Execute(TabScriptContext ctx);
    }
}
