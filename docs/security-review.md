# Security and accessibility review, version 1.0.0

A review of our own code by reading it, plus automated checks. It is not an independent audit or a penetration test.

## What protects the PC
- One network listener, HTTPS only. The phone accepts only the certificate fingerprint it saw when pairing.
- Only addresses on the PC's own subnets are answered.
- Every call except pairing needs the phone's 256-bit token; the PC keeps only its hash. Ten failures lock that address for a minute.
- Pairing secrets are random, work once and expire after two minutes.
- The phone sends catalogue IDs and fixed action names, never paths or command lines.
- Request bodies are limited to 4 KB and connections to 64.
- The certificate's key is encrypted with Windows data protection. The manager's pipe accepts only the same user.
- Plugin packages cannot write outside their folder; a plugin whose files changed is not run.
- The phone keeps its token in Android secure storage and excludes the app from backup.

`dotnet list package --vulnerable --include-transitive` reported no known vulnerable packages at the time of release.

## Control: mouse and keyboard from the phone (added after 1.0.0)
- **Off by default.** A phone can control the PC only after the user turns on "Allow the mouse and keyboard" on the PC itself (tray menu or manager). Turning it off ends any open connection within two seconds.
- Same door as everything else: the WebSocket is on the existing listener, behind the local-network check, the token, the throttle and Pause.
- The phone sends key **names** from a fixed list and small clamped numbers; it cannot send key codes, commands, paths or more than 100 characters of text at a time. A shortcut with any unknown key is refused whole.
- Limits on the PC: 300 frames a second, 1 KB a frame, 45 seconds of silence, two phones at once. Ten unreadable frames close the connection.
- **Nothing is left pressed:** every button and key still down when the connection ends, for any reason, is released.
- The tray tip shows "phone controlling" while a connection is open.
- Windows itself stops this kind of input from reaching administrator windows, the lock screen and the UAC prompt, so it cannot be used to answer a security prompt. Ctrl+Alt+Delete cannot be sent.
- Risk that remains: someone holding an unlocked paired phone, with Control switched on, can type on the PC like anyone sitting at it. Switch it off when you do not use it, and remove a lost phone.

## Limits to know
| Limit | Effect |
|---|---|
| A paired phone has full control | Whoever holds the unlocked phone can start and close apps, restart and shut down, and, if Control is on, move the mouse and type. Remove a lost phone on the PC. |
| Programs are not code-signed | Windows warns on first run, and people cannot check who built a download. |
| Plugins run with your rights | Installing one is like installing a program. |
| Programs run as you | If you run Quick Starts as administrator, apps started from the phone are elevated too. Do not. |
| Other devices on the network | They can see the PC's name through network discovery and reach the pairing address, but cannot pair without the secret. |

## Accessibility
- **Phone:** `app/test/accessibility_test.dart` checks each tab and the pairing screen for 48 dp touch targets, labelled controls, text contrast and no overflow at double text size, in light and dark.
- **Windows:** controls have accessible names in the markup. Not yet tried with Narrator or by keyboard alone.
- **Phone:** not yet tried with TalkBack.
