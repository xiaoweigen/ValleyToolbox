# 星谷百宝匣 · 安装与快速使用

适用环境：已验证 Windows 版《星露谷物语》1.6.15 + SMAPI 4.5.2。请先安装与游戏版本匹配的 SMAPI；没有验证更早版本、macOS、Linux 或联机。

1. 解压这一个 ZIP，将整个 `ValleyToolbox` 文件夹放进游戏 `Mods` 目录。
2. 确认 `Mods/ValleyToolbox/manifest.json` 和 `FishCatchCount.dll` 同级。不要再套一层同名文件夹，也不要同时保留旧版同 ID 的目录。
3. 用 SMAPI 启动，进入存档后按 **F9** 打开星谷百宝匣。没有前置 Mod、额外工具、下载素材或编译步骤。
4. 更新时先退出游戏，再覆盖同名程序文件；自己的 `config.json`、`restriction.json` 和存档留在原处。升级前备份重要存档。切换 Mod 发行版时不要同时装两份。

- **资源清理**：区域与全图使用不同道具；实际行为由破坏、吸收、采集、保护等设置共同决定。首次使用前先看范围预览。
- **原版地图（M）**：滚轮缩放、缩放后可拖动；右键传送受设置和游戏解锁进度保护。
- **附近箱子**：自动存放默认关闭。在背包或普通箱／大箱内，把鼠标移到物品上，按 **左 Ctrl + Y** 标记或取消标记；也可从「自动存放清单」管理。快捷键可自定义。库存扫描结果与设置分开。开启自动存放后，只存入两格内已有兼容堆叠的安全箱子，仍可保留快捷栏。
- **取出保护**：在附近箱子的存放设置里单独开启，默认关闭。只跟踪普通箱与大箱的手动取放；同物品同星级照常合堆。标记保存在当前存档，部分存回不解除剩余物品，完全手动存回后清标。关掉开关只暂停保护。
- **回收站**：回收物品与黑名单分别在两个固定标签下。菜单关闭时，鼠标拿着的资源包优先原格归还，满包才进暂存。
- **农场巡检**：左键定位；右键传送是默认关闭的作弊功能，可在原版地图设置页启用，也可单独限制。
- **原地保存**：自动保存时左下角短暂显示图标，不盖黑屏；写盘期间保留保护，不保证能同时操作。手动存档不变。

`Developer/` 是本 ZIP 附带的维护资料，玩家无需运行其中任何脚本。语言跟随游戏；翻译者可直接在 Mod 的 i18n/ 添加语言文件，详见 Developer/docs/LOCALIZATION.md。

## English quick start

1. With SMAPI installed, extract the single ZIP into the game's Mods folder.
   Keep one ValleyToolbox folder with manifest.json and FishCatchCount.dll at its root.
2. Launch through SMAPI, load a save, and press **F9**. Press **M** for the
   vanilla map. Right-click travel respects unlocks and mod restrictions.
3. In Nearby Chests, use the separate settings, auto-deposit list, and scan
   results tabs. Hover over a stack in your backpack or a normal/large chest
   and press **Left Ctrl + Y** to mark or unmark its item type. Auto-deposit
   is off by default and can be enabled separately.
4. Quit the game before updating. Keep your config.json, restriction.json,
   and save files. Developer/ is optional reading, not a second Mod.

The interface follows the game language and falls back to English.
To translate without compiling, see Developer/docs/LOCALIZATION.md.