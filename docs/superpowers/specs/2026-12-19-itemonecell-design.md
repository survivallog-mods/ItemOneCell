# 物品一格 ItemOneCell — 设计文档

> 版本：2026-12-19 v1（初稿）→ 2026-12-19 v1.1（并入复核结果：更正 4 处事实错误；补读档修复判罚与作弊证据；补「进档前已有物品创建」；ADR 合成一份；补「开着 mod 读档不掉」的取证）→ v1.3（独立评审后修订：钩 2 取行包进 try；钩 2 先压平这一行再做自愈全表；坏行汇总记自证；补「改开关后第一次进档的地面物品」边界；README 警告补「游戏更新后失效」；§5.9 更正 configFields）
> 取证基线：gamekb `2026-12-19_27500070`（GameAssembly.dll buildid 27500070）。RVA 来自该基线的 il2cpp dump + Iced 反汇编 + E8/E9 调用点扫描；物品表数据来自 `2026-12-05_27111138` 的 `tables/Config_Item.json`（12-19 快照没有采表）。
> 状态：**设计已批准**（作者 2026-12-19：「没核实的去核实呀。。没问题就出实施计划」；核实结果为套件现有柜子 mod 不受影响，见 §3）。关掉、卸载或 mod 失效后读档会掉东西并可能被盖作弊印这一后果，作者知情。
> 复核：v1 由一个独立子代理以「要排实施计划的工程师」视角复核过一轮。§3 抽查 4 处错误已更正：`AddItem` 长重载是 21 个参数（原写 22）；创建物品还有 `OnSyncItem` 一条路（原写「都经过 AddItem」）；读档掉落之后还有官方判罚和作弊证据（原写不完整）；`ItemManager.StartBattle` 之前已有物品被创建（原写「必然先于任何物品创建」）。标了「复核子代理」的条目是它查出的，我只核了其中的调用点归属。
> 关联决策：ADR-0001 占格从物品表改，进档前写、创建前兜底，全表无例外（`docs/adr/0001-flatten-item-table-at-battle-start.md`）。
> 标注口径：**【作者要求】** = 作者原话或直接指示；**【实现裁定】** = 助手定的，作者可以改。

## 1. 意图

有玩家觉得物品全部 1×1 好看、省空间。【作者要求，2026-12-19 原话：「没有为什么就是有需求，总有用户觉得1x1好看，省空间，没有其他目的」】

本 mod 让所有物品在所有放东西的格子里都只占 1×1。只动占格这一件事。

## 2. 目标 / 非目标 / 反目标

**目标**

- 所有物品占格 1×1。背包、柜子、冰箱、货架、交易等所有格子一律生效。【作者要求：所有物品】
- 老存档直接受益：已有物品下次读档后变 1 格，不需要逐件处理。
- 开着 mod 存档再读档，物品原位放回，不掉东西。【作者关注点，2026-12-19 追问】
- 只有一个总开关，关掉后回到官方占格。【实现裁定】
- 没有逐帧、没有轮询。【作者关注点，原话：「每一帧算一次？？这样游戏还不卡死」】

**非目标**

- 不改堆叠上限、负重、重量、价格、图标。堆叠是另一件事（StackLimit999，禁发）。
- 不改背包、柜子自己的格数。
- 不做例外清单（按类别或 ID 排除某些物品）。
- 不做游戏中途拨开关立即生效：改开关后下次进档生效。
- 不追着改已经在内存里的物品。

**反目标**

- 不写物品实例（`Data_Item`），不写存档。套件红线，零例外（`suite/ModShared/README.md` 第 51 行）。
- 不因本 mod 丢物品。
- 不做逐帧或定时轮询。

## 3. 游戏机制取证（事实，结论长期有效）

