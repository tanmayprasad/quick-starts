# Wire protocol (draft v1)

The single source of truth for phone ↔ PC. Change it in the same commit as the code.

**Built:** `pair`, `status`, `apps`, `running`, `apps/{id}/icon`, `start`, `close`, `pin`, `panel`, `groups`, `power`. The rest is planned.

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
| `GET /api/v1/apps` | | `[{ id, name, kind: "desktop"｜"store"｜"custom", iconHash }]` plus `pinned`, `running`, `category`: `games`, `browsers`, `media`, `chat`, `dev`, `office`, `tools` or `other` (a guess from the app's name and program that the user can change on the PC; older PCs omit it and the phone reads it as `other`) |
| `GET /api/v1/running` | | ids of the apps with a window; asked every 2 s while the phone app is on screen. Header `X-Revision` changes when the PC's apps, pins or groups do, and the phone then reloads them |
| `GET /api/v1/apps/{id}/icon` | | PNG, cacheable by `iconHash` |
| `POST /api/v1/apps/{id}/start` | | `{ result: "started"｜"focused"｜"notFocused" }` |
| `POST /api/v1/apps/{id}/close` | `{ force }` | `{ result: "closed"｜"stillOpen"｜"elevated"｜"notRunning"｜"gameRunning" }`; apps set to quit completely also end their tray program |
| `PUT /api/v1/apps/{id}/pin` | `{ pinned }` | |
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

## Planned (not built)

Shown here so the design stays in one place. None of these exist yet; the phone shows Control and Dock dimmed until they do.

| Feature | Idea | Backlog |
|---|---|---|
| Touchpad and keyboard | A low-latency stream of small input messages (move, click, scroll, key) from the phone, applied with `SendInput` in the signed-in user's session. A switch on the PC turns it off. It cannot reach the lock screen or elevated windows. | Sprint 10 |
| Dock | The phone asks for a screen (`dock.screen.get`) and sends taps back (`dock.action`); built-in screens plus screens that extensions describe. See `extensions.md`. | Sprints 11 and 12 |
