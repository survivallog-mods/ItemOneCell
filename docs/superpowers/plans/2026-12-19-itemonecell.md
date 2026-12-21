# ItemOneCell 物品一格 实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 新建一个 BepInEx mod，让游戏里所有物品在所有格子里只占 1×1；改开关后下次进档生效，没有逐帧和轮询开销。

**Architecture:** 物品占格写在物品表 `Config_Item.Size`，每件物品创建时从表里抄一次。mod 用两个 Harmony prefix 只写这张表：进档前（`ItemManager.StartBattle`）全表压成 1×1；创建物品前（`ItemManager.AddItem` 长重载）看一眼那一行，不是 1×1 就压平，并按 5 秒节流顺带做一次全表。开关关着进档时把本进程记下的原值写回。不写物品实例，不写存档。

**Tech Stack:** BepInEx 6 IL2CPP（net6.0）+ Il2CppInterop + HotUpdate interop + 0Harmony。

**Spec:** `docs/superpowers/specs/2026-12-19-itemonecell-design.md`（v1.2，设计已批准）。决策依据：`docs/adr/0001-flatten-item-table-at-battle-start.md`。

## Global Constraints

- 路径：本仓 `E:\Game\Mod\survivallog-mods\ItemOneCell\`，工程目录 `SurvivalLog.ItemOneCell\`；游戏 `E:\SteamLibrary\steamapps\common\Survival Log\`；套件中枢 `E:\Game\Mod\survivallog-mods\suite\`。
- csproj：`net6.0`，`AssemblyName` 和 `RootNamespace` 都是 `SurvivalLog.ItemOneCell`，`Nullable=disable`，`DebugType=embedded`，`AppendTargetFrameworkToOutputPath=false`。`<Version>` 占位 `0.1.0`，正式号由作者定。
- 插件标识：Guid `com.local.survivallog.itemonecell`，Name `ItemOneCell`，Harmony 实例用同一个 Guid。ModCenter 显示名「物品一格」，清单用 mcSpec 3。
- 配置只有一个键：`General:Enabled`（bool，默认 true）。
- 范围与红线（spec §2、§5.3、§6）：只挂 `ItemManager.StartBattle` 和 `ItemManager.AddItem`（参数最多的那个重载，当前 21 参）两个公开方法；不写 `ItemData`、不写存档、不写游戏文件；不注入类、不建 MonoBehaviour、不做轮询、不做帧级守卫。
- 钩 2 的节流：两次全表之间至少隔 5000 ms。钩 1 不受节流，每次进档都做全表。
- 日志前缀 `[ItemOneCell]`；自证文件 `BepInEx\ItemOneCell_trace.txt`。
- 取证基线：gamekb `2026-12-19_27500070`。interop 签名已用 Mono.Cecil 核对（2026-12-19）：`StartBattle(GameSaveData gameSave)` 1 参；`AddItem` 长重载 21 参，第 2 个参数名 `itemConfigId`；`ConfigManager._Config_Item_Dict`、`Config_Item.Size`（`Il2CppSystem.Collections.Generic.List<int>`）都可直接访问。
- 构建看退出码，不许接管道：
  `"E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" build "E:/Game/Mod/survivallog-mods/ItemOneCell/SurvivalLog.ItemOneCell" -c Release > "E:/Game/Mod/survivallog-mods/ItemOneCell/build.log" 2>&1; echo $?`
- 游戏单实例红线：`tasklist` 原始输出里有 `SurvivalLog.exe` 时，不部署 dll、不启动游戏、不结束进程。
- 代码：没有明确要求就不写注释、不写测试。取证结论和取舍写进 `SurvivalLog.ItemOneCell/DESIGN.md`。
- 提交：只在作者指示时提交，格式 `<type>：<描述>`；`git add` 写明确文件清单，不用 `-A`。每个任务做完先停下来报告，不自行提交。suite 仓有作者未提交的改动时，只改内容、不替作者暂存。
- 由作者本人做、本计划不排步骤的事：给新仓配提交身份、新建 GitHub 远端仓并推送、定正式版本号、跑发版、上架 N 网、套件线发版。
- 行数上限：单个 .cs 不超过 500 行。

## 开工前要作者定的两件事

1. **提交身份与建仓**。本仓现在只有 `docs\`，还没 `git init`。由代理执行 `git init`（Task 1 Step 1），还是作者自己建？`user.name` / `user.email` 照兄弟仓各仓内配置。
2. **工作分支**。在新分支 `feat/itemonecell` 上做，还是直接在 `main` 上做？

## Review Focus

spec 隐含、但没有单独步骤去验的五种情况。每条已归到对应任务。

1. **进档之前就被创建的物品（地面物品、新开局的引导家具）** → 钩 1 还没跑，要靠钩 2 在第一次创建时把全表做了，这些物品也必须是 1×1。→ Task 2 Step 3（首次调用必然触发全表）、Task 4 第 8 条
2. **读档时几千件物品连续创建，钩 2 被高频调用** → 每件只读不写；不能被拖进反复全表。→ Task 2 Step 1 的节流规则、Task 4 第 2 条（看 trace 里全表次数）
3. **钩子里的 mod 代码抛异常**（表没就绪、interop 调用失败）→ 游戏不能崩，不往外抛；钩 1 失败时钩 2 仍逐行兜底。→ Task 2 Step 2、3、4，Task 4 第 14 条
4. **游戏更新后 `AddItem` 多一个参数** → 按「名字 + 参数最多的重载」选目标，不写死类型清单，挂得上；真挂不上时启动日志一行 Error。→ Task 2 Step 4，Task 5 Step 4
5. **别的 mod 加进来的坏行：`Size` 为 null 或不足 2 个元素** → 跳过不崩，不算压平。→ Task 2 Step 1 的表末两行、Task 4 第 14 条

---

### Task 1: 项目骨架（能编译的空 mod）

**Files:**
- Create: `.gitignore`
- Create: `LICENSE`
- Create: `ModShared/WelcomeTip.cs`
- Create: `SurvivalLog.ItemOneCell/SurvivalLog.ItemOneCell.csproj`
- Create: `SurvivalLog.ItemOneCell/modcenter.json`
- Create: `SurvivalLog.ItemOneCell/ItemOneCellPlugin.cs`

**Interfaces:**
- Produces: `public sealed class ItemOneCellPlugin : BasePlugin`；常量 `Guid = "com.local.survivallog.itemonecell"`、`Name = "ItemOneCell"`、`Version = "0.1.0"`（必须与 csproj 的 `<Version>` 一致）；`internal static new ManualLogSource Log`；`internal static ConfigEntry<bool> Enabled`；`internal static volatile bool Active`
- Produces: cfg 键 `General:Enabled`（bool，默认 true）

- [ ] **Step 1: 初始化 git 仓**（按作者对「开工前第 1 件事」的答复；作者自己建就跳过）——`git -C "E:/Game/Mod/survivallog-mods/ItemOneCell" init -b <作者定的分支>`。Expected：`git -C "E:/Game/Mod/survivallog-mods/ItemOneCell" status` 能跑，分支名正确
- [ ] **Step 2: 复制三份现成文件**
  - `.gitignore`，五行：`bin/`、`obj/`、`release/`、`build.log`、`coscli_output/`（照 `E:\Game\Mod\survivallog-mods\DyeSpeed\.gitignore`）
  - `LICENSE`：从 `E:\Game\Mod\survivallog-mods\DyeSpeed\LICENSE` 原样复制
  - `ModShared\WelcomeTip.cs`：从 `E:\Game\Mod\survivallog-mods\suite\ModShared\WelcomeTip.cs` 原样复制
  - 检查：两份复制件与源文件逐字节相同
- [ ] **Step 3: 建 csproj**——照 `E:\Game\Mod\survivallog-mods\DyeSpeed\SurvivalLog.DyeSpeed\SurvivalLog.DyeSpeed.csproj`，只改三处，其余不动：`AssemblyName` 和 `RootNamespace` 改成 `SurvivalLog.ItemOneCell`，`<Version>` 写 `0.1.0`。引用（含 `0Harmony`）、`..\ModShared\WelcomeTip.cs` 的 `Compile`、`modcenter.json` 的 `EmbeddedResource` 照抄
- [ ] **Step 4: 建 modcenter.json**——mcSpec 3，UTF-8 无 BOM，内容如下（文案已定，照写）

```json
{
  "mcSpec": 3,
  "display": "物品一格",
  "summary": "所有物品只占 1 格：背包、柜子、冰箱、货架里原来的 2×2、3×3 大件全部缩成 1×1。",
  "usage": {
    "intro": "游戏里多数物品默认占 2×2 共 4 格，大件更大。本 mod 让所有物品都只占 1 格。",
    "sections": [
      {
        "heading": "怎么用",
        "bullets": [
          "装上就生效，没有别的设置：进档后物品全部变成 1 格，用的是小图标",
          "改了开关以后要重新读档才生效"
        ]
      },
      {
        "heading": "重要提醒",
        "bullets": [
          "关闭、卸载本 mod，或游戏更新后本 mod 暂时失效时，物品会恢复原来的占格。按 1 格摆满的背包和柜子会放不下，多出来的物品会掉在地上，大柜子还可能被游戏标上作弊印记",
          "要关闭或卸载，请先进游戏把背包和柜子清出大量空位，再关",
          "本 mod 不写存档、不改游戏文件"
        ]
      }
    ]
  },
  "groups": []
}
```

  - 检查：`head -c 3 SurvivalLog.ItemOneCell/modcenter.json | od -An -tx1` 的输出以 `7b` 开头（不是 `ef bb bf`）；`python -I -c "import json,sys; json.load(open(sys.argv[1],encoding='utf-8')); print('json ok')" SurvivalLog.ItemOneCell/modcenter.json` 输出 `json ok`
- [ ] **Step 5: 建 ItemOneCellPlugin.cs**——本任务只有入口和配置，不挂钩（钩子在 Task 2 接入）。`Load()` 依次做四件事：
  - `Log = base.Log;`
  - 绑定 `Enabled = Config.Bind("General", "Enabled", true, "物品一格总开关（关闭=物品恢复官方占格，重新读档后生效）。");`
  - `Active = Enabled.Value;`，然后打一行 `Log.LogInfo("[ItemOneCell] loaded（Enabled=" + Enabled.Value + "）");`
  - `WelcomeTip.Install(Log);`
  - 命名空间用文件作用域写法 `namespace SurvivalLog.ItemOneCell;`，类名和文件名对应；骨架照 `DyeSpeed\SurvivalLog.DyeSpeed\DyeSpeedPlugin.cs`
- [ ] **Step 6: 构建**——命令见 Global Constraints。Expected：退出码 0，`build.log` 里 0 error，存在 `SurvivalLog.ItemOneCell\bin\Release\SurvivalLog.ItemOneCell.dll`
- [ ] **Step 7: 停下来报告**，提交与否由作者发话

### Task 2: 压平、还原与两个钩子

**Files:**
- Create: `SurvivalLog.ItemOneCell/ItemSizeTable.cs`
- Create: `SurvivalLog.ItemOneCell/ItemOneCellHooks.cs`
- Modify: `SurvivalLog.ItemOneCell/ItemOneCellPlugin.cs`（`Load()` 里接入钩子）
- Modify: `E:\Game\Mod\survivallog-mods\suite\tools\gamekb\moddeps.json`（新增 `ItemOneCell` 条目）

**Interfaces:**
- Consumes: Task 1 的 `ItemOneCellPlugin.Guid`、`Log`、`Enabled`、`Active`
- Produces: `internal static class ItemSizeTable`
  - `internal const int FullPassMinIntervalMs = 5000;`
  - `internal static long LastFullPassMs`（初值 `long.MinValue / 2`，`FlattenAll` 每次结束都更新）
  - `internal static int OrigCount { get; }`（原值表行数）
  - `internal static GameCore.HotUpdate.ConfigManager Cm()`（实例未创建时返回 null）
  - `internal static bool? IsFlat(GameCore.HotUpdate.Config_Item row)`（`Size` 为 null 或元素数 < 2 返回 null；等于 (1,1) 返回 true；否则 false）
  - `internal static bool FlattenRow(GameCore.HotUpdate.Config_Item row)`（写了返回 true）
  - `internal static (int scanned, int changed, double ms) FlattenAll()`
  - `internal static int RestoreAll()`（返回写回的行数）
  - `internal static bool FullPassDue(long nowMs)`
  - `internal static void Trace(string line)`（追加一行到自证文件，行首加 `yyyy-MM-dd HH:mm:ss `；失败静默）
- Produces: `internal static class ItemOneCellHooks`
  - `internal static void Install()`
  - `private static void StartBattlePrefix()`
  - `private static void AddItemPrefix(int itemConfigId)`

- [ ] **Step 1: 写 `ItemSizeTable`**——规则部分对照下表逐行核对（自检用，不写测试代码）：

| 行的 `Size` | 原值表 | `IsFlat` | `FlattenRow` | 原值表变化 |
|---|---|---|---|---|
| `[2, 2]` | 没有这个 ID | false | 写成 `[1, 1]`，返回 true | 记下 (2, 2) |
| `[12, 9]` | 没有这个 ID | false | 写成 `[1, 1]`，返回 true | 记下 (12, 9) |
| `[2, 2]` | 已有 (3, 3) | false | 写成 `[1, 1]`，返回 true | 不覆盖 |
| `[1, 1]` | 任意 | true | 不动，返回 false | 不记 |
| `null` 或 `[2]` | 任意 | null | 不动，返回 false | 不记 |

  - 取 `ConfigManager` 实例：照 `E:\Game\Mod\survivallog-mods\suite\ModShared\BagTableRw.cs` 的 `BagTable.Cm()`（本仓只带这几行，不引入整份 `BagTableRw`）
  - `FlattenAll`：`cm` 或 `cm._Config_Item_Dict` 为 null 返回 `(0, 0, 0)`。否则 `foreach (var pair in dict)`（照 `BagTable.RewriteSize` 的遍历写法），对每个非 null 的 `pair.Value` 调 `FlattenRow`，用 `System.Diagnostics.Stopwatch` 计时。进程内第一次全表时，把面积最大的 5 件记进 trace：`{ID} {ItemName_Local} {w}x{h} -> 1x1`
  - `RestoreAll`：`cm` 为 null 返回 0。对原值表每个 `(ID → w, h)`，字典里还有这个 ID 且 `Size` 可写就写回，计一行；最后清空原值表。不新建行
  - `FullPassDue(nowMs)`：`nowMs - LastFullPassMs > FullPassMinIntervalMs`
  - `Trace`：文件是 `Path.Combine(BepInEx.Paths.BepInExRootPath, "ItemOneCell_trace.txt")`，写法照 `E:\Game\Mod\survivallog-mods\BackpackExpand\SurvivalLog.BackpackExpand\BackpackExpandPlugin.cs` 的 `Engine.WriteTrace`，改成追加写
- [ ] **Step 2: 写 `StartBattlePrefix`**——整体包在 try/catch 里，异常不往外抛：只打一次 `Log.LogWarning("[ItemOneCell] 钩子异常（后续静默）：" + e.Message)`，写日志这一行自己也要包在 try/catch 里（照 `DyeSpeed\SurvivalLog.DyeSpeed\HoursPerBucketPatch.cs` 的 `Postfix`），之后的异常静默。正常路径：
  - `ItemOneCellPlugin.Active = ItemOneCellPlugin.Enabled.Value;`
  - `Active` 为真：调 `FlattenAll()`，打 `Log.LogInfo("[ItemOneCell] 进档全表：扫描 {scanned} 行，压平 {changed} 行，耗时 {ms:F1} ms")`，`Trace` 同样一行
  - `Active` 为假且 `OrigCount > 0`：调 `RestoreAll()`，打 `Log.LogInfo("[ItemOneCell] 开关关闭：已还原 {n} 行官方占格")`，`Trace` 同样一行
- [ ] **Step 3: 写 `AddItemPrefix`**——异常处理同 Step 2（与钩 1 共用一个「只告警一次」标记）。正常路径：
  - `ItemOneCellPlugin.Active` 为假 → 返回
  - `Cm()` 为 null → 返回；`cm.Get_Config_Item(itemConfigId)` 为 null → 返回
  - `IsFlat(row) != false` → 返回（已是 1×1，或坏行）
  - `FullPassDue(Environment.TickCount64)` 为真 → `FlattenAll()`，`Trace("[自愈] 创建物品 " + itemConfigId + " 时发现未压平，已全表重压：压平 {changed} 行")`
  - 否则 → `FlattenRow(row)`，`Trace("[兜底] 物品 " + itemConfigId + " 那一行压平为 1x1")`
  - 这条路径不打 BepInEx 日志（读档时可能连续命中），只写自证文件
- [ ] **Step 4: 写 `Install()`**——结构照 `DyeSpeed\…\HoursPerBucketPatch.cs` 的 `Install`（整体 try/catch，任何失败只打 `LogError`，不往外抛）。不用 `[HarmonyPatch]` + `PatchAll`，改手动挂，写法照 `E:\Game\Mod\survivallog-mods\CabinetEverywhere\SurvivalLog.CabinetEverywhere\SizeGuardHook.cs`：
  - `var harmony = new Harmony(ItemOneCellPlugin.Guid);`
  - `startBattle = AccessTools.Method(typeof(ItemManager), "StartBattle")`（该类只有这一个重载）
  - `addItem`：在 `AccessTools.GetDeclaredMethods(typeof(ItemManager))` 里取名字是 `"AddItem"` 的那些，按参数个数降序取第一个。不写死类型清单
  - 两个都挂 prefix：`new HarmonyMethod(typeof(ItemOneCellHooks), nameof(对应的前缀方法))`
  - 自检四件事：两个目标都找得到；`Harmony.GetPatchInfo(target).Prefixes.Count > 0`（各查一次）；`addItem` 的参数名里有 `itemConfigId`
  - 全过：`Log.LogInfo("[ItemOneCell] 钩子已挂上：ItemManager.StartBattle prefix、ItemManager.AddItem(" + 参数个数 + "参) prefix")`
  - 任一不过或抛异常：`Log.LogError("[ItemOneCell] 钩子未生效——本会话按官方占格")`
- [ ] **Step 5: 接进 `Load()`**——在 `WelcomeTip.Install(Log)` 之前加一行 `ItemOneCellHooks.Install();`。`Enabled` 为 false 时也挂钩（下次进档要靠钩 1 还原）
- [ ] **Step 6: 登记 moddeps.json**——在 `E:\Game\Mod\survivallog-mods\suite\tools\gamekb\moddeps.json` 末尾新增一个键（给上一个条目 `DyeSpeed` 的右花括号补逗号），两空格缩进：

```json
  "ItemOneCell": {
    "harmony": [
      {
        "type": "GameCore.HotUpdate.Battle.Logic.ItemManager",
        "method": "StartBattle",
        "params": 1
      },
      {
        "type": "GameCore.HotUpdate.Battle.Logic.ItemManager",
        "method": "AddItem",
        "params": 21
      }
    ],
    "configFields": [
      {
        "accessor": "_Config_Item_Dict",
        "rowType": "Config_Item",
        "fields": ["Size"]
      }
    ],
    "nativeSigs": []
  }
