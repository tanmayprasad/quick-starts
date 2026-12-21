# Product backlog

Scrum. Each sprint ends with a demo, a short retrospective and a re-ordered backlog.

**Definition of Done:** acceptance criteria met; tests pass with no warnings; checked on a real phone; background memory at most 20 MB when idle (`scripts/measure.ps1`); docs and protocol updated.

Status: `[ ]` to do, `[~]` in progress, `[x]` done.

## Sprint 0: prove and design

- [x] S0.1 `git init`, repository layout
- [x] S0.2 Spike: TLS, mDNS, app scan and icons, AOT-safe (see `spikes.md`)
- [x] S0.3 Spike: the same published as NativeAOT (needs Visual Studio Build Tools)
- [ ] S0.4 Spike: Credential Provider unlocking a test VM (needs Build Tools, VirtualBox, Windows image)
- [~] S0.5 Spike: wake and sleep on the laptop (settings checked; live test needs the phone app)
- [x] S0.6 Design tokens and mockups (approved)
- [x] S0.8 Flutter floating shell with sample data (`app/lib/floating`); not yet run on a phone
- [x] S0.7 Protocol draft and backlog

## Sprint 1: connect

- [x] 1.1 As a user I pair my phone by scanning a QR code on the PC, in under a minute.
- [x] 1.2 Unpaired or revoked phones are refused on every endpoint.
- [x] 1.3 As a user I see my PC's apps with their real icons.
- [ ] 1.3b Some game shortcuts only have small icons, which show inside a frame.
- [~] 1.4 The phone finds the PC again after its address changes.
- [ ] 1.5 (parked, see spikes.md) Early wake test from the phone (closes S0.5).

`[~]` here: built, not yet checked on a real phone.

Sprint 1 review: pairing by QR, real icons and reconnect after restart work on the phone. Found and fixed there: pairing was not reloaded after a restart; game icons were blank; one program was listed twice. Still over the memory budget (about 72 MB) until NativeAOT (3.3b).

## Sprint 2: start and close

- [x] 2.1 Tap starts an app, or brings it to the front if running.
- [x] 2.2 Close asks politely; Force close only after confirmation.
- [x] 2.3 Desktop, Store and browser apps all work.
- [x] 2.4 Search and pin from the drawer.
- [x] 2.5 Open apps have their own section below Pinned.

## Sprint 3: PC manager and boot

- [~] 3.1 Add a custom program, shortcut, file, folder or URL; it appears on the phone live.
- [~] 3.2 Hide apps from the phone; set a process-name override.
- [~] 3.3 After a reboot and sign-in the phone connects with no action.
- [ ] 3.3a Install as a Windows service: data in ProgramData and pipes with explicit access rules (both are per-user for now).
- [x] 3.3b Publish service and agent as NativeAOT and re-check the memory budget.
- [~] 3.4 Tray icon: status, Open, Pause remote control, Exit.
- [~] 3.5 Choose Sidebar (default) or Floating bar in Settings; the choice is remembered.

`[~]`: built; waiting for your check. 3.3 uses a per-user startup entry (Settings). Custom apps reach the phone on its next refresh; live push is Sprint 5. Published build idles at about 25 MB, and NativeAOT was done in Sprint 3.5.

## Sprint 3.5: lean and finished Windows app

- [x] One background program instead of two, natively compiled; app scan in a short-lived helper.
- [x] Windows' own network discovery; no polling.
- [~] Manager rebuilt to the mockups with Windows 11 controls (waiting for your check).

| Private memory | Before | After |
|---|---|---|
| Background, idle after full use | 46 MB | 11 MB |
| Manager, Apps page | 49 MB | 35 MB |
| Manager, after every page | - | about 60 MB |
| Manager closed | 0 | 0 |

## Sprint 3.6: identity, help, Play Store readiness

- [~] Logo (preview in `design/logo-preview.png`, waiting for approval before it is applied).
- [x] Version 1.0.0 (code 1); About and Help in both apps.
- [x] Signed release bundle targeting Android 16; Play documents in `play/`; `scripts/release-pc.ps1`.
- [ ] Apply the logo, then install the release build on the phone (needs one new pairing).
- [x] Application ID `com.tmesto.quickstarts`, upload key `CN=tmesto`.
- [x] Repository address: github.com/tanmayprasad/quick-starts.

## Sprint 4: plugins

Separate programs that add choices for one app. Design and research: `plugins.md`.

- [~] 4.1 Prove Steam account switching between two saved accounts.
- [x] 4.2 Plugin contract: `plugins.md` with schemas for the manifest and messages.
- [x] 4.3 Plugin host in the agent, tested with a fake plugin.
- [~] 4.4 Manager: Plugins page to install, enable and remove.
- [~] 4.5 Phone draws a plugin's panel, with a text fallback for unknown parts.
- [x] 4.6 Steam account plugin, helper library and contract checker.

`[~]`: built and tested against made-up Steam accounts; the real switch waits for your test. The plugin runs once per request instead of staying a minute, which is simpler and costs no idle memory.

## Sprint 5: running and groups

- [~] 5.1 See open apps, updated within 2 seconds; switch to or close them.
- [x] 5.2 Create groups on the PC; start or close them from the phone with a result per app.
- [~] 5.3 Changes made on the PC reach the phone by themselves.
- [x] 5.4 Closing quits tray apps (Discord, Steam; a choice per app), and self-updating installs are recognised as open.

`[~]`: built, tested and passing the end-to-end check; waiting for your check on the phone. Live changes use a revision on the existing two-second check instead of a WebSocket, so the PC holds no open connection.

## Sprint 6: power

- [x] 6.1 Lock, restart, shut down with confirmation.
- [ ] 6.2 Sleep and wake (parked). Wake from Modern Standby does not work; options to try are in spikes.md.

## Sprint 7: sign in from the phone

- [ ] 7.1 Enrol: Windows password entered on the PC, fingerprint on the phone. Off by default.
- [ ] 7.2 Unlock and sign in after boot with a fingerprint.
- [ ] 7.3 Wrong key, replayed request and revoked phone all fail.
- [ ] 7.4 One failed Windows sign-in disables phone unlock until re-enrolled.
- [ ] 7.5 PIN and password still work with the service stopped or the provider uninstalled.

## Sprint 8: release

- [~] 8.1 Installer and uninstaller, signed APK. Built; a test copy installs and uninstalls cleanly.
- [x] 8.2 Accessibility and security review, user guide (`security-review.md`, `user-guide.md`).

Sprint 7 is moved after version 1.0.

## Later (not in v1)

Away-from-home access, several Windows users, editing groups on the phone, home-screen widget or quick-settings tile, iOS, auto-update.
