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
- [~] 3.4 Tray icon: status, Open, Pause phone access, Exit.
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

- [x] 8.1 Installer and uninstaller, signed APK. Published as GitHub release v1.0.0 on 2026-12-21.
- [x] 8.3 Version 1.1.0 (code 2), GitHub release v1.1.0 on 2026-12-27: Control layout grid with Save and Discard, key search and shortcut steps, pointer acceleration and scroll sensitivity, landscape Control, tray apps in the Open filter, Recently used and Recently added sorting, the redesigned PC window.
- [x] 8.2 Accessibility and security review, user guide (`security-review.md`, `user-guide.md`).

Sprint 7 is moved after version 1.0.

## Sprint 9: new phone layout (after 1.0)

Goal: make room for Control and Dock, and make the app drawer easier to use. Demo reviewed first (canvas "Quick Starts: new phone layout demo").

- [x] 9.1 Bar: Apps, Control, Dock. Running apps are the **Open** filter inside Apps. The PC tab is gone.
- [x] 9.2 PC options (Wake, Reconnect, Lock, Restart, Shut down, About, Forget) in a menu at the top left; no edge swipe, so it never fights Android's back gesture. Forget is last, on its own.
- [x] 9.3 Control and Dock shown dimmed with a Soon mark; tapping explains. Nothing unfinished can be used.
- [x] 9.4 Search finds apps and options, in a field above the filters; results filter the grid in place.
- [x] 9.5 Chips with counts (All, Open, Pinned, then categories); empty ones hidden. Sort and type live in one menu that shows the current choice and is remembered.
- [x] 9.6 Categories: the PC guesses (`AppCategory.cs`); the user can change it in the manager (Apps, Edit, Category).
- [x] 9.7 Extension format draft: `docs/extensions.md`.
- [x] 9.8 Checked on a real phone (S25 Ultra, 2026-12-27) against the new PC build: bar, menu, search, category chips and the Chat filter work. Not yet tried by hand: Pin from Start, Control and Dock placeholders.
- [x] 9.9 Categories also use the Start menu folder an app's shortcut sits in; **Pin from Start** (Manager, Apps) pins what Windows 11's Start has pinned, read with `Export-StartLayout`.

Left out on purpose: combining filters (for example Open and Games), changing a category from the phone, and one list for Pinned, Open and All apps (an app can show in more than one section). Ask users before changing these.

## Sprint 10: Control

The phone as touchpad and keyboard. Docs: `protocol.md` (Control), `user-guide.md`, `security-review.md`.

- [x] 10.1 Input channel: a WebSocket on the existing listener, small frames, only for a paired and unpaused phone, with a rate limit and a silence timeout.
- [x] 10.2 Move, tap to click, two-finger tap to right-click, two-finger scroll, tap-then-move to drag, left and right buttons, a scroll strip.
- [x] 10.3 Keyboard: the phone's own keyboard, a key bar (Esc, Tab, arrows, Delete, F1 to F12, sticky Ctrl, Alt, Shift, Win), and shortcuts you can add, edit, reorder and remove.
- [x] 10.4 Off until switched on at the PC (tray menu and manager Settings); the tray tip says when a phone is controlling.
- [x] 10.5 Limits in the guide: no administrator windows, lock screen or sign-in screen.
- [x] 10.6 Protection against accidental touches: ignore palms, ignore the screen edges, a dead zone, tap to click off, a pad lock.
- [x] 10.7 Haptic feedback like the Steam Deck's trackpads, with settings to turn it off or make it stronger.
- [x] 10.10 Settings in one place: a Settings screen in the phone's menu (touchpad, window switching, haptics).
- [x] 10.11 Shortcuts are set on the PC (the manager's Shortcuts page, `shortcuts.json`), served by `GET /api/v1/shortcuts`, and shown in a bar above the keyboard with the key bar under it; the phone has no shortcut editor.
- [x] 10.12 A Windows strip beside the scroll strip: sliding steps through windows like Alt and Tab, lifting picks one; sensitivity is a setting.
- [x] 10.13 Haptics use the phone's own click, tick and heavy click (a click was silent with Flutter's lightest effect); the keyboard no longer closes at once.
- [x] 10.14 One bar instead of two rows, chosen on the PC (Key bar page: a switch per key or shortcut, Show all, Hide all); nothing switched on means no bar. The keyboard button is at the bar's end; the Windows bar is horizontal under the pad.
- [x] 10.17 Round 5: PC app rebuilt as four homes (Apps with Groups, Control, Phones, Settings with Plugins, Help, About), one status chip, Add menu, sorting with Added date (default newest first, PC only), every program quits completely by default, Control layout grid with drag and resize and live phone preview, keyboard pill, scroll bar panel, live key bar, shortcut dialog with Record and Wait steps, Common shortcuts menu, phone pointer acceleration. [~] real-device check of the grid and the keyboard pill.
- [x] 10.16 Round 3: ticks closer together (Tick spacing Fine/Normal/Wide, up to 30 a second, Sweep to try it); the pill gives way to the keyboard; shortcuts with several steps (keys and typed text); PC app critique: Phone access settings reworded and ordered, one page layout, bar preview, Help for Control.
- [x] 10.15 Haptics also answer a touch and movement (Feel touch, Feel movement), clicks use the heavy impact that this phone shows clearly, and Settings has a Try it row.
- [~] 10.8 Checked on a real PC and phone: the PC side is checked end to end by `scripts\e2e.ps1 -Control`; touch, haptics and typing need a hand on the phone.
- [ ] 10.9 Keep the screen awake while Control is open (needs a small plugin, for example `wakelock_plus`; not added yet).

Left out on purpose: three-finger swipes, our own on-screen keyboard, macros, per-phone permission, a phone-wide Settings screen.

## Sprint 11: Dock (planned)

The phone as a dock: full screen, landscape, several screens to swipe between, a clear Exit.

- [ ] 11.1 Dock shell: landscape, screen dots, Exit, keeps the screen on (setting).
- [ ] 11.2 Built-in tiles: clock, media controls, volume, PC stats, pinned apps.
- [ ] 11.3 Choose and order screens and tiles on the phone; saved.
- [ ] 11.4 Does not drain the PC: asks for live values only while a screen that shows them is visible.

## Sprint 12: Extensions v2 (planned)

Format: `extensions.md`.

- [ ] 12.1 Host reads v2 manifests (`contributes`); v1 plugins keep working as app options.
- [ ] 12.2 `dock.screen.get` and `dock.action`; refresh rules and `whileVisible` processes.
- [ ] 12.3 New parts (`tile`, `value`, `slider`, `section`) on the phone, with the fallback text for unknown ones.
- [ ] 12.4 Manager: rename Plugins to Extensions; show what each one adds.
- [ ] 12.5 Extension checker updated for v2 (`tools/PluginCheck`).
- [ ] 12.6 Example extension: System stats.

## Later (not in v1)

Away-from-home access, several Windows users, editing groups on the phone, home-screen widget or quick-settings tile, iOS, auto-update.
