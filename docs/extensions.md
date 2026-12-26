# Quick Starts extensions (version 2, draft)

An **extension** adds something to Quick Starts that the phone draws and the PC runs. It is a program in any language. The phone never runs it and never sends it commands: the PC starts it when the phone asks, and the phone only draws what it describes. A new extension therefore needs no phone update.

> **Status:** this is the design for version 2. Today only the first surface, **app options**, is built (as version 1 "plugins": see [`plugins.md`](plugins.md)). Each part below says whether it is built. Do not publish a version 2 extension yet; the host cannot load it.

## Words used here

| Word | Meaning |
|---|---|
| **Extension** | The package: a `.qsext` file with a manifest and a program. |
| **App options** | A small panel an extension shows before an app starts, such as which Steam account. Built (version 1). |
| **Dock screen** | A page an extension adds to Dock mode, such as system stats. Planned (Sprint 12). |
| **Keyboard page** | A page of keys or macros for Control mode. Later; not in this version. |

Use these words in your own documentation, so users meet one name for one thing.

## What an extension can add

| Surface | Where the user sees it | Runs when | Status |
|---|---|---|---|
| App options (`appPanels`) | A sheet when starting a matching app | The user taps the app, and again for each choice | Built (as version 1) |
| Dock screen (`dockScreens`) | A page to swipe to in Dock | The screen is on the phone | Planned |
| Keyboard page | A page in Control mode | - | Later |

An extension may add several surfaces. The user installs, switches on and removes it on the PC only.

## Package

A `.qsext` file is a zip with `manifest.json` at its top and the program beside it. (`.qsplugin` version 1 files still install; the host reads them as one app-options contribution.) Schema: [`extension-manifest.schema.json`](extension-manifest.schema.json).

```json
{
  "id": "example.system-stats",
  "name": "System stats",
  "publisher": "Your name",
  "version": "1.0.0",
  "apiVersion": 2,
  "minHostVersion": "1.1.0",
  "run": "stats.exe",
  "args": [],
  "contributes": {
    "dockScreens": [
      { "id": "stats", "title": "PC stats", "icon": "chart", "refreshSeconds": 2, "lifetime": "whileVisible" }
    ]
  },
  "permissions": ["Read processor and memory use"]
}
```

| Field | Rules |
|---|---|
| `id` | Lower case letters, digits, `.` and `-`; at most 60. Never changes. Put your own name first (`yourname.thing`). |
| `name`, `publisher`, `version` | Shown to the user as written. The publisher is not checked: users decide whether they trust it. |
| `apiVersion` | `2`. Changes only when something would break an existing extension. |
| `minHostVersion` | Optional. The PC refuses to install on an older Quick Starts and says why. |
| `run`, `args` | The program inside the package (relative path) and its arguments. |
| `contributes` | At least one of `appPanels`, `dockScreens`. Unknown keys are ignored. |
| `permissions` | Plain sentences shown before install ("Change which account Steam signs in with"). **Not enforced**: the extension runs with the user's rights. |

