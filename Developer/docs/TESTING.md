# 找 Bug 与回归测试

构建与测试的已验证组合：Windows、Stardew Valley 1.6.15、SMAPI 4.5.2、.NET SDK 9（目标运行时 net6.0）。游戏 DLL、SMAPI 和存档都不随包提供。

1. 将 Developer 目录复制到 Mods 以外。运行 `scripts/Build.ps1 -GamePath "<游戏目录>" -WithProbe`。
2. 从游戏新建一个可丢弃的测试农场，睡一晚写盘。将整个测试存档文件夹复制到任意临时目录 **且不位于正式 Saves 中**。
3. 关闭正在玩的游戏。使用 `scripts/Run-Isolated.ps1 -GamePath "<游戏目录>" -Fixture "<复制好的存档目录>" -Cases @('parcelCursorClose','recycleTabs')`。探针始终复制 Fixture，在独立目录临时启动 SMAPI，检查正常退出和 PASS。不会修改原 Fixture，失败也不会强行关闭任何进程。
4. 探针按用例检查明确的前置条件。有些用例针对标准农场或特定进度；若 fixture 不符合，先选合适的测试档，不要从正式档读取或硬改进度。

| 用例 | 复现重点 |
|---|---|
| `mineEntranceWarp` | 真实原版矿洞标记，第 4 天锁定／第 5 天可达；复制档标记已看过介绍剧情以核对大厅落点 |
| `mapProgressWarp` | M 地图滚轮/拖动、桥前锁定、修桥后从其他地图直接到东滩/采石场 |
| `bhFruitHarvest` | 使用真实区域／全图道具：开关、范围、品质、满背包暂存、保护果不被摘、重复触发 |
| `bhDesertTerrain` | 没修巴士不清理；巴士已修但未访也能清棕榈；已访问时区域道具路径 |
| `saveCornerAuto` / `saveCornerManual` | 自动保存背景仍渲染、写盘保护仍在、确实写入；手动保留原画面 |
| `parcelCursorClose` / `inventoryParcel` | 背包持包关闭归还，原格占/满包、背包直接拆包、连点 |
| `chestParcel` / `chestParcelBig` | 原生箱子右键、普通箱/大箱、容量、品质、掉落精确数量 |
| `abortMenu` / `abortNoCollect` | 中断只结算本次已生成掉落，吸收关时保留原行为 |
| `chestWithdraw` / `chestWithdrawReload` | 按该顺序运行，覆盖默认关闭、品质隔离、资源包合堆、加工、部分／完全存回、实际存盘重进与手动批量存放 |
| `chestWithdrawFull` | 普通箱满格拒绝、不清标、不丢物品，退回背包；成功存回在 chestWithdraw 的普通箱中单独验证 |
| `recycleTabs` / `autoChestDeposit` | 回收站分栏、存放设置／标记清单／库存扫描分栏、背包及原生箱菜单标记、距离和安全堆叠 |
| `inspectionWarp` / `navigationFrequency` | 巡检作弊默认关闭、安全落点、手动置顶、搜索、菜单点击 |
| `bhQuickFold` / `bhDirectWhale` | 1.8 秒视觉区别于实际清理耗时；无播片仍走实际破坏和吸收 |

| bhPullTiming | 实际菜单三档滑块与区域道具：先破坏、再按阶段吸收，满背包暂存及数量 |
| bhNearParticles | 复制档相同位置和 156 目标；设置 VT_TEST_STYLE 为 whale 或 rift，VT_TEST_NEAR 为 on 或 off，记录渲染间隔 |
| bhChainFragments | 真实开关、模拟连锁准备状态后调用原版斧头：比较倒树、掉落与即时装饰碎屑 |
| resolutionUi | 5 个分辨率／缩放组合：菜单留白、关闭、特效开关 |

### 报 Bug 的最小信息
游戏/SMAPI/Mod 版本；测试地图；用到的开关与地图进度；从打开哪个页面或按哪个键开始；预期 vs 实际；是否保存重进还能复现；是否装了会改相同菜单或箱子的 Mod。只摘相关异常并替换本地路径与用户标识。
地图落点回归：mapNearestWarp 用真实原版地图右键点击被箱子挡住的目标，核对点击一次即可跨图传送、精确落在最近安全格；mapProgressWarp 与 mineEntranceWarp 继续覆盖跨桥和矿洞解锁。

音效回归 bhAnimationAudio：独立静音、总静音、六个分支的游戏音频播放、鲸鱼娘真实道具两种掉落结果。

核心短亮回归 bhCoreGlow：实际右键，分别检查鲸鱼娘、直接爆破和关闭特效。
