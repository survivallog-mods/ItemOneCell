using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using GameCore.HotUpdate;

namespace SurvivalLog.ItemOneCell;

internal static class ItemSizeTable
{
    internal const int FullPassMinIntervalMs = 5000;

    private static readonly Dictionary<int, (int w, int h)> Orig = new();
    private static bool _firstPass = true;

    internal static long LastFullPassMs = long.MinValue / 2;

    internal static int OrigCount => Orig.Count;

    internal static ConfigManager Cm()
    {
        try
        {
            if (!BaseSingleton<ConfigManager>.IsInstanceCreated)
                return null;
            return BaseSingleton<ConfigManager>.Instance;
        }
        catch { return null; }
    }

    internal static Config_Item FindRow(ConfigManager cm, int id)
    {
        try { return cm.Get_Config_Item(id); }
        catch { return null; }
    }

    internal static bool? IsFlat(Config_Item row)
    {
        var size = row.Size;
        if (size == null || size.Count < 2) return null;
        return size[0] == 1 && size[1] == 1;
    }

    private static string NameOf(Config_Item row)
    {
        try { return row.ItemName_Local; }
        catch { return ""; }
    }

    internal static bool FlattenRow(Config_Item row)
    {
        if (IsFlat(row) != false) return false;
        var size = row.Size;
        Orig.TryAdd(row.ID, (size[0], size[1]));
        size[0] = 1;
        size[1] = 1;
        return true;
    }

    internal static (int scanned, int changed, double ms) FlattenAll()
    {
        var cm = Cm();
        if (cm == null) return (0, 0, 0);
        var dict = cm._Config_Item_Dict;
        if (dict == null) return (0, 0, 0);

        var clock = Stopwatch.StartNew();
        int scanned = 0, changed = 0, bad = 0;
        var badIds = new List<int>();
        var biggest = _firstPass ? new List<(int area, string text)>() : null;
        try
        {
            foreach (var pair in dict)
            {
                var row = pair.Value;
                if (row == null) continue;
                scanned++;
                var flat = IsFlat(row);
                if (flat == null)
                {
                    bad++;
                    if (badIds.Count < 5) badIds.Add(row.ID);
                    continue;
                }
                if (biggest != null && flat == false)
                {
                    var size = row.Size;
                    biggest.Add((size[0] * size[1], row.ID + " " + NameOf(row) + " " + size[0] + "x" + size[1] + " -> 1x1"));
                }
                if (FlattenRow(row)) changed++;
            }
        }
        finally
        {
            LastFullPassMs = Environment.TickCount64;
        }
        clock.Stop();
        if (bad > 0) Trace("坏行跳过：" + bad + " 行（Size 为空或不足 2 个元素），如 " + string.Join("、", badIds));

        if (biggest != null)
        {
            _firstPass = false;
            biggest.Sort((a, b) => b.area.CompareTo(a.area));
            var top = new List<string>();
            for (int i = 0; i < biggest.Count && i < 5; i++) top.Add(biggest[i].text);
            if (top.Count > 0) Trace("最大变化：" + string.Join("；", top));
        }
        return (scanned, changed, clock.Elapsed.TotalMilliseconds);
    }

    internal static int RestoreAll()
    {
        var cm = Cm();
        if (cm == null) return 0;
        var dict = cm._Config_Item_Dict;
        if (dict == null) return 0;

        int restored = 0;
        foreach (var kv in Orig)
        {
            if (!dict.TryGetValue(kv.Key, out var row) || row == null) continue;
            var size = row.Size;
            if (size == null || size.Count < 2) continue;
            size[0] = kv.Value.w;
            size[1] = kv.Value.h;
            restored++;
        }
        Orig.Clear();
        return restored;
    }

    internal static bool FullPassDue(long nowMs) => nowMs - LastFullPassMs > FullPassMinIntervalMs;

    internal static void Trace(string line)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(BepInEx.Paths.BepInExRootPath, "ItemOneCell_trace.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + "\r\n",
                new UTF8Encoding(false));
        }
        catch { }
    }
}
