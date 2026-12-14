# Releasing

## Version numbers
Both apps share one version name, `MAJOR.MINOR.PATCH`.

| Where | Field |
|---|---|
| `app/pubspec.yaml` | `version: 1.0.0+1`: name, then **version code** |
| `pc/Directory.Build.props` | `<Version>1.0.0</Version>` |

The version code is a whole number that **must go up with every upload** to Google Play, even if the name is unchanged.

## Android
`cd app; flutter build appbundle --release`. Signed with the key in `%USERPROFILE%\.quickstarts` (`scripts/make-upload-key.ps1` creates it; back it up).

## Windows
`powershell -ExecutionPolicy Bypass -File scripts\release-pc.ps1` writes `release\QuickStarts-<version>-windows-x64.zip`. Attach it to a GitHub release tagged `v<version>`. The programs are not code-signed, so Windows SmartScreen warns on first run.
