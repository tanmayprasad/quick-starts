# Wire protocol (draft v1)

The single source of truth for phone ↔ PC. Change it in the same commit as the code.

**Built:** `pair`, `status`, `apps`, `running`, `apps/{id}/icon`, `start`, `close`, `pin`, `panel`, `groups`, `power`, `control`. The rest is planned.

## Transport

- HTTPS on port 8770, self-signed ECDSA P-256 certificate. The phone pins its SHA-256 fingerprint.
- Discovery: mDNS `_quickstarts._tcp`, TXT `name`, `id`, `ver`. Manual address as fallback.
- Requests from outside the local subnet are refused.
- JSON, camelCase. Errors: `{ "error": "code", "message": "plain text for the user" }`.

## Pairing

The Manager shows a QR code, valid for 2 minutes and one use:
`{ v, id, name, hosts[], port, pin, secret, mac[] }`

`POST /api/v1/pair` `{ secret, deviceName }` → `{ deviceId, token }`. (A phone key is added at sign-in enrolment, Sprint 7.)

All other calls send `Authorization: Bearer <token>`. The PC stores only a hash of the token. Removing a phone on the PC revokes it.

## Endpoints

Hidden apps are not listed and cannot be started or closed. While remote control is paused on the PC, every paired call returns `423 paused`.

| Method and path | Body | Result |
|---|---|---|
| `GET /api/v1/status` | | `{ name, id, session: "active"｜"signedOut" }` (`locked` and `remotePaused` come later) |
| `GET /api/v1/apps` | | `[{ id, name, kind: "desktop"｜"store"｜"custom", iconHash }]` plus `pinned`, `running`, `category`: `games`, `browsers`, `media`, `chat`, `dev`, `office`, `tools` or `other` (a guess from the app's name and program that the user can change on the PC; older PCs omit it and the phone reads it as `other`)). Also `added` (when the app was added or installed) and `lastUsed` (when the PC last saw it used, from Windows' own record of programs run, what the PC saw open, and what the phone started), both Unix seconds with 0 for unknown or never, and `background` (running with no window, such as an app in the tray). Older PCs omit all three |
| `GET /api/v1/running` | | ids of the apps with a window; asked every 2 s while the phone app is on screen. Header `X-Revision` changes when the PC's apps, pins or groups do, and the phone then reloads them |
| `GET /api/v1/activity` | | `{ running: [ids with a window], background: [ids running with no window] }`, with the same `X-Revision`; asked in place of `/running` by newer phones (an older PC answers 404 and the phone falls back). An app counts as in the tray (`background`) when it is a desktop or added program of this user's, outside the Windows folder and not a Store app, a process of it runs in the user's session, and none of its windows is on the taskbar; Windows services and tasks are not in the drawer's list, so they never show |
| `GET /api/v1/apps/{id}/icon` | | PNG, cacheable by `iconHash` |
| `POST /api/v1/apps/{id}/start` | | `{ result: "started"｜"focused"｜"notFocused" }` |
| `POST /api/v1/apps/{id}/close` | `{ force }` | `{ result: "closed"｜"stillOpen"｜"elevated"｜"notRunning"｜"gameRunning" }`; apps set to quit completely also end their tray program |
| `PUT /api/v1/apps/{id}/pin` | `{ pinned }` | |
| `GET /api/v1/shortcuts` | | `[{ label, keys[], steps? }]`: the one bar of the Control screen, which the user sets in the manager ("Key bar"): only the items switched on, in the user's order, possibly none. One key (`["Esc"]`) is a key, one modifier (`["Ctrl"]`) stays down for the next key, two to four keys are pressed together. An item can also have `steps`: up to ten, each `{ keys: [...] }` (pressed together, as above) `{ text: "..." }` (typed, 1 to 100 characters) or `{ wait: ms }` (50 to 5000: the phone waits, nothing is sent); the phone runs them in order with a 60 ms pause, using the ordinary `k`, `c` and `x` frames, so every frame is checked on the PC as usual. `keys` then repeats the first keys step, for an older phone. Not behind the Control switch. Key names are as in "Control" below. The phone reloads it when `X-Revision` changes. An older PC answers 404 and the phone uses its built-in list |
| `GET /api/v1/layout` | | `{ columns: 6, rows: 16, panels: [{ id, x, y, w, h }] }`: how the user arranged the Control screen in the manager ("Control", Layout). A grid of square cells, 6 columns by 16 rows (from 0); panels never overlap. A PC from before the finer grid sends `columns: 4` and no `rows`, which means 4 columns by 9 rows; the phone draws whatever size it is sent, and a PC scales an older saved layout to the finer grid when it reads it. Every panel is at least 2 rows tall. Panel ids: `pad` (the touchpad, always present, at least 3 by 3), `scroll`, `windows`, `left`, `right`, `keys`, `keyboard`, `lock`, `settings`. A panel that is missing is not drawn. While the phone keyboard is open the phone moves the rows with `keys` and `keyboard` to the bottom. Not behind the Control switch. The phone reloads it when `X-Revision` changes. An older PC answers 404 and the phone draws the original screen (pad 3 wide with `scroll` beside it, `windows`, `left` and `right`, `keys` and `keyboard`) |
| `GET /api/v1/groups` | | `[{ id, name, appIds[] }]` |
| `POST /api/v1/groups/{id}/start`, `/close` | | `[{ appId, name, result, message? }]`; answers when every app has been handled. `409 busy` while the group is already running |
| `POST /api/v1/power` | `{ action: "lock"｜"restart"｜"shutdown" }`; restart and shut down never force apps closed | |
| `GET /api/v1/apps/{id}/panel?ui=1` | | a plugin's panel (`plugins.md`); apps with one have `hasPanel` |
| `POST /api/v1/apps/{id}/panel/actions/{actionId}` | | `{ result: "started"｜"focused"｜"notFocused"｜"done", message? }` |
| `GET /api/v1/unlock/challenge` | | `{ nonce }`, single use, 30 s |
| `POST /api/v1/unlock` | `{ nonce, signature, key }` | `{ result }` |

