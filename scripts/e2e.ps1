# With -Actions it also starts and closes Calculator and Character Map.
# Runs the published program (scripts\publish-pc.ps1) with throwaway data and checks it with the phone's own client.
# Close Quick Starts first: only one copy of the program runs at a time.
# -Dist tests another published folder. A packed Steam plugin, if present, is tried against made-up accounts.
# -Control also lets the test copy be controlled and moves your real pointer a few pixels (and puts it back).
param([switch]$Actions, [string]$Dist, [switch]$Control)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$data = Join-Path ([IO.Path]::GetTempPath()) ("qs-e2e-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $data | Out-Null

# Separate port, data and pipe names, so a copy you are really using is not touched.
$env:QUICKSTARTS_DATA_DIR = $data
$env:QUICKSTARTS_PORT = '8791'
$env:QUICKSTARTS_ADMIN_PIPE = 'quickstarts.e2e.admin'

if (-not $Dist) { $Dist = Join-Path $root 'dist' }
$exe = Join-Path $Dist 'QuickStarts.exe'
if (-not (Test-Path $exe)) { throw 'Publish first: scripts\publish-pc.ps1' }
if (Get-Process QuickStarts -ErrorAction SilentlyContinue) { throw 'Quick Starts is running. Exit it from the tray icon first.' }

$plugin = Join-Path $root 'dist-plugins\quickstarts.steam.qsplugin'
if (Test-Path $plugin) {
    $steam = Join-Path $data 'fake-steam'
    New-Item -ItemType Directory (Join-Path $steam 'config') | Out-Null
    [IO.File]::WriteAllText((Join-Path $steam 'config\loginusers.vdf'), '"users" { "76561190000000001" { "AccountName" "first" "PersonaName" "First" "RememberPassword" "1" } "76561190000000002" { "AccountName" "second" "PersonaName" "Second" } }')
    [IO.File]::WriteAllText((Join-Path $steam 'state.json'), '{"selected":"first","running":false,"game":false}')
    $env:QS_STEAM_DIR = $steam
    dotnet run --project (Join-Path $root 'tools\PluginCheck') -v q -- $plugin --into $data | Out-Host
}

$started = @()
try {
    $started += Start-Process $exe -PassThru

    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', 'quickstarts.e2e.admin', [IO.Pipes.PipeDirection]::InOut)
    $pipe.Connect(15000)
    $request = [Text.Encoding]::UTF8.GetBytes('{"cmd":"startPairing"}')
    $pipe.Write([BitConverter]::GetBytes([int]$request.Length), 0, 4)
    $pipe.Write($request, 0, $request.Length)
    $pipe.Flush()
    $reader = [IO.BinaryReader]::new($pipe)
    $reply = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($reader.ReadInt32())) | ConvertFrom-Json
    $pipe.Dispose()

    $code = $reply.code
    $code.hosts = @('127.0.0.1')   # test over loopback, which needs no firewall rule
    $file = Join-Path $data 'code.json'
    [IO.File]::WriteAllText($file, ($code | ConvertTo-Json -Compress))

    $moved = $null
    if ($Control) {
        Set-Content -Path (Join-Path $data 'control.flag') -Value 'allowed'
        Add-Type -AssemblyName System.Windows.Forms
        $before = [Windows.Forms.Cursor]::Position
    }
    Push-Location (Join-Path $root 'app')
    $extra = @(); if ($Actions) { $extra += '--actions' }; if ($Control) { $extra += '--control' }
    try { dart run tool/e2e.dart $file $extra; $failed = $LASTEXITCODE } finally { Pop-Location }
    if ($Control) {
        $after = [Windows.Forms.Cursor]::Position
        $delta = $after.X - $before.X
        [Windows.Forms.Cursor]::Position = $before   # put it back
        Write-Host "POINTER moved by $delta px sideways, then put back"
        if ($delta -le 0) { Write-Host 'POINTER did not move to the right: FAILED'; $failed = 1 }
    }
    # Memory and idle CPU after being used.
    Start-Sleep -Seconds 15
    & (Join-Path $PSScriptRoot 'measure.ps1') -IdleSeconds 30
}
finally {
    $started | ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 500
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed) { throw 'end-to-end check failed' }