```

- [ ] **Step 7: 跑依赖核对**——`node "E:/Game/Mod/survivallog-mods/suite/tools/gamekb/modcompat_check.js" "E:/Game/Mod/survivallog-mods/gamekb/2026-12-19_27500070"`。Expected：`## ItemOneCell` 下面四行 `[ok]`：`GameCore.HotUpdate.Battle.Logic.ItemManager.StartBattle(1参)`、`…ItemManager.AddItem(21参)`、`_Config_Item_Dict ✓`、`Config_Item.Size`；末行是 `== 汇总：RED=0 WARN=0 (ALL GREEN) ==`
- [ ] **Step 8: 构建**——命令见 Global Constraints。Expected：退出码 0，0 error
- [ ] **Step 9: 停下来报告**，提交与否由作者发话

### Task 3: 文档与发版脚手架

**Files:**
- Create: `release.ps1`
- Create: `README.md`
- Create: `ReleaseREADME.md`
- Create: `SurvivalLog.ItemOneCell/CHANGELOG.md`
- Create: `SurvivalLog.ItemOneCell/DESIGN.md`
- Create: `SurvivalLog.ItemOneCell/VERIFY.md`

**Interfaces:**
- Consumes: Task 1 的 csproj `<Version>` 和插件 `Version` 常量（`release.ps1` 会核对两者一致）