`appPanels` entries have `matches` exactly as in version 1: each is one of `program` (the file the app's shortcut starts), `scheme` (such as `steam`) or `appId`.

`dockScreens` entries (at most 10):

| Field | Meaning |
|---|---|
| `id` | Lower case; unique within the extension. The phone and PC refer to the screen by it. |
| `title` | Shown on the phone, at most 30 characters. |
| `icon` | A name from [Icons](#icons). Unknown names show no icon. |
| `refreshSeconds` | How often the phone asks for the screen again while it is visible: 0 (only on opening and after an action) or 2 to 3600. Below 2 is raised to 2. |
| `lifetime` | `perRequest` (default): the PC starts the program for each request and lets it exit. `whileVisible`: the PC keeps one program running while this screen is visible on the phone, and ends it a few seconds after the screen is left. Use it when starting the program is slow or it keeps readings between requests. |

## Messages

JSON-RPC 2.0 over standard input and output, one message per line, UTF-8. **Print nothing else to standard output**; use standard error for logs. The PC sends `initialize` first.

| Method | Params | Result | Limit |
|---|---|---|---|
| `initialize` | `{ apiVersion, host: { version }, surfaces: ["appPanels", "dockScreens"] }` | `{ apiVersion }` (the version you speak, 1 or 2) | 5 s |
| `panel.get` | `{ app: { name, id, target }, uiVersion }` | `{ panel }` | 10 s |
| `panel.action` | `{ app, actionId }` | `{ launch, message? }` | 60 s |
| `dock.screen.get` | `{ screenId, uiVersion }` | `{ screen }` | 5 s |
| `dock.action` | `{ screenId, actionId, value? }` | `{ message?, refresh? }` | 30 s |

- `panel.*` are exactly as in version 1: with `launch: true` the PC then starts the app; an extension prepares and never launches.
- `dock.action` is sent for a `tile`, `button`, `toggle` or `slider` the user used. `value` is a number for a slider and a boolean for a toggle. With `refresh: true` the phone asks for the screen again at once; `message` is shown on the phone.
- Report a problem as a JSON-RPC `error` with a `message` written for the user. The phone shows it; nothing else about the error leaves the PC.
- A reply over 256 KB is refused. A request that exceeds its limit counts as failed and the program is ended.
- `uiVersion` is the newest set of parts the phone can draw (see below). Parts newer than that are replaced by `fallback`.

## The parts the phone can draw

Panels and dock screens share one vocabulary. The phone ignores fields it does not know and shows the `fallback` text for a part type it does not know, so you can use new parts without breaking older phones.

**Panel** (app options): `{ title, text?, fallback?, items[] }`. At most 50 items. Parts: `choice`, `button`, `toggle`, `message`, as in [`plugins.md`](plugins.md#panel).

**Screen** (dock):

```json
{
  "title": "PC stats",
  "fallback": "Update Quick Starts on the phone to see this screen.",
  "columns": 4,
  "items": [
    { "type": "value", "label": "Processor", "value": "18%", "progress": 0.18, "span": 2 },
    { "type": "value", "label": "Memory", "value": "6.7 of 16 GB", "progress": 0.42, "span": 2 },
    { "type": "tile", "id": "taskmgr", "label": "Task Manager", "icon": "chart", "span": 2 },
    { "type": "slider", "id": "vol", "label": "Volume", "min": 0, "max": 100, "step": 5, "value": 60, "span": 2 }
  ]
}
```

`columns` is 2 to 6 (default 4). Every item may have `span` (1 to `columns`, default 1). At most 60 items.

| Part | Fields | Notes |
|---|---|---|
| `tile` | `id`, `label`, `detail?`, `icon?`, `confirm?` | A button drawn as a tile. Sends `dock.action`. |
| `button` | `id`, `label`, `confirm?` | A plain button. Sends `dock.action`. |
| `toggle` | `id`, `label`, `current` | `current` is the state now. Sends `dock.action` with `value`. |
| `slider` | `id`, `label`, `min`, `max`, `step?`, `value` | Sends `dock.action` with `value` when released. |
| `value` | `label`, `value`, `progress?` (0 to 1), `detail?` | Shows a reading. No action. |
| `section` | `label` | A heading for the items after it. |
| `message` | `text` | Plain text. |

`confirm` is a sentence the phone asks before sending the action. All text is plain text: no HTML, no links, no images. Use `id` values that stay the same between replies. The PC accepts only an `id` from the screen it last sent for that phone.

### Icons

`play`, `pause`, `next`, `previous`, `volume`, `mute`, `mic`, `camera`, `light`, `lock`, `power`, `home`, `music`, `chart`, `folder`, `globe`, `game`, `chat`, `settings`, `refresh`. More are added within a version; an unknown name simply shows no icon.

## Running it

- Per request (default): the program starts, receives `initialize` and one request, and is closed. It must answer within the limit and exit when its input closes.
- `whileVisible`: one program, many requests, until the screen is left. Keep no state you cannot lose; the PC may restart you at any time. Answer `dock.screen.get` quickly: the phone shows the last result until the new one arrives.
- Nothing runs while the phone is not looking: no background polling by the PC for hidden screens, so an extension adds no idle memory.
- You run as the signed-in user. You are not sandboxed.

## Safety

- Installed and switched on only on the PC, after a warning that names the publisher and lists `permissions`.
- **An extension can do anything the user can do on the PC.** Say honestly what yours does in `permissions`, and ask for nothing you do not use.
- The hash of every file is recorded; a changed extension is not run until installed again.
- The phone can only name a screen or action by `id`. It cannot send a path, a command line or free text to your program, except a slider or toggle `value`. Treat every value as untrusted and check its range.
- Do not collect, send or store anything about the user without telling them in your own description.

## Compatibility

- Ignore fields you do not know, in every message.
- Within version 2, changes only add things. Anything that would break an extension raises `apiVersion`, and the host keeps loading older versions for as long as it can.
- To support both a host that speaks 1 and one that speaks 2, answer `initialize` with the version you will use that is not above the one you were sent.

## Writing one

1. Write a program that reads one JSON line at a time from standard input and answers on standard output.
2. Write the manifest and zip both into a `.qsext`. (`scripts\pack-plugin.ps1` does this for version 1; a version 2 packer comes with Sprint 12.)
3. Check it with the extension checker (`tools/PluginCheck`; version 2 support comes with Sprint 12).
4. Install it from the manager's **Extensions** page (called **Plugins** until Sprint 12), or drop the file on the window.

A complete exchange for the example above (a `whileVisible` screen):

```text
PC  -> {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"apiVersion":2,"host":{"version":"1.1.0"},"surfaces":["appPanels","dockScreens"]}}
EXT -> {"jsonrpc":"2.0","id":1,"result":{"apiVersion":2}}
PC  -> {"jsonrpc":"2.0","id":2,"method":"dock.screen.get","params":{"screenId":"stats","uiVersion":2}}
EXT -> {"jsonrpc":"2.0","id":2,"result":{"screen":{"title":"PC stats","columns":4,"items":[{"type":"value","label":"Processor","value":"18%","progress":0.18,"span":2}]}}}
```

A minimal program in Python (replace the fixed number with a real reading):

```python
import json, sys

for line in sys.stdin:
    request = json.loads(line)
    method, params = request.get("method"), request.get("params", {})
    if method == "initialize":
        result = {"apiVersion": 2}
    elif method == "dock.screen.get":
        result = {"screen": {"title": "PC stats", "columns": 4, "items": [
            {"type": "value", "label": "Processor", "value": "18%", "progress": 0.18, "span": 2}]}}
    else:
        print(json.dumps({"jsonrpc": "2.0", "id": request.get("id"),
                          "error": {"code": -32601, "message": "Not supported."}}), flush=True)
        continue
    print(json.dumps({"jsonrpc": "2.0", "id": request.get("id"), "result": result}), flush=True)
```

## Checklist before you share one

- The manifest validates against the schema, and `id` will never change.
- Every `id` in a panel or screen is stable, and every `dock.action` checks its `id` and `value`.
- It answers within the limits, prints nothing else to standard output, and exits when its input closes.
- It works with a phone that only knows older parts (check the `fallback` text).
- `permissions` says what it really does.
- It uses the names in [Words used here](#words-used-here).

## Where this fits

| Part of Quick Starts | Extensions' role |
|---|---|
| App drawer and start | App options appear before a matching app starts |
| Open apps and groups | None; groups run the same app options |
| Control (touchpad and keyboard) | None yet; keyboard pages are possible later |
| Dock | Dock screens sit beside the built-in ones (clock, media, volume, pinned apps) |
| Search | Not yet: extensions cannot add search results |
