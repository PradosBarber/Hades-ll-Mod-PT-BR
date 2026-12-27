================================================================================
  XIAOYU CHOICE MOD LAUNCHER  (哈迪斯2 · Inicializador de MODs Personalizados do Xiaoyu)  -  v1.8.2
  Standalone Boon / God-Pool / Resource Editor for Hades II (Windows)
================================================================================

TESTED GAME VERSION
  Hades II on Steam - build ID 25481925 (Hades2.exe file version 143476, 2026-10-05).
  Requires Windows 10/11 x64 with .NET Framework 4.x (already built into Windows).
  NO mod loader required: do NOT install Hell2Modding, ModUtil or ModImporter for this mod.

LANGUAGE NOTICE
  The launcher window is currently in Chinese ONLY. The mod page includes a full
  Chinese-to-English UI reference table, and every button label you need for
  installation / uninstall is listed below. Launcher folder name:
      HadesModLauncher
  Executable name (inside HadesModLauncher):
      哈迪斯2小余自选mod启动器.exe

IMPORTANT SAFETY NOTES (READ FIRST)
  1. BACK UP YOUR SAVES before your first run. Save folder:
         C:\Users\<YourWindowsName>\Saved Games\Hades II
     (also synced by Steam Cloud).
  2. IRREVERSIBLE UNLOCK: the feature "一键全解锁" (unlockAll: unlock weapon aspects /
     skins / music / Fated List) CANNOT be undone by turning it off, restoring scripts
     or reinstalling. It permanently changes your save and story progress.
  3. This mod OVERWRITES 21 base-game Lua scripts in Content\Scripts. It conflicts with
     any other script-replacement mod that modifies the same files.
  4. MANUAL INSTALL ONLY. Do not use Vortex "Mod Manager Download" or auto-deployment.

--------------------------------------------------------------------------------
  ENGLISH BUTTON REFERENCE (Quick Survival Kit)
--------------------------------------------------------------------------------
  Aplicar e iniciar o jogo    = Apply & Launch Game  (big orange button, bottom-left)
  Restaurar arquivos originais      = Restore Vanilla Files (dark red button in left sidebar)
  护肝预设          = Chill Preset   |  爽玩预设 = Fun / Overpowered Preset
  初始预设          = Reset to Defaults   |  Selecionar tudo nesta página / Desmarcar tudo nesta página = Select all / none on tab
  Combate e sobrevivência        = Combat & Survival (Tab 1)
  Bênçãos e deuses        = Boons & Gods      (Tab 2)
  Recursos e reescolhas        = Resources & Rerolls (Tab 3)
  Detalhes dos recursos          = Resource Details (Tab 4 - exact amounts for 97 resources)
  Salvar plano / Carregar plano / Excluir plano = Save / Load / Delete Preset Slot (up to 5 slots)

--------------------------------------------------------------------------------
  INSTALLATION (MANUAL)
--------------------------------------------------------------------------------
  1. Back up your save folder (see above).
  2. Extract the whole ZIP into your Hades II game root folder (where Content\ is):
         ...\Steam\steamapps\common\Hades II\
     After extracting you must have:
         ...\Hades II\HadesModLauncher\哈迪斯2小余自选mod启动器.exe
     - Keep the "HadesModLauncher" folder layer! The exe expects its parent folder
       to be the game root. Do NOT put it inside Content\.
     - Do NOT double-click the exe inside your ZIP tool without extracting.
  3. Double-click 哈迪斯2小余自选mod启动器.exe.
     - Windows SmartScreen may show "Windows protected your PC" because the exe is
       unsigned (it is compiled locally with standard .NET Framework csc.exe).
       Click "More info" -> "Run anyway". Full C# source code is available in the
       Optional files section on the same Nexus page; SHA-256 of the exe:
         5b00b189db5ed0b6eb7dd54715879dac06f3f91e786cd678387f082a80b8462c
  4. Set the switches/numbers you want (everything defaults to vanilla values when
     you open the launcher), then click the orange button "Aplicar e iniciar o jogo"
     (Apply & Launch Game).
  5. On first apply, the launcher automatically backs up YOUR original 21 Lua files
     to:
         HadesModLauncher\backups\vanilla\
     and copies the 21 modded scripts into Content\Scripts. It then launches
     Release\Hades2.exe with the required command-line parameters and auto-clicks
     through the game's "mods enabled" warning popup.
  6. While the game is running, just switch back to the launcher to change toggles
     and numbers. Changes push via HadesModLauncher\MODLive.lua within ~1-2 seconds.
     - Boon rarity / count / wishlist changes apply on the NEXT boon reward screen.
     - God Wish changes immediately update door icons in unentered boon rooms.
     - Resource Detail values only read/write live inventory in an active run.

--------------------------------------------------------------------------------
  UNINSTALL / RESTORE VANILLA