- [ ] **Step 1: 复制 `release.ps1`**——从 `E:\Game\Mod\survivallog-mods\DyeSpeed\release.ps1` 原样复制到仓根。脚本按仓目录名取 mod 名，不用改。检查：与源文件逐字节相同
- [ ] **Step 2: 写 CHANGELOG.md**——开头三行引语照 `DyeSpeed\SurvivalLog.DyeSpeed\CHANGELOG.md`（换成 ItemOneCell 的名字和路径），下面一节 `## v0.1.0（2026-12-19，新 MOD：物品一格）`，两条：`- **新增**：` 所有物品占格改为 1×1，装上即生效，只有一个总开关；`- **提示**：` 改开关后重新读档生效；关闭或卸载前先把背包和柜子清出大量空位
- [ ] **Step 3: 写 `README.md`（仓根）和 `ReleaseREADME.md`**——版式照 `DyeSpeed` 的两份同名文件。内容只能用下面这些事实，不要添别的承诺：
  - 功能：所有物品只占 1 格。游戏里多数物品默认占 2×2（4 格），大件更大（整只全羊 12×9），装上后全部是 1×1，同样的背包能多放大约 4 倍的件数
  - 怎么知道生效：进档后背包、柜子里的物品都变成 1 格的小图标
  - 配置：`General.Enabled`（总开关，默认开）；首次启动自动生成 cfg；改了以后重新读档生效
  - 重要提醒（必须写）：关闭、卸载，或游戏更新后本 mod 暂时失效时，物品恢复原来的占格；按 1 格摆满的背包和柜子会放不下，多出来的物品掉在地上，大柜子还可能被游戏标上作弊印记。要关闭或卸载，先进游戏把背包和柜子清出大量空位
  - 不写存档、不改游戏文件；本 mod 只改物品表里的两个整数（宽、高），不碰任何一件物品
  - 卸载 = 删 dll（先清空位）
  - `README.md` 末尾照模板带一节英文简介
