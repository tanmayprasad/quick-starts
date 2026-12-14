# Creates the Google Play upload key, once, in your user folder (never inside the project).
# BACK UP the whole folder: without it you cannot upload updates without asking Google to reset the key.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:USERPROFILE '.quickstarts'
$store = Join-Path $dir 'upload.jks'
$properties = Join-Path $dir 'key.properties'
if (Test-Path $store) { Write-Host "A key already exists at $store; leaving it alone."; return }
New-Item -ItemType Directory -Force $dir | Out-Null

$bytes = New-Object byte[] 24
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$password = ([Convert]::ToBase64String($bytes)) -replace '[+/=]', 'x'

$javaHome = (cmd /c 'java -XshowSettings:properties -version 2>&1' | Select-String 'java.home\s*=\s*(.+)$').Matches.Groups[1].Value.Trim()
$keytool = Join-Path $javaHome 'bin\keytool.exe'
if (-not (Test-Path $keytool)) { throw 'keytool was not found; install a Java development kit' }

# keytool reads the password from the environment, so it does not appear in the process list.
$env:QS_KEY_PASSWORD = $password
try {
    & $keytool -genkeypair -keystore $store -alias upload -keyalg RSA -keysize 2048 -validity 10000 `
        -dname 'CN=tmesto' -storepass:env QS_KEY_PASSWORD -keypass:env QS_KEY_PASSWORD
    if ($LASTEXITCODE -ne 0) { throw 'keytool failed' }
}
finally { Remove-Item Env:\QS_KEY_PASSWORD }

$text = "storeFile=$($store -replace '\\', '/')`nstorePassword=$password`nkeyAlias=upload`nkeyPassword=$password`n"
[IO.File]::WriteAllText($properties, $text)
Write-Host "Created $store and $properties. Back up that folder."
