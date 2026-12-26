# Quick Starts

By tmesto. MIT licence.

Start and close Windows apps from an Android phone over the home network, with a filterable app drawer, search, running-app view, groups and power controls. Planned: use the phone as a touchpad and keyboard, and as a dock.

<img src="docs/design/logo-preview.png" alt="Quick Starts logo at several sizes" width="600">

## Use it

1. **Windows:** download and run the setup program from the releases page, and allow **private networks** when Windows asks. The program is not code-signed, so Windows may warn on first run.
2. **Android:** install Quick Starts on your phone.
3. Double-click the tray icon on the PC, open **Phones**, show the pairing code and scan it with the phone.

The [user guide](docs/user-guide.md) covers the rest. Both must be on the same network. A sleeping PC cannot be reached. Everything stays on your network: see the [privacy policy](docs/play/privacy-policy.md).

## Build it

Needs the .NET 10 SDK, Flutter, and for Windows the Visual Studio Build Tools with C++.

- Windows: `powershell -ExecutionPolicy Bypass -File scripts\publish-pc.ps1`, then `dist\QuickStarts.exe`
- Android: `cd app; flutter build apk`
- Releasing: [docs/release.md](docs/release.md)

[User guide](docs/user-guide.md) · [Security review](docs/security-review.md) · [Backlog](docs/backlog.md) · [Protocol](docs/protocol.md) · [Design system](docs/design/design-system.md) · [Plugins (v1)](docs/plugins.md) · [Extensions (v2 draft)](docs/extensions.md)

## Checks

- `dotnet test pc\QuickStarts.Tests`
- `cd app; flutter analyze; flutter test`
- `scripts\e2e.ps1 -Actions` runs the phone's client against the published program with throwaway data.
- `scripts\measure.ps1 -IdleSeconds 60` reports memory and idle CPU.

- [Backlog and sprints](docs/backlog.md)
- [Protocol](docs/protocol.md)
- [Design system](docs/design/design-system.md)
- [Spike results](docs/spikes.md)

## Architecture

| Part | Tech | Job |
|---|---|---|
| `QuickStarts.exe` (`pc/QuickStarts.App`) | .NET 10 NativeAOT | tray, network service, start and close; runs as you |
| `QuickStarts.exe --scan` | same program | lists apps and draws icons, then exits |
| Manager (`pc/QuickStarts.Manager`) | WPF | apps, phones, settings; only while open |
| Credential Provider + small service | C++ / .NET | phone sign-in (planned, after 1.0) |
| `app/` | Flutter | phone client |

## Safety rules for development

- The Credential Provider is developed and tested in a virtual machine first. It never hides the normal PIN or password sign-in.
- The phone sends catalogue IDs only, never paths or command lines.