Group results: `started`, `alreadyOpen`, `done` (the plugin declined, `message` says why), `failed`, `missing` (hidden or gone); closing: `closed`, `notRunning`, `stillOpen`, `elevated`, `gameRunning`. Groups are made on the PC only. A group never force-closes.

The phone only ever names catalogue or group IDs. It cannot send a path or command line.

App calls while nobody is signed in return `409 notSignedIn`.

Waking the PC is not an endpoint: the phone broadcasts a magic packet to the MAC from pairing. It cannot wake a PC in Modern Standby (see `spikes.md`).

## Control (the phone as touchpad and keyboard)

`GET /api/v1/control` upgrades to a WebSocket on the same HTTPS listener, with the same certificate, the same bearer token and the same checks (local network only, throttle, `423 paused`). It is **off until the user turns on "Allow the mouse and keyboard" on the PC** (tray menu or the manager's Settings; the setting is the file `control.flag` in the data folder).

Refusals, which a phone that was refused an upgrade learns by asking the same address with a plain GET: `403 controlOff`, `409 notSignedIn`, `409 busy` (two phones are already connected), `501 noControl`; a plain GET of an allowed PC answers `400 notSocket`.

One JSON object per text frame, at most 1 KB. The phone says `hello` first; anything before that closes the connection.

| Frame | Meaning | Limits the PC enforces |
|---|---|---|
| `{"t":"hello","v":1}` | First frame. The PC answers `{"t":"ready","v":1}`. | version 1 only |
| `{"t":"m","x":3,"y":-2}` | Move the pointer by this much | each of x and y clamped to ±300 |
| `{"t":"b","b":"l"｜"r"｜"m","d":true｜false}` | Button down or up | left, right, middle |
| `{"t":"s","x":0,"y":120}` | Scroll: positive y scrolls the content down, positive x to the right; 120 is one notch | clamped to ±1200 |
| `{"t":"k","k":"Enter","d":true}` | Key down or up | names from a fixed list, never codes |
| `{"t":"x","s":"hello"}` | Type this text (any language; a line end is Enter, a tab is Tab) | 1 to 100 characters, no other control characters |
| `{"t":"c","k":["Ctrl","V"]}` | A shortcut: press in order, release in reverse | 2 to 4 keys, all on the list, else refused whole |
| `{"t":"ping"}` | Keep-alive, sent every 15 seconds | closed after 45 seconds of silence |

Key names: `A`–`Z`, `0`–`9`, `F1`–`F12`, `Esc`, `Tab`, `Enter`, `Backspace`, `Space`, `Delete`, `Insert`, `Left`, `Up`, `Right`, `Down`, `Home`, `End`, `PageUp`, `PageDown`, `Ctrl`, `Alt`, `Shift`, `Win`, `Print`, `Menu`.

Safety: 300 frames a second at most (the rest are dropped); ten unreadable frames close the connection; every button and key still down when the connection ends, or when the setting is turned off, is released. A change to the setting is noticed within two seconds. Windows does not deliver this kind of input to windows running as administrator, to the lock screen, to the sign-in screen or to the UAC prompt, and Ctrl+Alt+Delete cannot be sent.

## Planned (not built)

Shown here so the design stays in one place. None of these exist yet; the phone shows Dock dimmed until it does.

| Feature | Idea | Backlog |
|---|---|---|
| Dock | The phone asks for a screen (`dock.screen.get`) and sends taps back (`dock.action`); built-in screens plus screens that extensions describe. See `extensions.md`. | Sprints 11 and 12 |