| 事实 | 出处 |
|---|---|
| 物品占格写在物品表：`Config_Item.Size`，`List<int>`，[0] 宽、[1] 高，字段偏移 0x78 | dump.cs:53976 |
| **表规模**（2026-12-05 快照）：4346 行，每行 Size 都是 2 个元素、没有 0。3550 行是 2×2，415 行本来就是 1×1，其余是 1×2、3×2、2×1、3×3 等；最大 12×9（整只全羊 2322、半扇猪肋排 2319） | `tables/Config_Item.json` |
| 每件物品实例身上另有一份尺寸 `ItemData.ItemSize`（Vector2Int，偏移 0x4C） | dump.cs:572896 |
| **尺寸只在创建物品时从表里抄一次**。`ItemManager.AddItem(long …)`（0x3425EA0，21 个参数）的新建分支：0x3426584 读 `[cfg+78h]`，`List<int>.get_Item(0)`、`get_Item(1)`，0x34265D7 写 `[item+4Ch]`。之后 `ItemManager` 里没有事后改尺寸或旋转的方法 | 反汇编 |
| **创建物品有两个函数，都现读表**。一个是 `AddItem(long …)`，22 个调用点，含读档 `LoadItemsFromSave`（4 处）、`TryAddItemToBag`、`SplitItem`、`PlaceCutOutput`、腐烂 `CheckAndProcessRot`、各种托盘恢复；短重载 `AddItem(…)`（0x3425C20，8 个参数）内部也调它。另一个是私有的 `ItemManager.OnSyncItem`（0x344ED20，响应 3032 同步通知），不经 `AddItem`，在 0x344EEB5–0x344EF06 自己把 `[cfg+78h]` 抄进 `[item+4Ch]` | 调用点扫描；复核子代理 |
| **存档不存尺寸**。`ItemSave` 的字段：ItemConfigId、ItemCount、BagPos、StartTime、TimeLeft、UseTimes、TimeScale、OriginalTimeLeft、InstanceVD、InstanceEffectEnd、MaxUseTimes、InstanceBurnValue、Polluted、IsMapPreset、NoPackage、InstanceWeight、AnimalState、Soaked、Locked | dump.cs:99298 |
| **读档链**：`BattleLogicWorld.StartBattle` → `ItemManager.StartBattle(GameSaveData)`（0x345F560，全游戏唯一调用点 0x31AAE21）→ `LoadItemsFromSave`（0x34469E0，唯一调用点 0x345F787）→ `AddItem(long …)` | 调用点扫描 |
| **进档之前已经有物品被创建**。地面物品由 `DropItemManager.Initialize` 调 `AddItem(long …)`（调用点 0x3327FD5）创建，发生在 `BattleLogicWorld.Initialize`（调用点 0x31A394A），早于 `BattleLogicWorld.StartBattle`；新开局且存档家具列表为空时走 `LoadFurnitureFromGuidance`（0x30D9D60），里面有 4 处调 `AddItem` | 调用点扫描；复核子代理 |
| **读档不重新排版**。`TryLayoutForHub`（0x3465040）只被 `SortContainerForHub`（整理）调用，共 2 个调用点，读档不调。物品按存档里的 `BagPos` 放回 | 调用点扫描 |
| **读占格的地方都是现读表**。放得下判断 `CanBagAcceptNewItem`（0x342A500）：0x342A5C5 调 `Get_Config_Item`，随后读 `[cfg+78h]`。补给站排位 `AidPlatformManager.ItemSize`（0x3167360）同样 | 反汇编 |
| **读取是内联的**。`Config_Item.get_Size`（0x7F8680）全游戏只有 8 个直接调用点，按地址归属都落在类库代码段；上面几处逻辑代码都是直接读 `[cfg+78h]`。实例尺寸的 getter `ItemData.get_ItemSize`（0x3473E50）调用点为 0 | 调用点扫描 |
| **取行函数很热**：`ConfigManager.Get_Config_Item`（0x3FB0280）有 984 个调用点 | 调用点扫描 |
| **界面不读物品表的占格**。webui 镜像（`webui-bag.js`、`webui-core.js`、`webui-rackrows.js`、`webui-grounddock.js`、`UI/BackpackUI/BackpackUI.html`）里检索不到对 `Size` 的读取。物品格子的宽高取逻辑层随物品下发的 `w`、`h`（`webui-bag.js:211-212` 的 `mapItem`），位置取 `x`、`y`（278-279 行）。下发动作 `Ac_Item_AddOrNotify` 带 `ItemSize` 字段 | webui 镜像；dump.cs:192432 |
| **官方 mod 接口没有改占格的入口**。`ModItemPatchPlan` 只有 Price、Weight、ShelfLifeDays、Stats、buff；`ModSetItemStackLimit` 只管堆叠 | dump.cs:141021 |
| **读档时位置不合法，官方有处理**。`AddItem` 新建分支调 `SetBagPosSafe`（0x3426658）校验位置，返回 false 就调 `DropItemManager.TryDropOverflowItemData`（0x3426696），并记一条读档修复样本。CabinetEverywhere 柜子缩高实测：物品掉在物主脚下，保鲜保留。掉落失败时（没有 `DropItemManager` 或找不到落点），物品仍带着未校验的位置进包，计入 `Unplaced`。`TryDropOverflowItemData` 全游戏 3 个调用点：`AddItem` 1 处、`OnSyncItem` 2 处 | 反汇编；`CabinetEverywhere/docs/superpowers/specs/2026-11-07-bag-height-design.md`；调用点扫描；复核子代理 |
| **读档修复带判罚和作弊证据**。读档结束 `EndLoadRepairLog`（0x34360C0）逐个受影响的容器调 `JudgeLoadRepair`（0x3446930，调用点 0x3436AE9）判 Normal / Suspect / Tampered / TamperedLive，随后调 `StampBagGridCheatEvidence`（0x345F270，调用点 0x34370E7）。判罚规则（`JudgeLoadRepair` 全部分支已反汇编）：包尺寸不在白名单（`BagSizeLegal` 为假）→ TamperedLive；「放不下的物品按恢复后的尺寸摆下去需要的范围」（样本的 `MaxNeed` = 各物品「原位置 + 恢复后尺寸」的最大值）超过 `GetMaxBagGridBounds()` → Tampered；有物品没能归位（`Unplaced > 0`）或有越界且不属于「预期内」的修复 → Suspect；其余 Normal。`StampBagGridCheatEvidence` 每次读档对 Tampered、TamperedLive 各至多调一次 `CheatEvidenceMarker.Report`（0x345F511，类型分别是 BagPosTampered=8、BagSizeIllegal=16）。`Report` 的下游：Aptabase 埋点事件 `cheat_evidence`、Sentry 遥测、置 `Detected` 标志、`WebUILayer.SyncCheatMark` 给界面推 `__CHEAT_MARK__`，界面左下角出现一块暗色径向渐变印记（`Root.html` 的 `#cheat-mark`）。`CheatEvidenceMarker.Has`、`get_Detected` 的调用点为 0，没查到更远的后果（成就、云存档等）；Suspect 及以下只进日志和 Sentry（`ReportLoadRepairSummary`），玩家无感。没有读档修复就不会走到判罚。`CheatEvidenceMarker` 这个类型出现在 12-17 那次游戏更新的 diff 里 | 反汇编；调用点扫描；webui 镜像；`stringliteral.json`；`gamekb/2026-12-17_27442676/diff_from_2026-12-05.md` |
| **套件里改柜子尺寸的 mod 不受这套判罚影响**（静态核实，未实机）。两个判罚条件都到不了：① 白名单 `_bagSizeSet` 和最大包格都由 `BuildBagSizeIndex`（0x3F91060）在首次用到时按**当时的** `Config_Bag` 表现建，CabinetEverywhere 每次改写后都置空缓存（`RailUi.cs:342`、`:476` 调 `BagTable.InvalidateBagSizeIndex`），所以改过的尺寸都在白名单里；② Tampered 要求超过 20×100（包表 87 行的最大值），而 mod 的上限是宽 ≤ 20、高 ≤ 100（`RailUi.cs:113-117`），物品尺寸又是原版，合法摆放永远到不了 20×100 之外——关掉 mod 后读档也只到 Suspect。本 mod 之所以会中，是因为物品尺寸会从 1×1 长回原尺寸，而位置是按 1×1 存的 | 反汇编；`tables/Config_Bag.json`；`CabinetEverywhere/…/RailUi.cs` |
| `ConfigManager` 的 DLC 例程 `EnsureDlcCache`（0x3F94D60）只写 DLC 索引字段（+0x530、+0x558），反汇编未见它写物品表字典（+0x278） | 反汇编 |
| 表的入口：`ConfigManager._Config_Item_Dict`、`Get_Config_Item_All()`、`Get_Config_Item(int)`；取 `ConfigManager` 实例用 `BagTable.Cm()` | dump.cs:70717 起；`suite/ModShared/BagTableRw.cs` |
| **兄弟 mod 是直接写字典加物品行的**（`RedAlertTowers/NuclearReactor.cs:102` 写 `cm._Config_Item_Dict`），不经 `ModPutItem`；红警塔包裹故意设成 3×3（`PrismTower.cs:200`） | 源码 |
| 先例：`ItemManager.StartBattle` 前缀抢在读档物品加载前写表，CabinetEverywhere 的 `SizeGuardHook` 在役（写的是柜子表） | `CabinetEverywhere/SurvivalLog.CabinetEverywhere/SizeGuardHook.cs` |
| 柜子表在读档流程中会被洗回原生，而且是读档后异步发生。物品表有没有同样的事，静态查不出，要实机确认（§7 用例 13） | `SizeGuardHook.cs` 头注；`CabinetEverywhere/…/RailUi.cs:444-446, 545` |
| StackLimit999 当年出事的那次启动扫描发生在进档之前：日志实测 t=7.1s、存档加载前，逐行调 getter | `suite/SurvivalLog.StackLimit999/StackPatches.cs:131-135` |

