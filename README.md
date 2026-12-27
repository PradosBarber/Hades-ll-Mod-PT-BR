# Xiaoyu Choice MOD Launcher (哈迪斯2 · Inicializador de MODs Personalizados do Xiaoyu)

![Build](https://github.com/LeiYu2-MOD/hades2-xiaoyu-launcher/actions/workflows/build.yml/badge.svg)

A standalone boon / god-pool / resource editor and Lua-script mod manager for **Hades II** on Steam (Windows 10/11 x64).
No mod loader required (do **not** install Hell2Modding, ModUtil or ModImporter).

- Nexus Mods page: https://www.nexusmods.com/hades2/mods/153
- Version: **1.8.2**
- Tested game build: Steam build ID `25481925` (`Hades2.exe` file version 143476, 2026-10-05)

![Header](docs/images/header_banner.jpg)

> **Language notice**: The launcher GUI itself is currently in Chinese only. A full Chinese-to-English button reference table is included in [`README-EN.txt`](README-EN.txt) and on the Nexus Mods page.

## Features

- **148 live-synced configuration items** across 4 tabs (Combat & Survival, Boons & Gods, Resources & Rerolls, Resource Details) pushed to the running game via `MODLive.lua` within ~1–2 seconds.
- **Boon control**: rarity locked to Heroic when enabled, boon offer count 3–10 with adaptive UI layout, god wish / god pool filtering, Duo boon strict-prerequisite control, and a boon wishlist.
- **Resource editor**: exact amounts for 97 in-game resources.
- **Presets & profiles**: Chill / Fun presets, Reset to Defaults, and up to 5 named profile slots.
- **Automatic vanilla backup**: on first apply, your own original 21 Lua scripts are backed up to `backups\vanilla\`. Restore them any time with the red "Restaurar arquivos originais" (Restore Vanilla Files) button, or via Steam "Verify integrity of game files".

## Download

Download `Xiaoyu-Choice-Launcher-1.8.2.zip` from the [**Releases**](../../releases) page (mirror of the Nexus Mods main file, identical SHA-256).

Extract the ZIP into your game root (`...\Steam\steamapps\common\Hades II\`), keeping the `HadesModLauncher` folder layer intact, then run `HadesModLauncher\哈迪斯2小余自选mod启动器.exe`.

**Read the safety warnings in [`README-EN.txt`](README-EN.txt) before running** (back up saves; the "unlock all" feature irreversibly changes save data; manual install only, do not use Vortex).

## Build from source

No NuGet packages, no third-party libraries, no internet access needed. Windows 10/11 ships with the required .NET Framework 4.x C# compiler.

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /platform:x64 /win32icon:src\app.ico /out:"XiaoyuChoiceLauncher.exe" /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\Launcher.cs
```

Full instructions and self-test steps: see [`BUILD.md`](BUILD.md). (The official release exe is named `哈迪斯2小余自选mod启动器.exe`; the `/out:` filename does not affect the compiled code.)

## What this program does (transparency for reviewers)

- Pure C# WinForms desktop GUI (`src/Launcher.cs`), compiled with standard `csc.exe`.
- **Zero network code**: no `HttpClient`, `WebClient`, sockets, or downloads. The only external process it launches is the local game (`Release\Hades2.exe`).
- Copies 21 modded Lua files from `data/modded/` into `Content/Scripts` after backing up the user's original files to `backups/vanilla/`, and writes `MODLive.lua` for live config sync.
- Uses `OpenProcess` / `VirtualAllocEx` / `WriteProcessMemory` **only** to write a single float timescale into the local `Hades2.exe` process when the user explicitly enables the Game Speed slider. No DLL injection, no remote threads, no disk modification via memory APIs.
- No unmodified vanilla backup folders or binary game assets are included in this repository.
- Local Windows Defender scan of the release executable: 0 threats detected.

SHA-256 of release executable (`哈迪斯2小余自选mod启动器.exe`):
`5b00b189db5ed0b6eb7dd54715879dac06f3f91e786cd678387f082a80b8462c`

## Screenshots

| Combat & Survival | Boons & Gods |
|---|---|
| ![Tab 1](docs/images/02_tab1_combat_1600x900.jpg) | ![Tab 2](docs/images/03_tab2_boons_1600x900.jpg) |

| Resources | Resource Details | Wishlist |
|---|---|---|
| ![Tab 3](docs/images/04_tab3_resources_1600x900.jpg) | ![Tab 4](docs/images/05_tab4_resource_details_1600x900.jpg) | ![Wishlist](docs/images/06_wishlist_1600x900.jpg) |

---

## 中文简介

哈迪斯2 自选祝福 / 神池 / 资源编辑器与 Lua 脚本管理启动器（Windows 10/11 x64，无需任何 MOD 加载器）。
界面目前为中文；完整安装说明见 [`docs/README-ZH.txt`](docs/README-ZH.txt)，中英文按钮对照见 [`README-EN.txt`](README-EN.txt)。

- **Mod 页面（Nexus Mods）**：https://www.nexusmods.com/hades2/mods/153
- **下载**：从 [Releases](../../releases) 下载 `Xiaoyu-Choice-Launcher-1.8.2.zip`，整个解压到游戏根目录（保留 `HadesModLauncher` 文件夹层级），运行其中的启动器 exe。
- **源码编译**：直接用 Windows 自带 `csc.exe` 一行命令即可编译，无任何第三方依赖，见上文 Build from source。
- 运行前请先备份存档；「一键全解锁”对存档的修改不可逆。

## License

Launcher source code (`src/Launcher.cs`) is released under the [MIT License](LICENSE). Hades II and its original Lua scripts are property of Supergiant Games; the files under `data/modded/` are modified game scripts distributed for modding purposes. This project is an unofficial fan-made mod and is not affiliated with Supergiant Games.