--------------------------------------------------------------------------------
  Method A (in launcher, recommended):
    Exit the game completely -> open the launcher -> click "Restaurar arquivos originais"
    (Restore Vanilla Files). It restores all backed-up scripts from
    HadesModLauncher\backups\vanilla\ and deletes MODLive.lua. Then delete the
    HadesModLauncher folder.
  Method B (fallback, if backups are missing or scripts were pre-modified):
    Steam -> right-click Hades II -> Properties -> Installed Files ->
    "Verify integrity of game files". Then delete the HadesModLauncher folder.
  NOTE: Restoring scripts does NOT undo irreversible save unlocks or spent resources.

--------------------------------------------------------------------------------
  FILES OVERWRITTEN (21 SCRIPTS IN Content\Scripts) - CHECK CONFLICTS
--------------------------------------------------------------------------------
  Main.lua, CombatLogic.lua, ConsumableData.lua, GardenLogic.lua, GhostAdminLogic.lua,
  HarvestLogic.lua, HeroData.lua, InteractLogic.lua, KeepsakeLogic.lua, MailboxLogic.lua,
  MetaUpgradeCardScreenLogic.lua, MetaUpgradeLogic.lua, ResourceLogic.lua,
  RewardLogic.lua, RoomLogic.lua, RunLogic.lua, TraitData_Duo.lua,
  TraitData_Keepsake.lua, TraitLogic.lua, UpgradeChoiceData.lua, UpgradeChoiceLogic.lua

  - Vortex Hades II extension: NOT supported via auto-deploy. Extract manually.
  - Other script replacers (mods that drop modified .lua files into Content\Scripts):
    last copy wins; do not mix on the same files.
  - Hell2Modding / ModUtil (ReturnOfModding) mods: this mod does not need them and has
    not been tested alongside loaders that patch boon reward / trait / room logic.
  - After any Hades II update: run Steam "Verify integrity of game files" first, then
    open the launcher and click "Aplicar e iniciar o jogo" again. If base scripts changed in the
    update, wait for an updated mod release before re-applying.

--------------------------------------------------------------------------------
  FEATURE SUMMARY (v1.8.2)
--------------------------------------------------------------------------------
  * Combat & Survival: player damage / attack speed / move speed / keepsake scaling,
    global game speed (process memory write, local only, offline), initial boon level,
    boon choices 3-10 (adaptive 1-column for 4-5 and 2-column for 6-10), pick-1-get-N
    (sequential by UI priority, works on Hammers too), Hammer on run start, Pom/Duo/
    random-upgrade levels, God Mode (damage immunity), infinite Mana, 100% crit,
    live DPS/damage HUD, enemy HP / damage / speed multipliers, one-hit kill.
  * Boons & Gods: Heroic rarity for normal boons, prefer unowned boons, Duo priority
    (only when holding >=2 gods AND meeting vanilla Duo trait prerequisites), boon
    fill mode dropdown (off / upgrades only / cross-god / cross-god+NPC / fill all),
    God Wish (force one god's boon pool & doors; ban wins on conflict), ban specific
    gods (9 god ban switches), up to 5 Wishlist boons (IDs 1-131 with searchable list).
  * Resources & Rerolls: resource gain multiplier, Gold +N, free shop/upgrade,
    one-click unlock (IRREVERSIBLE - use with caution), extra starting rerolls,
    free rerolls (does not consume dice), Hammer reroll cost = 1 die, infinite
    Arcana insight (all 25 cards), instant garden / mail-order / cauldron, auto-fishing.
  * Resource Details: 97 currencies/materials/gifts/seeds/plants/ores/fish/boss drops,
    exact set-to-value editing directly in live inventory.
  * Preset slots: save/load/delete up to 5 custom presets. All toggles start OFF on
    every fresh launcher start (vanilla defaults, not auto-remembered).

--------------------------------------------------------------------------------
  TECHNICAL / SECURITY DISCLOSURE
--------------------------------------------------------------------------------
  - The launcher NEVER connects to the internet. Zero HTTP/socket code. The only
    process it starts is your local Hades2.exe.
  - "游戏速度" (gameSpeed) writes the time-scale float into the running Hades2.exe
    process memory (OpenProcess / VirtualAllocEx / WriteProcessMemory) via a small
    QPC/GetTickCount hook stub. Set it back to 1 to restore normal speed. Other
    features work purely through Lua scripts + a local file (MODLive.lua).
  - AI Disclosure (Nexus 2026 policy): Core C# launcher code/UI and Lua script
    modifications were AI-generated under human direction, iterative real-game
    testing and debugging. English page/README copy was drafted with AI and reviewed
    by the author. Gallery screenshots are real launcher captures; banner/cover use
    official Hades II artwork + plain typography (no generative AI image art).

--------------------------------------------------------------------------------
  CREDITS & PERMISSIONS
--------------------------------------------------------------------------------
  - Hades II and original Lua scripts/artwork are copyright Supergiant Games.
  - Created by Xiao Yu (小余). Please do not reupload elsewhere without permission.
  - No third-party mod code bundled. Optional source archive includes the complete
    C# launcher source and build script for reproducibility and review.
