# 物品一格 ItemOneCell（Survival Log MOD）

> 作者 Night · 抖音 166660371 · 免费分享 · 不改存档 / 不改游戏文件
> 版本以本仓 csproj 为准；适配游戏版本以仓库兼容说明为准。

## 一、这是干什么的

游戏里多数物品默认占 2×2 共 4 格，大件更大（整只全羊要占 12×9）。本 mod 让所有物品都只占 1 格。

## 二、功能清单

- 所有物品占格变成 1×1：背包、柜子、冰箱、货架里一律生效
- 原来默认 2×2 的物品，同样的背包能多放下大约 4 倍的件数
- 进档后物品全部变成 1 格，用的是小图标

## 三、安全与还原

- 不改存档 / 不改游戏文件
- 工作方式：只把物品表里的「宽、高」两个数改成 1。物品怎么创建、怎么摆放都是游戏原有流程，本 mod 不碰任何一件物品
- 存档里不记物品尺寸，所以删掉 dll 再读档，物品就回到原来的占格

## 四、安装与卸载

**前置**：Steam 正版《生存日志》（AppID 4164790）+ BepInEx 6（IL2CPP）注入链（套件基座）。
- 把 `SurvivalLog.ItemOneCell.dll` 放进 `<游戏目录>\BepInEx\plugins\`，重启游戏。

**卸载前必看**：卸载、关闭，或游戏更新后本 mod 暂时失效时，物品会恢复原来的占格。按 1 格摆满的背包和柜子会放不下，多出来的物品会掉在地上，大柜子还可能被游戏标上作弊印记。**要卸载或关闭，先进游戏把背包和柜子清出大量空位，再删 dll。**

游戏更新后失效属正常，等适配新版即可；失效期间读档同样会出现上面说的情况（物品掉在地上，大柜子可能被标作弊印记）。本 mod 不改任何游戏文件。

## 五、配置说明

配置文件：`BepInEx\config\com.local.survivallog.itemonecell.cfg`，首次启动游戏时自动生成。也可以在「MOD 管理中心」的「物品一格」页改。用记事本可改。

| 节.键 | 默认 | 说明（人话） |
|---|---|---|
| General.Enabled | true | 总开关（关闭 = 物品恢复官方占格，重新读档后生效）。 |

## 六、English

**Item One Cell** — Every item takes up just one slot: the default 2×2 footprint and all the oversized items become 1×1.

**Features**
- All items occupy a single cell in every container: backpack, cabinets, fridge, racks
- Items that used to be 2×2: roughly four times as many fit in the same backpack
- Items switch to the small icon

**Requirements / Install / Uninstall**
Survival Log (Steam AppID 4164790) + BepInEx 6 IL2CPP. Drop `SurvivalLog.ItemOneCell.dll` into `BepInEx\plugins\` and restart the game.

**Read this before uninstalling or switching off — and after a game update that leaves this mod temporarily broken:** items go back to their original footprint. A backpack or cabinet that was packed full at one cell per item will not fit them any more: the surplus is dropped on the floor, and large cabinets may even get a cheat mark from the game. Clear plenty of room in your backpacks and cabinets first, then remove the DLL.

**Configuration**
Config file: `BepInEx\config\com.local.survivallog.itemonecell.cfg` (created on first launch). `General.Enabled` is the master switch; a change takes effect the next time you load a save.

**Credits**
By Night (Douyin 166660371). Free for personal use. Do NOT re-upload or redistribute anywhere without permission.