- [ ] **Step 4: 写 DESIGN.md**——骨架照 `DyeSpeed\SurvivalLog.DyeSpeed\DESIGN.md`，七节：
  1. 功能定位（一段）
  2. 实现原理（事实表指向 spec §3，每条带 RVA；压平与还原规则；两个钩子各管什么）
  3. 代码结构（一张表：`ItemOneCellPlugin.cs`、`ItemSizeTable.cs`、`ItemOneCellHooks.cs`、`ModShared\WelcomeTip.cs` 各一行）
  4. 配置项（`General.Enabled`）
  5. 已知边界（改开关下次进档生效；关闭、卸载、失效后读档会掉东西并可能被盖作弊印；`OnSyncItem` 这条创建路径不经过钩 2；物品表是否会在进档后被洗回原值待实机，钩 2 会自愈）
  6. 迭代维护清单（改挂钩点或表字段要同步 `moddeps.json` 和本文；游戏更新后跑 `modcompat_check.js`；每次发版在 CHANGELOG 补节）
  7. 防盗署名气泡（内容照 DyeSpeed 的 §7）
  开头三行引语写明：决策与取证见 spec，本文随源码存放，每次迭代同步更新
- [ ] **Step 5: 写 VERIFY.md**——装机验证清单，版式照 `DyeSpeed\SurvivalLog.DyeSpeed\VERIFY.md`（结果行先留空）。开头写部署方式、自证文件路径 `BepInEx\ItemOneCell_trace.txt`、日志前缀 `[ItemOneCell]`；下面是 Task 4 的 14 个复选框
- [ ] **Step 6: 打包自检**——在仓根运行 `powershell -NoProfile -ExecutionPolicy Bypass -File './release.ps1' -PackageOnly`（只构建和打包，不发版、不推送；路径要加引号，Git Bash 会吃掉反斜杠）。Expected：末尾有 `package-only done: ...\release\SurvivalLog.ItemOneCell_v0.1.0.zip`；`unzip -l release/SurvivalLog.ItemOneCell_v0.1.0.zip` 的清单里有 `BepInEx/plugins/SurvivalLog.ItemOneCell.dll` 和 `README.md`，没有 cfg
- [ ] **Step 7: 停下来报告**，提交与否由作者发话

