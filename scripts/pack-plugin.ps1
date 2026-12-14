# Publishes a plugin folder (with a manifest.json) natively and zips it into dist-plugins\<id>.qsplugin.
# Usage: scripts\pack-plugin.ps1 plugins\steam
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$source = (Resolve-Path (Join-Path $root $Folder)).Path
$manifest = Get-Content (Join-Path $source 'manifest.json') -Raw | ConvertFrom-Json
$out = Join-Path $root 'dist-plugins'
$stage = Join-Path $out $manifest.id
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

dotnet publish $source -c Release -r win-x64 -o $stage -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'publishing the plugin failed' }
Remove-Item (Join-Path $stage '*.pdb') -ErrorAction SilentlyContinue
Copy-Item (Join-Path $source 'manifest.json') $stage

$package = Join-Path $out "$($manifest.id).qsplugin"
if (Test-Path $package) { Remove-Item $package }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $package)
Remove-Item $stage -Recurse -Force
Write-Host ("{0} ({1:N1} MB)" -f $package, ((Get-Item $package).Length / 1MB))
