# Quick Starts

By tmesto. MIT licence.

Start and close Windows apps from an Android phone over the home network, and use the phone as a touchpad and keyboard for the PC. Current version: **1.1.0**.

- **App drawer:** filter, search, sort (A to Z, recently used, recently added), categories, groups, and power controls. The **Open** filter lists apps open on the PC and apps running in the tray.
- **Control:** the phone as a touchpad with tap to click, two-finger scrolling and a scroll bar, pointer acceleration, scroll sensitivity, a Windows bar for switching windows, haptic feedback, and a key bar of keys and shortcuts. It works sideways too. Off until you turn it on at the PC.
- **Arranged on the PC:** in the Quick Starts window, **Control > Layout** lays out the phone's Control screen on a grid (drag and resize; Save to send it to the phone, Discard to undo), and **Control > Keys** edits the key bar (shortcuts of several steps, recorded by pressing the keys).

Planned: use the phone as a dock for the PC, and fingerprint sign-in.

<img src="docs/design/logo-preview.png" alt="Quick Starts logo at several sizes" width="600">

## Use it

1. **Windows:** download and run the setup program from the releases page, and allow **private networks** when Windows asks. The program is not code-signed, so Windows may warn on first run.
2. **Android:** install Quick Starts on your phone.
3. Double-click the tray icon on the PC, open **Phones**, show the pairing code and scan it with the phone.

The [user guide](docs/user-guide.md) covers the rest. Turn on **Allow the mouse and keyboard** (Control, top right) before using the phone as a touchpad. Both must be on the same network. A sleeping PC cannot be reached. Everything stays on your network: see the [privacy policy](docs/play/privacy-policy.md).

## Build it

Needs the .NET 10 SDK, Flutter, and for Windows the Visual Studio Build Tools with C++.

- Windows: `powershell -ExecutionPolicy Bypass -File scripts\publish-pc.ps1`, then `dist\QuickStarts.exe`
- Android: `cd app; flutter build apk`
- Releasing: [docs/release.md](docs/release.md)

[User guide](docs/user-guide.md) · [Security review](docs/security-review.md) · [Backlog](docs/backlog.md) · [Protocol](docs/protocol.md) · [Design system](docs/design/design-system.md) · [Plugins (v1)](docs/plugins.md) · [Extensions (v2 draft)](docs/extensions.md)

## Checks

- `dotnet test pc\QuickStarts.slnx`
- `cd app; flutter analyze; flutter test`
- `scripts\e2e.ps1 -Actions` runs the phone's client against the published program with throwaway data.
- `scripts\measure.ps1 -IdleSeconds 60` reports memory and idle CPU.

More: [spike results](docs/spikes.md) · [PC feature map](docs/design/pc-feature-map.md)

## Architecture

| Part | Tech | Job |
|---|---|---|
| `QuickStarts.exe` (`pc/QuickStarts.App`) | .NET 10 NativeAOT | tray, network service, start and close; runs as you |
| `QuickStarts.exe --scan` | same program | lists apps and draws icons, then exits |
| Manager (`pc/QuickStarts.Manager`) | WPF | Apps, Control (layout and key bar), Phones, Settings; only while open |
| Credential Provider + small service | C++ / .NET | phone sign-in (planned, after 1.0) |
| `app/` | Flutter | phone client: app drawer and Control |

## Safety rules for development

- The Credential Provider is developed and tested in a virtual machine first. It never hides the normal PIN or password sign-in.
- The phone sends catalogue IDs only, never paths or command lines.
