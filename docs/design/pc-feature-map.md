# PC app: feature map

Every thing the Quick Starts PC program does or shows, where it is today, and where the redesign puts it. Built from the code (`MainWindow.xaml` and the page files, the dialogs, `Tray.cs`, `Program.cs`). Keyboard: Ctrl+1 to Ctrl+7 open the pages in order; Ctrl+F opens Apps and focuses the search box.

**Frequency:** D = daily, W = now and then, S = set once.

## Today and tomorrow

| # | Feature | Used | Today | Redesign |
|---|---|---|---|---|
| 1 | Show the apps the phone will see (name, source, icon) | D | Apps | **Apps** |
| 2 | Switch an app on or off for the phone ("On phone") | W | Apps, switch per row | **Apps**, same |
| 3 | Pin an app to the top on the phone | W | Apps, pin button per row | **Apps**, same |
| 4 | Edit an app (name, target, category, arguments, folder, quit completely, program name, remove if custom) | W | App dialog from Apps | **Apps**, same dialog |
| 5 | Search apps (Ctrl+F) | D | Apps, search box | **Apps**, search box |
| 6 | Filter All / Added by you / Hidden (with counts) | W | Apps, chips | **Apps**, chips |
| 7 | Add a custom app (program, file, folder, address) | W | Apps, button | **Apps**, **Add** menu |
| 8 | Pin from Start | S | Apps, button | **Apps**, **Add** menu |
| 9 | Scan again | S | Apps, button | **Apps**, **Add** menu |
| 10 | Drag a program onto the window to add it | W | Apps, window-wide, hint at the bottom | **Apps**, same |
| 11 | Empty, scanning, no-result, nothing-hidden states | W | Apps | **Apps**, same |
| 12 | Groups: list, new, edit (name, ordered apps), delete | W | Groups page | **Apps**, second tab **Groups** |
| 13 | Key bar: show or hide each key or shortcut on the phone | S | Key bar page | **Control**, section **Key bar** |
| 14 | Key bar: add, edit (multi-step), reorder, delete | S | Key bar page, Shortcut dialog | **Control**, **Key bar** |
| 15 | Key bar: Show all, Hide all, Restore the original | S | Key bar page | **Control**, **Key bar** menu |
| 16 | Key bar: preview of the phone's bar | S | Key bar page | **Control**, shown beside the layout |
| 17 | Control layout: order and on/off of the phone's blocks (new) | S | none | **Control**, section **Layout** |
| 18 | Allow the mouse and keyboard (off by default; `control.flag`) | S | Settings and tray | **Control**, top of the page; tray |
| 19 | Pair a phone: show the pairing code (QR), copy as text | S | Phones | **Phones** |
| 20 | Paired phones: list, remove | W | Phones | **Phones** |
| 21 | Let paired phones connect (pause) | W | Settings and tray | **Phones**, beside the phones; tray |
| 22 | Plugins: list, permissions, changed-files warning, remove | S | Plugins page | **Settings**, section **Plugins** |
| 23 | Install a plugin | S | Plugins page | **Settings**, **Plugins** |
| 24 | Start with Windows | S | Settings | **Settings**, section **This PC** |
| 25 | Navigation style: Sidebar or Floating bar | S | Settings | **Settings**, **This PC** |
| 26 | About: version, publisher, computer name, port | S | Settings | **Settings**, **About** |
| 27 | Project page, Licences, Open data folder | S | Settings | **Settings**, **About** |
| 28 | Help: get started, what the phone sees, Control, if something does not work | S | Help page | **Settings**, **Help** (and a "?" in every page header) |
| 29 | "Quick Starts is not running" banner with Start it | W | Banner above every page | **Status chip** in the title bar (Running / Paused / Not running) with the one fix |
| 30 | Connection status text in the sidebar footer | W | Sidebar footer | **Status chip** |
| 31 | Light and dark theme (follows Windows) | S | automatic | same |
| 32 | Tray icon: tooltip with state (paused, phone controlling), Open, Allow the mouse and keyboard, Pause phone access, Exit (also closes the window) | D | Tray | **Tray**, same items, wording matched to the pages |
| 33 | Starts in the background at sign-in (when "Start with Windows" is on) | S | Settings | same |

## Things the phone shows that come from these pages
Hidden and pinned apps, groups, categories (from Start menu folders or the Edit dialog), the key bar, the control switch, the pause, and (new) the layout of the Control screen. The phone-only settings (pointer speed, acceleration, haptics, palm and edge guard, Windows bar sensitivity) stay on the phone.

## What the redesign changes
- **Four homes instead of seven pages:** Apps (with Groups), Control (switch, Layout, Key bar), Phones (pairing, who is paired, the connect switch), Settings (This PC, Plugins, Help, About).
- **Nothing is removed.** Every row above has a place after the redesign.
- **One status chip** replaces the banner and the footer text.
- **One Add menu** replaces three loose buttons on Apps.
- **The two switches** that control what a phone may do move next to what they affect: the connect switch to Phones, the mouse-and-keyboard switch to Control.

## Added in the redesign
| Feature | Where |
|---|---|
| Sort the app list by Name, Source or Added (default newest first; PC only) | **Apps** |
| Added date column | **Apps** |
| Every program quits completely by default | App Edit dialog |
| Control layout grid: move and resize panels, 4 columns | **Control**, Layout |
| Scroll bar and keyboard pill as panels | **Control**, Layout |
| Live key bar | **Control**, Key bar |
| Record a shortcut; Keys, Text and Wait steps; Common shortcuts | **Control**, Key bar, Add menu |