## 4. 方案取舍

所有取舍记在一份决策记录里：ADR-0001 占格从物品表改，进档前写、创建前兜底，全表无例外（`docs/adr/0001-flatten-item-table-at-battle-start.md`）。

## 5. 设计

### 5.1 配置项（cfg `com.local.survivallog.itemonecell.cfg`）【实现裁定】

| 键 | 类型 / 默认 | 说明 |
|---|---|---|
| `General:Enabled` | bool / `true` | 总开关，ModCenter 启停位。改了以后下次进档生效。 |

### 5.2 压平与还原（纯规则）

压平一行：

```
size = row.Size
size 为 null 或元素数 < 2   → 跳过；全表时汇总记一行自证（逐行兜底时不记，免得每次创建都刷）
(w, h) = (size[0], size[1])
(w, h) == (1, 1)            → 不动
否则：
    原值表里没有这个 ID     → 记下 (w, h)
    size[0] = 1, size[1] = 1
```

- 原值表是进程内的 `Dictionary<int, (int w, int h)>`。「第一次见到的非 1×1 值」就是原值。
- 本来就是 1×1 的行不记、不动，所以关掉后它们也还是 1×1。
- 幂等：重复压平不累加，也不覆盖已记下的原值。
- 「全表」= 遍历物品表，对每一行执行上面的规则。

