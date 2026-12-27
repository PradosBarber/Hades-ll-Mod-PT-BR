How to build Xiaoyu Choice MOD Launcher (v1.8.2) from source
================================================================

Prerequisites: Windows 10/11 (includes .NET Framework 4.x C# compiler out of the box).
No NuGet packages, no third-party libraries, no internet access needed.

Files in the source package:
  src/Launcher.cs      - complete single-file C# WinForms source code
  src/app.ico          - application icon
  dev/selftest.cs      - headless self-test harness (checks all 148 config items)
  dev/build_exe.ps1    - optional convenience wrapper for the command below
  dev/run_selftest.ps1 - optional convenience wrapper for the self-test

1) Direct build with Windows built-in csc.exe (no script needed):

  cd <extracted source folder>
  C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /platform:x64 /win32icon:src\app.ico /out:"XiaoyuChoiceLauncher.exe" /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\Launcher.cs

  (The official release exe is named in Chinese; the /out: filename does not affect code.)

2) Run self-test (compiles a console test exe against Launcher.cs + dev/selftest.cs):

  C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /optimize+ /platform:x64 /main:HadesIIModLauncher.SelfTest /out:"selftest.exe" /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\Launcher.cs dev\selftest.cs
  selftest.exe <staging_dir_with_data_folder>

Expected result: SELFTEST n=148 bad=0 (exit code 0).

SHA-256 of official exe inside Main zip:
5b00b189db5ed0b6eb7dd54715879dac06f3f91e786cd678387f082a80b8462c
Note: csc.exe builds are not guaranteed byte-identical across compiler patch versions;
reviewing src/Launcher.cs directly is recommended.

Optional convenience scripts
----------------------------
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File dev\build_exe.ps1
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File dev\run_selftest.ps1

Repository layout
-----------------
  src/            C# WinForms source + application icon (100% of compiled exe code)
  dev/            Headless self-test harness and optional build wrappers
  data/           Runtime data: modded Lua scripts, background images, wishlist
  docs/           Screenshots and Chinese readme (not needed to build)
