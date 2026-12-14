# 变更记录

## 1.24.8 · 核心短亮
- 取消起手动作。手持核心右键只让道具短暂发光，不改人物动作、道具位置或清理时机。关闭清理特效时不发光。
- Replaces the activation animation with a brief glow on the native held core. Cleanup timing and movement are unchanged; effects-off mode stays silent visually.

## 1.24.6 · 清理动画独立音效
- 六种清理动画各用独立音效；鲸鱼娘按实际收取结果发出满足或疑惑的短声。
- 保留总开关和原有音量、自定义 WAV；每种动画可独立关闭声音。
- Each cleanup animation has distinct sounds and an individual mute toggle. Whale Girl reacts differently when there is no loot.

## 1.24.5 · 地图传送落点
- 地图右键传送时，如果目标格被挡住，会自动选最近的安全落点。仍遵守原有的解锁、进度和传送限制。
- Map right-click travel automatically selects the nearest safe landing tile when the clicked tile is blocked. Existing progression and travel restrictions still apply.

## 1.24.4 · 吸收时机与碎屑
- 三款黑洞动画新增三档吸收时机：清场后（默认）、收束时、画面恢复后。
- 黑洞和鲸鱼娘共用「保留附近破坏碎屑」，默认开启。关闭只减少装饰碎屑，不改掉落数量。
- 连锁另有「减少连锁破坏碎屑」，默认关闭。开启只减少连锁追加击打的即时装饰碎屑，保留原生倒树过程。
- 调整页眉内边距与窄窗口标题对齐。
- Added three black-hole pull timings and a shared toggle for nearby cosmetic break particles. Loot quantities are unchanged.

## 1.24.3 · 果树采收
- 修复资源清理漏收原版果树果实。开启「收获成熟作物和果树果实」后，只摘果不砍树，保留果实品质；区域道具只收当前地图，全图道具还能收已开放地图的果树果实。
- Fixed cleanup missing vanilla tree fruit. Harvest mode preserves the trees and the quality of the fruit. The world core also picks eligible tree fruit on other unlocked maps.

## 1.24.2 · 附近箱子
- 新增「取出保护（不自动存回）」开关，默认关闭。开启后，手动从普通箱或大箱取出的物品按「物品＋星级」记录。照常合堆，不改变物品本身。
- 同物品同星级的新采集物、资源包所得也免于自动存放。只有成功手动存回箱子且不再携带这种物品时才清标，满箱或部分存回均不清除手头的保护。加工与重新读档不会清标。
- Added optional withdrawal protection for ordinary and large chests, off by default. Matching item and quality remain protected when stacked or reacquired. Automatic deposits do not clear the saved mark.

## 1.24.1 · 手测反馈
- 修正原版地图矿洞入口的传送目标；保留矿洞解锁和其他地图进度保护。
- 附近箱子分为「存放设置」「自动存放清单」「库存扫描结果」，长列表不再把设置顶走。
- 背包与普通箱／大箱中，鼠标指向物品按左 Ctrl + Y，可标记或取消标记该种类。仅改标记，不移动物品；快捷键可改，自动存放仍默认关闭。
- 英文为缺省语言，随包保留简体中文。更新资源包和掉落物说明，新增翻译指南，开发资料集中在 Mod 根目录的 Developer 文件夹。

### English · 1.24.1
- Fixed the Mines entrance target on the vanilla map without bypassing progress restrictions.
- Separated Nearby Chests settings, marked item types, and inventory scan results. Added a remappable hover shortcut (Left Ctrl + Y) for the backpack and chest menus.
- Updated English fallback text and added a translation guide in the bundled Developer folder. Players still install one ZIP.

## 1.24.0 · 待发布审核
- M 地图缩放与拖动；已解锁海滩对岸和采石场可安全传送。
- 沙漠棕榈可清理；保留巴士和其他地图进度保护。
- 自动保存只显示角落图标，保留写盘锁；手动保存不变。
- 资源包可在原生背包、普通箱与大箱拆开；背包关闭归还，在空间不足时保持密封并提示。清理中断补结算本次已生成的可收掉落。
- 回收站固定两个标签；附近箱子的标记自动存放、巡检作弊传送默认关闭；常用功能前置，手动置顶与搜索保留。
- 保留完整鲸鱼娘、重做约 1.8 秒空间折叠和直接爆破（无播片）。
- 源码、构建脚本、隔离回归和维护指南随安装包一并提供。