还原：

```
原值表每个 (ID → w, h)：行还在就写回
清空原值表
```

### 5.3 两个钩子（都是 Harmony prefix，都只写物品表）

**开关状态在 `Load()` 时按 cfg 初始化**，存成 `_active`；进档前缀里再读一次。这样进档之前创建的物品（§3 的地面物品）也归钩 2 管。一次进档全程一个口径，拨开关不会让同一局里新物品 1×1、旧物品 2×2。【实现裁定】

**钩 1（主）：`ItemManager.StartBattle(GameSaveData)` prefix**

- 重读 `Enabled`，更新 `_active`。
- `_active` 为真：全表压平。
- `_active` 为假：原值表不空就还原（上一局开着、这一局关了的情况）。
- 计时，结果写自证文件（5.6）。

**钩 2（兜底）：`ItemManager.AddItem(long …)`（21 个参数的重载）prefix**

- `_active` 为假直接返回。
- 取 `itemConfigId` 那一行，经 `ItemSizeTable.FindRow`（自带 try/catch）。已是 1×1 就返回，什么都不写。
- 不是 1×1：先压平这一行。并且距上一次全表超过 5 秒的话，顺带做一次全表。【实现裁定】
- 顺序是「先这一行、后全表」：全表万一抛异常，这一行也已经压平，物品照样按 1×1 创建；全表的时间戳照样前进，5 秒内不会每创建一件就重试一次失败的全表。
- 必须是 prefix：要赶在官方代码读 `[cfg+78h]` 之前。
- `ItemManager` 里 `AddItem` 有两个重载，挂的时候按参数个数选 21 个参数的那个。短重载内部会调到长重载，不用另挂。

