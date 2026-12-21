using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SurvivalLog.ModShared;

namespace SurvivalLog.ItemOneCell;

[BepInPlugin(Guid, Name, Version)]
public sealed class ItemOneCellPlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.itemonecell";
    public const string Name = "ItemOneCell";
    public const string Version = "0.1.0";
    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static volatile bool Active;

    public override void Load()
    {
        Log = base.Log;
        Enabled = Config.Bind("General", "Enabled", true, "物品一格总开关（关闭=物品恢复官方占格，重新读档后生效）。");
        Active = Enabled.Value;
        Log.LogInfo("[ItemOneCell] loaded（Enabled=" + Enabled.Value + "）");
        ItemOneCellHooks.Install();
        WelcomeTip.Install(Log);
    }
}
