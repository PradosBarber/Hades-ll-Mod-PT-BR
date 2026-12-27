param([string]$OutName = "")
# Rebuild release launcher exe (winexe, x64, with icon). ASCII-only script.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File dev\build_exe.ps1 -OutName <file.exe>
$ErrorActionPreference = 'Stop'
$ld = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if ([string]::IsNullOrEmpty($OutName)) {
  $OutName = [string]([char]0x54C8) + [char]0x8FEA + [char]0x65AF + '2' + [char]0x5C0F + [char]0x4F59 + [char]0x81EA + [char]0x9009 + 'mod' + [char]0x542F + [char]0x52A8 + [char]0x5668 + '.exe'
}
$out = Join-Path $ld $OutName
$src = Join-Path $ld 'src\Launcher.cs'
$ico = Join-Path $ld 'src\app.ico'
$argsList = @(
  '/nologo',
  '/target:winexe',
  '/optimize+',
  '/platform:x64',
  ('/win32icon:' + $ico),
  ('/out:' + $out),
  '/r:System.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Drawing.dll',
  $src
)
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
$f = Get-Item -LiteralPath $out
Write-Host ("built {0} ({1} bytes)" -f $f.Name, $f.Length)
Write-Host ("md5 " + (Get-FileHash -LiteralPath $out -Algorithm MD5).Hash)