钩 2 管三件事：

1. 进档之前就被创建的物品（地面物品、新开局的引导家具物品）。它们创建时表还没压平，钩 2 在第一次创建时就把全表做了。
2. 别的 mod 在钩 1 之后才加进表的物品行。兄弟 mod 直接写字典（§3），没有登记动作可挂，所以挂在「创建物品」这个必经之处。
3. 物品表万一在进档后被洗回原值（未证实）。下一次创建物品时全表自愈，而不是只修一行，因为「放不放得下」这类判断读的是整张表。

两个钩子都包 try/catch：出错只告警一次，不往外抛。钩子挂不上 = mod 不生效，官方占格原样。

mod 不碰其他任何游戏方法；不写 `ItemData`，不注入类，不建 MonoBehaviour，没有 ticker。

**已知缺口**：经 `OnSyncItem`（§3）创建的物品不经过钩 2。全表在钩 1 做过之后它读到的就是 1×1；只有「钩 1 之后别的 mod 才加的行、又恰好走这条路创建」会漏，下次进档才压平。它是私有方法，按「只挂公开方法」的约束不挂。

### 5.4 生效时机与边界

| 场景 | 行为 |
|---|---|
| 读档 / 新开档 | 进档前的地面物品由钩 2 在第一次创建时压平；进档时钩 1 全表压平；读档物品按 1×1 创建 |
| **开着 mod 存档，再读档** | 物品按存档里的位置原位放回，尺寸重算仍是 1×1。位置合法，不触发读档修复，不掉东西，不判罚 |
| 游戏中途别的 mod 加进新物品行 | 这个物品第一次被创建前，那一行被压平（经 `OnSyncItem` 创建的除外，见 5.3） |
| 老存档第一次读档 | 物品原地变小，空出的格子留着，点「整理」后紧凑排列。位置只会变宽松，不会越界或重叠，没有物品会被掉落 |
| 进档后物品表被洗回原值（未证实） | 下一次创建物品时钩 2 全表重压。在那之前，还没被创建过的物品在「放不放得下」预检里按官方尺寸算 |
| 拨开关（开→关或关→开） | 这一局不变，下次进档按新值生效 |
| 改开关后的第一次进档 | 进档前创建的地面物品按旧开关的尺寸创建（它们早于钩 1），之后创建的物品按新值。不掉东西，第二次进档起完全一致 |
| 上一局开着、这一局关着进档 | 表还原成官方值。按 1×1 摆放的物品恢复官方尺寸后互相重叠或越界，触发官方读档修复：先试着重新归位，放不下的掉在物主脚下；受影响的容器被官方判罚，需要的范围超过最大包格（20×100）的会上报作弊证据，界面左下角出现暗色印记。容易中的两种摆法：100 行的包里最后一行的物品；很宽的大件（整只全羊 12 宽、鹿腿 10 宽）摆在 12 宽柜子的右侧。塞满的背包里原本 2×2 的物品，大约只有四分之一放得回去。物品不丢，但会散落在地上 |
| 删 dll 后读档 | 同上一行（mod 没加载，等同于关着） |
| 游戏更新后钩子挂不上 | 同上一行。等同于 mod 没生效 |
| 存档 | 存档里没有尺寸字段，本 mod 不改变存档的结构 |

