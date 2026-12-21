using System;
using System.Linq;
using System.Reflection;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;

namespace SurvivalLog.ItemOneCell;

internal static class ItemOneCellHooks
{
    private static bool _warned;

    internal static void Install()
    {
        try
        {
            var harmony = new Harmony(ItemOneCellPlugin.Guid);
            var startBattle = AccessTools.Method(typeof(ItemManager), "StartBattle");
            var addItem = AccessTools.GetDeclaredMethods(typeof(ItemManager))
                .Where(m => m.Name == "AddItem")
                .OrderByDescending(m => m.GetParameters().Length)
                .FirstOrDefault();
            if (startBattle == null || addItem == null)
            {
                Fail("找不到 ItemManager.StartBattle 或 ItemManager.AddItem");
                return;
            }

            harmony.Patch(startBattle, prefix: new HarmonyMethod(typeof(ItemOneCellHooks), nameof(StartBattlePrefix)));
            harmony.Patch(addItem, prefix: new HarmonyMethod(typeof(ItemOneCellHooks), nameof(AddItemPrefix)));

            var hasItemId = addItem.GetParameters().Any(p => p.Name == "itemConfigId");
            if (!HasPrefix(startBattle) || !HasPrefix(addItem) || !hasItemId)
            {
                Fail("补丁没挂上，或 AddItem 没有 itemConfigId 参数");
                return;
            }
            ItemOneCellPlugin.Log.LogInfo("[ItemOneCell] 钩子已挂上：ItemManager.StartBattle prefix、ItemManager.AddItem("
                + addItem.GetParameters().Length + "参) prefix");
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
    }

    private static bool HasPrefix(MethodBase method)
    {
        var info = Harmony.GetPatchInfo(method);
        return info != null && info.Prefixes.Count > 0;
    }

    private static void Fail(string why)
    {
        try
        {
            ItemOneCellPlugin.Log.LogError("[ItemOneCell] 钩子未生效——本会话按官方占格：" + why);
        }
        catch { }
    }

    private static void StartBattlePrefix()
    {
        try
        {
            ItemOneCellPlugin.Active = ItemOneCellPlugin.Enabled.Value;
            if (ItemOneCellPlugin.Active)
            {
                var (scanned, changed, ms) = ItemSizeTable.FlattenAll();
                var line = "进档全表：扫描 " + scanned + " 行，压平 " + changed + " 行，耗时 " + ms.ToString("F1") + " ms";
                ItemOneCellPlugin.Log.LogInfo("[ItemOneCell] " + line);
                ItemSizeTable.Trace(line);
            }
            else if (ItemSizeTable.OrigCount > 0)
            {
                var line = "开关关闭：已还原 " + ItemSizeTable.RestoreAll() + " 行官方占格";
                ItemOneCellPlugin.Log.LogInfo("[ItemOneCell] " + line);
                ItemSizeTable.Trace(line);
            }
        }
        catch (Exception e) { WarnOnce(e); }
    }

    private static void AddItemPrefix(int itemConfigId)
    {
        try
        {
            if (!ItemOneCellPlugin.Active) return;
            var cm = ItemSizeTable.Cm();
            if (cm == null) return;
            var row = ItemSizeTable.FindRow(cm, itemConfigId);
            if (row == null || ItemSizeTable.IsFlat(row) != false) return;

            if (ItemSizeTable.FlattenRow(row))
                ItemSizeTable.Trace("[兜底] 物品 " + itemConfigId + " 那一行压平为 1x1");
            if (ItemSizeTable.FullPassDue(Environment.TickCount64))
                ItemSizeTable.Trace("[自愈] 创建物品 " + itemConfigId + " 时发现未压平，已全表重压：压平 "
                    + ItemSizeTable.FlattenAll().changed + " 行");
        }
        catch (Exception e) { WarnOnce(e); }
    }

    private static void WarnOnce(Exception e)
    {
        if (_warned) return;
        _warned = true;
        try
        {
            ItemOneCellPlugin.Log.LogWarning("[ItemOneCell] 钩子异常（后续静默）：" + e.Message);
        }
        catch { }
    }
}
