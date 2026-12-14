# Builds the downloadable Windows zip: no .NET install needed on the target PC.
# Needs Visual Studio Build Tools with the C++ workload.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = ([xml](Get-Content (Join-Path $root 'pc\Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$out = Join-Path $root 'release'
$stage = Join-Path $out 'QuickStarts'
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish (Join-Path $root 'pc\QuickStarts.App') -c Release -r win-x64 -o $stage -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'publishing the background program failed' }
# The manager carries its runtime, so that people do not have to install .NET first.
dotnet publish (Join-Path $root 'pc\QuickStarts.Manager') -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -o $stage -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'publishing the manager failed' }
Remove-Item (Join-Path $stage '*.pdb'), (Join-Path $stage 'aspnetcorev2_inprocess.dll') -ErrorAction SilentlyContinue

[IO.File]::WriteAllText((Join-Path $stage 'READ ME FIRST.txt'), @"
Quick Starts $version

1. Put this folder somewhere permanent, for example C:\Programs\QuickStarts.
2. Run QuickStarts.exe. Allow private networks if Windows Firewall asks.
3. Double-click the tray icon, open Phones, and show the pairing code.
4. Scan it with the Quick Starts app on your Android phone.

Windows may say "Windows protected your PC" because the program is not code-signed: choose More info, then Run anyway,
only if you downloaded it from the project's own releases page.
"@)
$zip = Join-Path $out "QuickStarts-$version-windows-x64.zip"
Compress-Archive -Path $stage -DestinationPath $zip
Write-Host ("{0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
