# SurvivalLog.ItemOneCell 设计文档

> 物品一格：所有物品在所有格子里只占 1×1，只有一个总开关，改开关后下次进档生效。
> 决策记录与全部实证依据见 `docs/superpowers/specs/2026-12-19-itemonecell-design.md` 和 `docs/adr/`（唯一来源，冲突以 spec 为准）。
> 本文档随源码存放；每次迭代改动必须同步更新。

## 1. 功能定位

把所有物品的占格改成 1×1（原版多数物品默认 2×2，最大 12×9）。只改占格这一件事：不改堆叠、负重、重量、图标。面向觉得 1×1 好看、省空间的玩家。

## 2. 实现原理（原生机制实证，gamekb `2026-12-19_27500070`；表数据取 `2026-12-05_27111138`）

| 事实 | 出处 |
|---|---|
| 占格写在物品表 `Config_Item.Size`（`List<int>`，[0] 宽 [1] 高，偏移 0x78）。4346 行里 3550 行是 2×2，415 行本来就是 1×1 | dump.cs:53976；`tables/Config_Item.json` |
| 实例尺寸只在创建时抄一次：`ItemManager.AddItem(long …)`（0x3425EA0）新建分支读 `[cfg+78h]`，写 `[item+4Ch]`（0x3426584–0x34265D7）。另一条创建路径是私有的 `OnSyncItem`（0x344ED20），也现读表 | 反汇编；调用点扫描 |
| 存档不存尺寸（`ItemSave` 无尺寸字段），读档时现抄；读档不重新排版（`TryLayoutForHub` 只被整理调用） | dump.cs:99298；调用点扫描 |
| 读档链：`BattleLogicWorld.StartBattle` → `ItemManager.StartBattle(GameSaveData)`（0x345F560，唯一调用点）→ `LoadItemsFromSave`（0x34469E0，唯一调用点）→ `AddItem` | 调用点扫描 |
| 进档之前已有物品被创建（地面物品：`DropItemManager.Initialize` 在 0x3327FD5 调 `AddItem`） | 调用点扫描 |
| 判断放不放得下（`CanBagAcceptNewItem` 0x342A500）等处都现读 `[cfg+78h]`；对 `Size` 的读取是内联的，`get_Size` 只有 8 个直接调用点 | 反汇编；调用点扫描 |
| 界面不读物品表：格子宽高用逻辑层随物品下发的 `w`、`h`（`webui-bag.js:211-212`） | webui 镜像 |
| 官方读档修复带判罚：位置不合法先重新归位，放不下的掉在物主脚下；需要的范围超过 20×100 或包尺寸不合法会上报 `CheatEvidenceMarker`（界面左下角暗色印记 + 遥测） | `AddItem` 0x3426658 / 0x3426696；`JudgeLoadRepair` 0x3446930；`StampBagGridCheatEvidence` 0x345F270 |
| 兄弟 mod 直接写 `_Config_Item_Dict` 加物品行，不经 `ModPutItem` | `RedAlertTowers/…/NuclearReactor.cs:102` |

**做法**：只改物品表，不写物品实例（ADR）。两个 Harmony prefix：

| 钩子 | 时机 | 做什么 |
|---|---|---|
| 钩 1（主）`ItemManager.StartBattle(GameSaveData)` | 每次进档一次 | 重读开关；开着 → 全表压平；关着且有本进程改过的行 → 还原 |
| 钩 2（兜底）`ItemManager.AddItem(long …)`（参数最多的重载） | 每次创建物品前 | 那一行不是 1×1 就压平；距上次全表超过 5 秒则顺带全表（自愈） |

开关状态 `Active` 在 `Load()` 时按 cfg 初始化，钩 1 每次进档重读；一次进档全程一个口径。两个钩子在开关关着时也挂上。

**压平规则**（`ItemSizeTable.FlattenRow`）：`Size` 为 null 或不足 2 个元素 → 跳过；已是 (1,1) → 不动；否则把第一次见到的值记为原值，再写成 (1,1)。**还原**（`RestoreAll`）：原值表里的行还在就写回，然后清空原值表。