**作者已知情并接受（2026-12-19）**：关掉、卸载、失效这三种情况会掉东西，还可能被盖作弊印。在「不写 `Data_Item`」的前提下没有找到能避免的办法，只能在说明里提前告知玩家：关闭或卸载前，先把背包和柜子清出大量空位。

### 5.5 玩家看到的

- 所有物品在背包、柜子、冰箱、货架上都是 1 格，用的是 1×1 物品的小图标。
- 原来默认 2×2 的物品，同样的背包能多放下大约 4 倍的件数。
- 补给站、畜舍蛋格这类系统内部的格子也按 1×1 算，相当于容量变大。

### 5.6 日志与自证

- 启动：一行，两个钩子的挂载结果。
- 每次进档：压平了多少行、全表遍历耗时（毫秒）。第一次另外列出几个变化最大的物品（如 整只全羊 12×9 → 1×1）。
- 钩 2 每压平一行记一行；钩 2 触发的全表单独记一行，标明是自愈。这一行在用例 13 里用来判断物品表有没有被洗回原值。
- 不逐次记「检查过」。
- 自证文件 `BepInEx\ItemOneCell_trace.txt`。套件硬规则 9：日志强杀不落盘，验证看自证文件。
- 前缀 `[ItemOneCell]`，与套件其他 mod 一致。

### 5.7 工程结构与身份

身份【实现裁定，作者可改】：仓名和 mod 标识 `ItemOneCell`，GUID `com.local.survivallog.itemonecell`，显示名「物品一格」，工程目录 `SurvivalLog.ItemOneCell\`。

版本号由作者在 csproj 的 `<Version>` 里定（套件硬规则 1）。首次提交先放占位号，作者定号时另起提交改。

```
ItemOneCell/                         本仓
  .gitignore  LICENSE                照兄弟仓
  README.md  ReleaseREADME.md
  release.ps1                        单发流水线，照兄弟仓模板
  ModShared/                         共享源码镜像
  SurvivalLog.ItemOneCell/
    SurvivalLog.ItemOneCell.csproj   引用照 DyeSpeed（含 0Harmony）
    ItemOneCellPlugin.cs             入口：GUID、General:Enabled、_active、挂两个钩子、WelcomeTip.Install(Log)
    ItemSizeTable.cs                 压平 / 还原 / 原值表
    ItemOneCellHooks.cs              两个 Harmony prefix
    modcenter.json                   ModCenter 清单（mcSpec 3）
    DESIGN.md  CHANGELOG.md  VERIFY.md（装机验证清单，作者执行）
  docs/
    superpowers/specs/2026-12-19-itemonecell-design.md
    adr/0001-flatten-item-table-at-battle-start.md