### Task 4: 实机验证（作者执行）

**Files:**
- Modify: `SurvivalLog.ItemOneCell/VERIFY.md`（勾选并记录结果）
- Modify: `docs/superpowers/specs/2026-12-19-itemonecell-design.md`、`SurvivalLog.ItemOneCell/DESIGN.md`（有偏差才改）

**Interfaces:**
- Consumes: Task 2 构建出的 dll；Task 3 的 VERIFY.md

- [ ] **Step 1: 部署**——先看 `tasklist` 原始输出：有 `SurvivalLog.exe` 就停下等作者。没有就把 `SurvivalLog.ItemOneCell\bin\Release\SurvivalLog.ItemOneCell.dll` 复制到 `E:\SteamLibrary\steamapps\common\Survival Log\BepInEx\plugins\`。Expected：目标文件的修改时间和构建时间一致
- [ ] **Step 2: 作者进档走一遍 VERIFY.md**——前置：一个物品多、背包和柜子比较满的老存档，里面有原本 2×2 的普通物品，最好有大件（整只全羊这类）。
  1. 日志和面板：`BepInEx\LogOutput.log` 里有 `[ItemOneCell] 钩子已挂上`（带 `AddItem(21参)`）和 `[ItemOneCell] loaded`；MOD 管理中心有「物品一格」页，只有启停开关，「使用说明」弹窗内容正确；日志里有 `清单(tp) com.local.survivallog.itemonecell: 命中资源 'SurvivalLog.ItemOneCell.modcenter.json'`，没有 `解析失败`。若出现 `整单忽略`：说明这版面板不接受空的 `groups`，改为不内嵌清单（去掉 csproj 的 `EmbeddedResource`、删 `modcenter.json`），面板退回「仅启停」页，记进 DESIGN.md §5
  2. 老存档读档：背包、柜子、冰箱里原本 2×2 的物品都是 1 格，大件也是 1 格；物品数量和读档前一致。自证文件里有 `进档全表：扫描 ____ 行，压平 ____ 行，耗时 ____ ms`，耗时在几十毫秒以内；读档全程全表只出现 1 次（最多再加首次创建物品触发的 1 次）
  3. 新捡、新做的物品是 1 格。背包只剩 1 个空格时，能捡起原本 2×2 的物品
  4. 点「整理」：物品紧凑排列，没有重叠，没有丢件
  5. 上下楼梯、家人寻路正常
  6. 交易、烹饪、切肉、畜舍、补给站各走一遍，没有异常
  7. 货架、机器人、工作台页正常
  8. 序章、灾前章节各进一次档，确认都生效。新开一局也生效：地上的物品拖进背包是 1 格
  9. 与红警塔一起开：光棱塔包裹是 1 格
  10. 开着 mod，背包柜子塞满 → 存档 → 读档：物品原位放回，一件不掉，屏幕左下角没有出现暗色印记
  11. 整理塞满背包 → 关开关 → 读档：物品恢复官方占格；放不下的被官方读档修复处理。记录：掉地上的数量 ______，有没有丢件 ______，屏幕左下角有没有暗色印记 ______，日志里有没有判罚记录 ______
  12. 删 dll → 读档：同第 11 条。记录同上
  13. 进档后过 30 秒以上，再捡东西、开货架页、开温室和畜舍面板：都按 1×1 计算。看自证文件进档之后有没有 `[自愈]` 行：有，说明物品表被洗回原值过，记下出现时间，评估是否要在洗回完成点再加一个钩子；没有，保持两个钩子
  14. 日志里没有以 `[ItemOneCell]` 开头的 Warning 或 Error；自证文件里没有异常内容
- [ ] **Step 3: 回填**——把每条的结果写进 VERIFY.md。有偏差的，同步改 spec 的 §3 或 §7 和 DESIGN.md，并停下来报告。第 2 条的实测耗时超过 100 ms 时也要报告（压平遍历要换更直接的读法）
- [ ] **Step 4: 停下来报告**，提交与否由作者发话

### Task 5: 套件登记（改 suite 中枢仓，Task 4 全过之后）

**前置**：作者定好正式版本号（改 csproj 的 `<Version>`、插件的 `Version` 常量，CHANGELOG 加对应节）；作者定好进不进安装器的「推荐安装」默认勾选。`moddeps.json` 已在 Task 2 登记，这里不动。

**Files（都在 `E:\Game\Mod\survivallog-mods\suite\`）:**
- Modify: `tools/get_mod_versions.ps1`
- Modify: `installer/installer.iss`
- Modify: `tools/install_notes.tpl.txt`、`README.md`、`docs/00-目录说明.md`

- [ ] **Step 1: 进 mod 名单**——`tools\get_mod_versions.ps1` 的 `Get-SuiteModList` 返回的数组末尾加 `'ItemOneCell'`
- [ ] **Step 2: 改 `installer\installer.iss`**——四处，写法照同文件里 `mod_predloot` 的几行：
  - 文件头的 `#ifndef VerPreDisasterLoot` 块之后，加同款 `#ifndef VerItemOneCell` 块，默认版本写正式号
  - `[Components]` 末尾加 `Name: "mod_itemonecell"; Description: "物品一格：所有物品只占 1 格"; Types: full custom`。进「推荐安装」的话 `Types` 再加 `recommended`，并在 `[Types]` 的 `recommended` 描述末尾补「+ 物品一格」
  - `[InstallDelete]` 末尾加 `Type: files; Name: "{app}\BepInEx\plugins\SurvivalLog.ItemOneCell.dll"`
  - `[Files]` 的 `mod_predloot` 两行之后加两行：dll（`Flags: ignoreversion`）和 README（`DestDir: "{app}\MOD说明"`、`DestName: "物品一格.md"`）。不预置 cfg
- [ ] **Step 3: 改说明文字**——`tools\install_notes.tpl.txt` 的包清单加一行 `SurvivalLog.ItemOneCell_v{V_ItemOneCell}.zip     物品一格`（占位符写法照同文件里别的 mod）；`README.md` 的 mod 表加一行（中文名「物品一格 ItemOneCell」、一句话说明、仓库链接 `https://github.com/survivallog-mods/ItemOneCell`）；`docs\00-目录说明.md` 的 mod 清单补上 ItemOneCell；`CHANGELOG.md` 由作者在套件发版时补节。`version.json` 的 `pins` 表不用加
- [ ] **Step 4: 验证**——重跑 Task 2 Step 7 的 `modcompat_check.js`，Expected 仍是 ALL GREEN。安装器本身由作者走套件线发版（`tools\publish.ps1`）时验证：安装器组件列表里有「物品一格」
- [ ] **Step 5: 停下来报告**。suite 仓有作者未提交的改动时，只改内容、不替作者暂存