**为什么不用轮询**：进档前的时点是确定的（`StartBattle` 前缀必然先于读档物品的创建），逐帧和定时轮询都是白跑；进档前的地面物品和进档后别的 mod 加的行由钩 2 兜住。

## 3. 代码结构

| 文件 | 职责 |
|---|---|
| `ItemOneCellPlugin.cs` | 入口：GUID、`General:Enabled`、`Active`、挂钩、防盗署名气泡 |
| `ItemSizeTable.cs` | 压平 / 还原 / 原值表 / 节流时间戳 / 自证文件 |
| `ItemOneCellHooks.cs` | 两个 Harmony prefix、挂载自检 |
| `ModShared\WelcomeTip.cs` | 共享源码（编译进本 dll）：进档欢迎气泡 |

## 4. 配置项（com.local.survivallog.itemonecell.cfg）

| 键 | 默认 | 说明 |
|---|---|---|
| General.Enabled | true | 总开关（ModCenter 启停位）：关闭 = 物品恢复官方占格，下次进档生效 |

## 5. 已知边界

- 改开关要下次进档才生效；已在内存里的物品不追着改。
- 改开关后的第一次进档：进档前创建的地面物品按旧开关的尺寸创建（它们早于钩 1），之后创建的物品按新值。不掉东西，第二次进档起完全一致。
- 关闭、卸载，或游戏更新后钩子挂不上时读档：物品恢复官方占格，按 1×1 摆好的位置会重叠或越界，官方读档修复把放不下的掉在物主脚下；需要的范围超过 20×100 的容器会被上报作弊证据（界面左下角暗色印记 + 遥测）。容易中的摆法：100 行的包里最后一行的物品；整只全羊这类很宽的大件摆在柜子右侧。使用说明里已提醒玩家关闭前清出空位。
- 经 `OnSyncItem` 创建的物品不经过钩 2：只有「进档后别的 mod 才加的行、又恰好走这条路创建」会漏，下次进档才压平。
- 物品表会不会在进档后被官方洗回原值，静态查不出，待实机（VERIFY 第 13 条）。钩 2 在下一次创建物品时会全表自愈；在那之前，还没被创建过的物品在「放不放得下」预检里按官方尺寸算。
- 两个钩子都没挂上：启动日志一行 Error，本会话按官方占格。
- 自证文件 `BepInEx\ItemOneCell_trace.txt`：每次进档记一行「扫描 / 压平 / 耗时」，首次另记面积最大的 5 件；钩 2 每压平一行记一行（`[兜底]`），触发自愈记 `[自愈]`；全表遇到 `Size` 为空或不足 2 个元素的行时跳过，并汇总记一行「坏行跳过」。

## 6. 迭代维护清单（改本 mod 时同步更新）

- 改挂钩点或表字段 → 同步 `suite/tools/gamekb/moddeps.json` 的 `ItemOneCell` 条目，以及本文 §2、§3。
- 改压平规则或配置项 → 本文 §2、§4，并同步 spec §5。
- 游戏更新后：`node suite/tools/gamekb/modcompat_check.js gamekb/<版本>`，看本 mod 有没有红灯；重点复核 `AddItem` 新建分支仍然从 `[cfg+78h]` 抄尺寸。
- 每次发版在本目录 CHANGELOG.md 补一节。
- 实机校准点有结论后，写进本文 §5 和 VERIFY.md。

## 7. 防盗署名气泡（套件统一）

- `Load()` 末尾调用 `SurvivalLog.ModShared.WelcomeTip.Install(Log)`（共享源 `ModShared/WelcomeTip.cs`，csproj 已链入）。
- 行为：进档后主角头顶显示欢迎文字（约 3 秒）。每次进档一次，回主菜单再进再弹。
- 靠 `GameObject.Find("SurvivalLog.WelcomeTip")` 去重：装多个套件 mod 只弹一条。无 cfg 开关（防盗署名为内置行为）。
- 文案单源 `WelcomeTip.Text`（作者 Night · 抖音号 166660371）；改文案后全部套件 mod 需重编。