```

- 骨架照 `DyeSpeed`：`BasePlugin`、`[BepInPlugin(Guid, Name, Version)]`、`Harmony` 实例用 GUID 当标识。
- `Load()` 末尾一行 `SurvivalLog.ModShared.WelcomeTip.Install(Log);`，csproj 链入 `..\ModShared\WelcomeTip.cs`。套件发版强制校验项（suite `docs/00` 规则 4）。
- 两个钩子在 `Enabled=false` 时照样挂上，只是前缀里直接走还原或返回。这样拨开关后下次进档就生效，不用重启游戏。
- 单个 .cs 都远在 500 行上限内。

### 5.8 ModCenter 清单（mcSpec 3）

- 文件 UTF-8 无 BOM，csproj 里作为内嵌资源。
- 顶层只写 `mcSpec` / `display` / `summary` / `usage` / `groups`。
- `groups` 写空数组（TrapPickup、PreDisasterLoot、CraftQueue 同款），面板上只有启停开关。
- `usage` 写清四件事：所有物品 1×1；改开关后重新读档生效；关闭或卸载前先把背包和柜子清出大量空位，否则读档时会有物品掉到地上，大容器还可能被官方盖作弊印；不写存档。
- 格式以 `survivallog-skills/survivallog-manifest/SKILL.md` 和 suite `docs/modcenter-integration-guide.md` §十为准。

### 5.9 套件登记（改的是 suite 中枢仓）

单 mod 可以独立构建和实机验证；套件登记在实机验证通过后做。例外是 `tools/gamekb/moddeps.json`：它是挂钩点的登记表，实现挂钩时就登记（DyeSpeed 同款），这样依赖核对能覆盖本 mod。以 `DyeSpeed` 为样本在 suite 仓全局检索，逐处补 `ItemOneCell`。已知登记点：

| 文件 | 要补的内容 |
|---|---|
| `tools/gamekb/moddeps.json` | `ItemOneCell` 条目。`harmony` 两项：`GameCore.HotUpdate.Battle.Logic.ItemManager` / `StartBattle` / 1 参；同类型 / `AddItem` / 21 参。`configFields` 两项：`_Config_Item_Dict`（`Config_Item`：`Size`、`ID`）、`Get_Config_Item`（`Config_Item`：`Size`）。`nativeSigs` 留空 |
| `tools/get_mod_versions.ps1` | `Get-SuiteModList` 加 `'ItemOneCell'`。`push_modshared.ps1`、`publish.ps1`、安装器都从这份名单取 mod |
| `installer/installer.iss` | 四处：`#define VerItemOneCell "x.y.z"`、`[Components]` 组件项、`[InstallDelete]` 卸载清理、`[Files]` 的 dll 和 README（→ `MOD说明`）。cfg 不预置 |
| `tools/install_notes.tpl.txt`、`README.md`、`CHANGELOG.md`、`version.json`、`docs/00-目录说明.md` | 清单和说明文字 |

登记时要作者定的两件事：正式版本号；进不进安装器的「推荐安装」默认勾选。

这些改动要走套件线发版（`tools\publish.ps1`），单 mod 线带不出去。新建 GitHub 远端仓、推送、上架 N 网都由作者本人触发。

## 6. 约束

- 套件硬规则：不写存档、不写 `Data_Item`；`.ps1` 只用 ASCII；构建判退出码，不用管道接 `tail`；改挂钩点必须同步 `moddeps.json`；版本号作者定。
- 作者正在玩游戏时不部署 dll、不杀进程（套件硬规则 3）。
- 只挂两个公开方法，不用反射找私有成员。`_Config_Item_Dict` 是 interop 暴露的字段，兄弟 mod 已在用。
- 本 mod 没有需要每帧跑的东西：不注入类、不建 MonoBehaviour、不做轮询。
- 单个 .cs 不超过 500 行。

## 7. 验证

**结果**：待实机。

**构建与静态核对**

1. `sdk\dotnet\dotnet.exe build SurvivalLog.ItemOneCell\SurvivalLog.ItemOneCell.csproj -c Release > build.log 2>&1; echo $?` 输出 0。
2. 进 suite 名单后：`node suite/tools/gamekb/modcompat_check.js gamekb/<版本目录>` 里 `ItemOneCell` 没有红灯。

**实机**

- 前置：一个物品多、背包和柜子比较满的老存档；里面有原本 2×2 的普通物品，最好有大件（整只全羊这类）。
- 执行：代理只在游戏没运行时部署 dll。实机操作由作者做，代理按自证文件和作者的反馈核对。

用例：

