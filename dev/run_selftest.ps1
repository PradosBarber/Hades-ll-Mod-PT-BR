# 启动器无头自测（不显示窗口、不截图）：
#   1. 把 data\ 复制到临时目录（不碰真实 launcher.cfg）
#   2. 用 csc 把 src\Launcher.cs + dev\selftest.cs 编译成临时 selftest.exe
#   3. 运行 selftest.exe，在进程内实例化 MainForm，逐项核对 26 项控件的勾选/数值与 launcher.cfg
# 退出码 0 = 全部通过。耗时一般 < 1 秒。
$ErrorActionPreference = 'Stop'
$ld = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $env:TEMP 'hades_launcher_selftest'
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item -LiteralPath (Join-Path $ld 'data') -Destination (Join-Path $stage 'data') -Recurse
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $stage 'selftest.exe'
$sw = [System.Diagnostics.Stopwatch]::StartNew()
& $csc /nologo /target:exe /optimize+ /platform:x64 /main:HadesIIModLauncher.SelfTest /out:$out `
  /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  (Join-Path $ld 'src\Launcher.cs') (Join-Path $PSScriptRoot 'selftest.cs')
if ($LASTEXITCODE -ne 0) { throw "csc compile failed ($LASTEXITCODE)" }
& $out $stage
$code = $LASTEXITCODE
$sw.Stop()
Write-Host ("selftest exit={0} elapsed={1} ms" -f $code, $sw.ElapsedMilliseconds)
exit $code
