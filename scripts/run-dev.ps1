# Builds and starts the PC side for development (not natively compiled), then opens the manager.
# Exit the tray icon to stop. Use publish-pc.ps1 for the real build.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
dotnet build (Join-Path $root 'pc\QuickStarts.slnx') -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'build failed. If files are locked, exit Quick Starts first.' }
Start-Process (Join-Path $root 'pc\QuickStarts.App\bin\Debug\net10.0-windows\QuickStarts.exe')
Start-Process (Join-Path $root 'pc\QuickStarts.Manager\bin\Debug\net10.0-windows\QuickStarts.Manager.exe')
