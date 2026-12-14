# Publishes the background program (native) and the manager window into dist\.
# Needs Visual Studio Build Tools with the C++ workload. Close Quick Starts first (tray icon > Exit).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'dist'
# The native compiler is found through vswhere, which is not on PATH by default.
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root 'pc\QuickStarts.App') -c Release -r win-x64 -o $out -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'publishing the background program failed' }
dotnet publish (Join-Path $root 'pc\QuickStarts.Manager') -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -o $out -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'publishing the manager failed' }
Remove-Item (Join-Path $out '*.pdb'), (Join-Path $out 'aspnetcorev2_inprocess.dll') -ErrorAction SilentlyContinue   # debug symbols and an IIS-only file
Write-Host "Published to $out. Start QuickStarts.exe; double-click its tray icon for the window."
