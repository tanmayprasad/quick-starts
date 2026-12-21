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

## Limits to know
| Limit | Effect |
|---|---|
| A paired phone has full control | Whoever holds the unlocked phone can start and close apps, restart and shut down. Remove a lost phone on the PC. |
| **Pause remote control** is not remembered | It is off again after Quick Starts restarts. |
| Programs are not code-signed | Windows warns on first run, and people cannot check who built a download. |
| Plugins run with your rights | Installing one is like installing a program. |
| Programs run as you | If you run Quick Starts as administrator, apps started from the phone are elevated too. Do not. |
| Other devices on the network | They can see the PC's name through network discovery and reach the pairing address, but cannot pair without the secret. |

## Accessibility
- **Phone:** `app/test/accessibility_test.dart` checks each tab and the pairing screen for 48 dp touch targets, labelled controls, text contrast and no overflow at double text size, in light and dark.
- **Windows:** controls have accessible names in the markup. Not yet tried with Narrator or by keyboard alone.
- **Phone:** not yet tried with TalkBack.
