# Quick Starts plugins (version 1)

> **Draft v2:** [`extensions.md`](extensions.md) describes where this is going (app options plus dock screens). Version 1 plugins keep working unchanged.

A plugin adds choices for one app, such as which Steam account to start. It is a program in any language. The PC runs it only when the phone asks, and the phone draws what it describes, so a new plugin needs no phone update.

## Package

A `.qsplugin` file is a zip with `manifest.json` at its top and the program beside it. Schema: [`plugin-manifest.schema.json`](plugin-manifest.schema.json).

```json
{ "id": "quickstarts.steam", "name": "Steam accounts", "publisher": "tmesto", "version": "1.0.0",
  "apiVersion": 1, "run": "SteamPlugin.exe", "args": [],
  "matches": [ { "program": "steam.exe" }, { "scheme": "steam" } ],
  "permissions": [ "Change which account Steam signs in with" ] }
```

`matches` entries are one of `program` (the file the app's shortcut starts), `scheme` (address shortcuts such as `steam://`) or `appId`.

## Messages

JSON-RPC 2.0 over standard input and output, one message per line, UTF-8. For each request from the phone the PC starts the program, sends `initialize`, sends one request, closes its input and lets it exit. Do not print anything else to standard output.

| Method | Params | Result | Time limit |
|---|---|---|---|
| `initialize` | `{ apiVersion }` | `{ apiVersion }` | part of the call |
| `panel.get` | `{ app: { name, id, target }, uiVersion }` | `{ panel }` | 10 s |
| `panel.action` | `{ app, actionId }` | `{ launch, message? }` | 60 s |

With `launch: true` the PC then starts the app as usual: a plugin prepares, it does not launch. Report a problem as a JSON-RPC `error` with a `message` meant for the user. Replies over 256 KB are refused.

## Panel

```json
{ "title": "Choose a Steam account", "text": null, "fallback": "Update the phone app.",
  "items": [ { "type": "choice", "id": "1", "label": "Name", "detail": "login", "current": true, "confirm": null } ] }
```

Item types: `choice`, `button`, `toggle` (`current` is its state), `message` (`text`). `confirm` asks the user before the action is sent. At most 50 items. A phone that does not know a type shows `fallback`. The PC accepts only an `id` from the panel it last sent.

## Compatibility

Ignore fields you do not know. Within version 1 changes only add things; anything that would break a plugin raises `apiVersion`.

## Safety

- Installed and switched on only on the PC, after a warning that names the publisher as the plugin states it.
- **A plugin runs with the user's rights.** `permissions` is shown to the user and is not enforced.
- The hash of every file is recorded. A changed plugin is not run until installed again.

## Writing one

.NET: include [`plugins/sdk/Plugin.cs`](../plugins/sdk/Plugin.cs) and answer the two methods; see [`plugins/steam`](../plugins/steam). Package with `scripts\pack-plugin.ps1 plugins\steam`, check with `dotnet run --project tools/PluginCheck -- <file.qsplugin>`, install from the manager's **Plugins** page (or drop the file on the window).

## The Steam account plugin

Lists the accounts Steam has saved (it reads no password). The account already signed in: just brought to the front. Otherwise: closes Steam, selects the account, then Steam is started. If Steam is set to ask which account to use (`AlwaysShowUserChooser` in `config.vdf`), the plugin turns that off, or the choice would be ignored; turn it back on in Steam's settings. It refuses while a game is running and keeps a copy of `loginusers.vdf` as `loginusers.vdf.quickstarts-backup` before changing it. Valve does not document this, so a Steam update could break it.

## How to integrate them

| Approach | Used by | Verdict |
|---|---|---|
| Libraries loaded into the host | PowerToys Run (from memory, not covered by the searches) | No. A native build cannot load them, a crash takes the host down, and host changes break plugins. |
| **Separate program, JSON-RPC over standard input and output** | Flow Launcher, MCP servers | **Yes.** Any language, isolated, runs only when needed, no network port. |
| Separate program on a local WebSocket | Stream Deck | Not now: another listener to secure. |
| WebAssembly sandbox | Extism | Not now: the Steam plugin needs the registry and process control, and granting those removes the protection. |

## Sources

[Stream Deck manifest](https://docs.elgato.com/streamdeck/sdk/references/manifest/), [Stream Deck plugin protocol](https://docs.elgato.com/streamdeck/sdk/references/websocket/plugin/), [MCP lifecycle](https://modelcontextprotocol.io/specification/2025-06-18/basic/lifecycle), [Flow Launcher plugin example](https://github.com/Garulf/MC-Multi-Launcher/pull/14), [Adaptive Cards renderer rules](https://learn.microsoft.com/en-us/adaptive-cards/rendering-cards/implement-a-renderer), [WebAssembly sandbox limits](https://hidekazu-konishi.com/entry/webassembly_outside_the_browser.html). Taken from search summaries, not the full pages.
