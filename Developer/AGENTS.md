# Agent / 维护者入口

## 首先确认
- `src/` 是 Mod 源码，`i18n/default.json` 和 `i18n/zh.json` 都要同步任何新增、删除的键。运行包只认根目录唯一的 `manifest.json`，开发目录中的 `*.template.json` 不被当成 Mod。
- 先看 `docs/ARCHITECTURE.md`、`docs/TESTING.md` 和 `docs/LOCALIZATION.md`。修改最小相关模块，不把安装版 DLL 当源码，也不要替玩家直接编辑存档。
- **不修改** `UniqueID`、合成/道具 ID、已有 `modData` 键、动画索引与已发布设置名；需要迁移时先写迁移规则和旧档测试。切勿把设置重置、跳过进度、删除未知物品当成修复。
- **不接触** 正在运行的正式游戏或正式存档：复制一次性测试存档，在独立 Mods 和 Saves 路径验证；没有权限不安装、不发布、不外发日志。
- 用真实玩家入口验证：拿道具右键而非直调清理；菜单里点或滚轮而非只改 config；物品写入要测满格、合堆、退出重进和连续触发。
- 时间切片不要在后台线程直接写游戏集合。处理菜单、转换地图、暂停、存档与中断；保留单人、限制功能、游戏进度和保护清单的原有门槛。
- 将结论写入 Markdown：写明测试的版本、入口、前置状态、步骤、实际结果与未测试项。不要贴真实用户路径、电脑名、用户名、保存槽 ID、全量日志。公开前做整包扫描。

## 署名与再发布
需遵守 `docs/PERMISSIONS.md`：实际修改可非商业再发布，无须逐次确认；注明原作者 Nexus Mods ID **xixililiO**，未经确认可再分发的第三方素材不要随包上传。

## 定位源码
先按功能查 `src/` 子目录。目录索引在 `docs/ARCHITECTURE.md` 开头；清理资源、包裹与渲染分别在 ResourceCleanup、ResourceCleanup/Parcels 与 ResourceCleanup/Effects。根目录模组 ID 和所有嵌入资源逻辑名保持不变。

## 构建
把整个 Developer 文件夹复制出游戏 Mods 目录。用 .NET SDK 与本机已安装的 Stardew Valley/SMAPI 依赖构建，不复制或分发游戏 DLL。示例：`pwsh ./scripts/Build.ps1 -GamePath "<游戏目录>" -WithProbe`。