1. 老存档读档：背包、柜子、冰箱里原本 2×2 的物品都是 1 格，大件也是 1 格。物品数量和读档前一致。
2. 自证文件里有压平行数和耗时，耗时在几十毫秒以内。
3. 新捡、新做的物品是 1 格。背包只剩 1 个空格时，能捡起原本 2×2 的物品。
4. 点「整理」：物品紧凑排列，没有重叠，没有丢件。
5. 上下楼梯、家人寻路正常（StackLimit999 当年就坏在这里）。
6. 交易、烹饪、切肉、畜舍、补给站各走一遍，没有异常。
7. 货架、机器人、工作台页正常。
8. 序章、灾前章节各进一次档，确认都生效。新开一局也生效：地上的物品拖进背包是 1 格。
9. 与红警塔一起开：光棱塔包裹是 1 格。
10. 开着 mod，背包柜子塞满 → 存档 → 读档：物品原位放回，一件不掉，屏幕没有作弊印。
11. 整理塞满背包 → 关开关 → 读档：物品恢复官方占格；放不下的被官方读档修复处理。记下实际表现：掉地上的数量、有没有丢件、屏幕有没有出全屏作弊印、日志里有没有判罚记录。
12. 删 dll → 读档：同用例 11。
13. 进档后过 30 秒以上，再捡东西、开货架页、开温室和畜舍面板：都按 1×1 计算。看自证文件里进档之后有没有出现钩 2 的「自愈」行：有，说明物品表被洗回原值过，需要评估是否在洗回完成点再加一个钩子；没有，就保持两个钩子。
14. 日志出现 5.6 的自证行，没有异常告警。

## 8. 留给 builder 的事

- 三个 .cs 的具体写法。遍历物品表用 `_Config_Item_Dict` 还是 `Get_Config_Item_All()`，哪个顺手用哪个。
- 补丁用特性声明还是手动挂载都可以。
- 钩 2 的「距上一次全表超过 5 秒」用一个时间戳实现。
- `modcenter.json` 的 `summary` 和 `usage` 文案；`README.md`、`ReleaseREADME.md`、`CHANGELOG.md` 文案；`release.ps1` 从兄弟仓复制后改名。
- 测试：按作者的全局约定，没有要求就不写测试，验证以 §7 为准。
- 实机 14 条跑完后，把结果和任何偏差回写到本文档和 `SurvivalLog.ItemOneCell\DESIGN.md`。

## 附录：作者要求与实现裁定清单

| 项 | 来源 |
|---|---|
| 新增一个 mod，所有物品一格显示 | 作者要求 |
| 面向觉得 1×1 好看、省空间的玩家，没有其他目的 | 作者要求（2026-12-19） |
| 不能每次开背包都算，更不能每帧算 | 作者要求（2026-12-19） |
| 关心开着 mod 读档会不会掉东西 | 作者要求（2026-12-19） |
| ADR 不要拆成多份 | 作者要求（2026-12-19） |
| 出 spec 设计与 ADR | 作者要求（2026-12-19） |
| 改物品表，不逐件改物品实例 | 实现裁定（对话中展示过，作者未反对） |
| 进档前全表压平，创建物品前兜底，不轮询不逐帧 | 实现裁定 |
| 开关状态在 `Load()` 时初始化；钩 2 发现行不是 1×1 时顺带全表 | 实现裁定（复核后新增） |
| 全表无例外，含红警塔 3×3 包裹、家具包裹 | 实现裁定（对话中展示过） |
| 只有一个总开关，改了下次进档生效 | 实现裁定 |
| 关掉后下次进档还原，接受官方读档修复的后果（掉落、可能盖作弊印） | 作者要求（2026-12-19「没问题就出实施计划」，核实后接受） |
| 套件现有的柜子 mod 不受官方判罚影响 | 核实结论（2026-12-19，静态） |
| 名字 `ItemOneCell`、显示名「物品一格」、GUID | 实现裁定 |
| 两个钩子在关着时也挂上 | 实现裁定 |
| 不挂私有的 `OnSyncItem`，接受这个缺口 | 实现裁定（复核后新增） |
| 套件登记放在实机验证通过之后 | 实现裁定（照 DyeSpeed） |
