# 维护地图

## 源码目录索引

| 路径（在 Developer/ 下） | 功能 |
|---|---|
| src/Core/ | SMAPI 入口、设置、会话与限制 |
| src/Menus/ | 页面导航、帮助、设置菜单 |
| src/Fishing/、src/Combat/ | 钓鱼与怪物设置 |
| src/Farming/、src/Tools/ | 农作物、连锁、通行；换工具和工具动作 |
| src/WorldMap/ | 采集报告、位置预览、原版地图和传送 |
| src/Storage/Chests/、src/Storage/Inventory/、src/Storage/Recycle/ | 箱子存放、背包操作、回收站 |
| src/Saving/ | 原地保存、自动保存与退出 |
| src/ResourceCleanup/ | 资源清理、区域和掉落判定 |
| src/ResourceCleanup/Parcels/ | 资源包、背包与箱子交互、暂存 |
| src/ResourceCleanup/Effects/ | 动画渲染、声音、图形代码 |
| src/ResourceCleanup/Rift/ | 编译嵌入的原始特效素材，逻辑资源名仍为 Rift 开头 |
| probe/src/ | 既有的隔离回归探针，结构和用例不变 |

| 要改的行为 | 入口 | 保持不变 |
|---|---|---|
| 注册、配置、限制模式 | `ModEntry.cs`、`Preferences.cs`、`RestrictionPolicy.cs` | 功能限制与配置迁移；zh/default 同步 |
| 菜单排序、开关、列表、搜索 | `PainPointMenu.cs`、`PainPointSettings.cs`、`FieldMenu.cs`、`BlacklistPicker.cs` | 渲染、滚轮、点击命中与索引一致；用户置顶优先 |
| 原版 M 地图、巡检传送 | `NativeWorldMap.cs`、`MapTravel.cs`、`FieldGuide.cs`、`FieldMenu.cs`、`ForageTravel.cs` | 先进度、再安全落点；缩放、拖拽、点击用同一投影 |
| 原地存档和自动保存提示 | `CheckpointSave.cs`、`SaveExitButtons.cs` | 原版写盘锁、手动保存行为、读档复位；不要用异步写状态绕锁 |
| 资源清理、掉落和动画 | `Singularity.cs` 调度，`SingularityCore.cs` 道具，`SingularityWorld.cs` 地图，`SingularityResources.cs` 破坏与掉落；`SingularityRenderer.cs`、`RiftPass.cs` 画面 | 播片与任务分离；中断不继续破坏；只收符合规则的掉落；原版钓鱼/天气/剧情不受影响 |
| 资源包、原生背包/箱子右键 | `SingularityPacks.cs`、`SingularityInventory.cs`、`SingularityChest.cs`、`SingularityParcelCursor.cs`、`SingularityGround.cs` | 空间预检→事务写入→再消耗资源包；禁止双领、误丢，保留品质及数量 |
| 整理、保护、附近箱子和回收站 | `InventoryAid.cs`、`ChestAutoDeposit.cs`、`RecycleBin.cs`、`BlacklistPicker.cs` | 自动只存已标记普通物品；不动不相容或受保护物品，不扫空箱、共享箱 |
| 原版工具和种植 | `FarmChains.cs`、`FarmPassage.cs`、`SmartToolSelection.cs`、`ToolMotion.cs`、`CropTweaks.cs` | 保留原生能量、关卡和任务的规则；默认不扩大影响范围 |

默认不承诺第三方菜单替换、联机或特定整合包兼容。不要把绕过保护和进度当成兼容修法。

### Nearby chest withdrawal protection
- `ChestWithdrawProtection.cs` observes completed native player-chest menu clicks. It compares actual chest and player inventory/cursor changes and does not reroute the action, change a stack, or write to item metadata.
- Save state is the set of qualified item ID and quality pairs. Eligibility for automatic deposit is checked at deposit time, so matching pickups, split stacks, and resource-parcel contents follow the same rule. The switch is off by default.
- A successful manual return clears a pair only when no matching item remains in the backpack or cursor. Automatic deposits, crafting, processing, and consuming a stack do not clear the pair. An explicitly requested nearby batch deposit is a manual return.
- Keep this observer scoped to local, locked native ordinary/large player chests. Do not broaden it to shipping bins, shared inventories, or machines without independent transfer and multiplayer tests.