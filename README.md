# 星谷百宝匣 (Valley Toolbox)

《星露谷物语》日常工具合集：资源清理、箱子搜索与自动存放、农场巡检、地图传送和钓鱼辅助。支持简体中文和英文。

A Stardew Valley toolbox for resource cleanup, chest search and auto-deposit, farm inspection, map travel, and fishing assistance. Supports English and Simplified Chinese.

This repository contains the source for version **1.24.8**, not a compiled mod download. The [original Nexus Mods page](https://www.nexusmods.com/stardewvalley/mods/57044) is the player release page.

## Build from source / 从源码构建

Install the .NET SDK, Stardew Valley 1.6.15 and [SMAPI 4.5.2](https://www.nexusmods.com/stardewvalley/mods/2400). Run this from the repository root, replacing the placeholder with the game folder containing StardewModdingAPI.dll:

    dotnet build Developer/FishCatchCount.csproj -c Release "-p:GamePath=<game-folder>"

The compiled mod DLL is written to Developer/bin/Release/FishCatchCount.dll. Build references come from your local game and SMAPI installation; those dependencies are not redistributed here.

维护说明和测试入口见 [Developer/AGENTS.md](Developer/AGENTS.md) 与 [Developer/docs/TESTING.md](Developer/docs/TESTING.md)。

Original author on Nexus Mods: **xixililiO**. See [credits](Developer/README.md) and [redistribution terms](PERMISSIONS.md). Only genuinely modified noncommercial releases are permitted under those terms. Third-party assets retain their own permissions.
