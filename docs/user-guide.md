# Quick Starts user guide

By tmesto. Start and close apps on your Windows PC from your Android phone, over your home network.

## What you need
- Windows 10 or 11, 64-bit.
- An Android phone on the same network as the PC (not a guest network).

## Set up
1. **On the PC**, run `QuickStarts-<version>-setup.exe`. It installs for you only and needs no administrator approval. Leave **Start Quick Starts when I sign in** ticked.
   - The program is not code-signed, so Windows may say "Windows protected your PC". Choose **More info**, then **Run anyway**, only if you downloaded it from the project's releases page.
2. When Windows Firewall asks, allow **private networks** only.
3. **On the phone**, install Quick Starts.
4. Double-click the Quick Starts icon in the PC's tray, open **Phones** and choose **Show pairing code**.
5. On the phone, tap **Scan code**. The code works once and lasts two minutes.

## Use the phone
| To | Do |
|---|---|
| Start an app, or bring it to the front | Tap it |
| Close or pin an app | Hold it |
| See what is open | The **Open** chip above the apps; tap an app to switch to it, or its cross to close it |
| Find an app or an option | The round **search** button: type part of a name, or of an option such as "lock" or "sort" |
| Show only some apps | The chips above the apps: **Pinned**, **Open**, and categories such as **Games** (the number is how many) |
| Sort, or show only Store or desktop apps | The button at the right of the chips |
| Start several apps at once | Tap a group above the apps |
| Close a group's apps | Hold the group |
| Wake, reconnect, lock, restart, shut down, About, forget this PC | The **menu** button at the top left, then confirm |

**Dock** is planned. It shows in the bar, dimmed and marked **Soon**.

Categories are a guess from each app's name and program. If one is wrong, change it on the PC: **Apps**, **Edit**, **Category**.

Closing is polite: an app with unsaved work stays open and the phone offers **Force close**, which loses that work.

After a restart you must sign in on the PC before the phone can reach it. After a shut down the phone cannot turn the PC on.

## Use the phone as a touchpad and keyboard
Control is **off until you turn it on at the PC**: right-click the tray icon and choose **Allow the mouse and keyboard**, or switch it on in the manager's **Settings**. Then open **Control** in the bar on the phone.

| To | Do |
|---|---|
| Move the pointer | One finger on the pad |
| Click | Tap, or press **Left click** |
| Right-click | Tap with two fingers, or press **Right click** |
| Scroll | Two fingers, or slide on the **Scroll** strip beside the pad |
| Switch windows | Slide along the **Windows** bar under the pad: right for the next window, left for the previous one. Windows shows its own switcher on the PC; lifting your finger picks the window you stopped on |
| Drag | Tap, then touch again and move (or hold **Left click** and move) |
| Type | The keyboard button at the right end of the bottom bar. Backspace and Enter work |
| Esc, Tab, arrows, Ctrl+C, Alt+Tab and so on | **The bar** just above the keyboard: one row of keys and shortcuts, which you choose on the PC |
| Hold Ctrl, Alt, Shift or Win for the next key | If you switched them on, tap one in the bar; it lets go after one key |
| Freeze the pad, or open the settings | The lock and gear buttons beside **Right click** |

**You choose what is in the bar on the PC**, not on the phone: open Quick Starts on the PC and choose **Key bar**. Each key and shortcut has a switch (**Show on phone**); **Show all** and **Hide all** are above the list, and **Add a key or shortcut** makes your own (hold nothing for a single key, or hold Ctrl, Alt, Shift or Win and choose a key). A button can have **several steps**: choose **Add step** and pick keys or text to type, for example Win+R, then type `notepad`, then Enter. The live bar above the list shows the bar as the phone will draw it. Choose **Add**, then **Record a shortcut** to press the keys on the PC's keyboard instead of ticking boxes; a step can also be a **Wait**. Switch everything off and the phone shows no bar, only the keyboard button. The phone shows a change within a couple of seconds.

**Settings** (the menu at the top left of the phone, or the gear beside the click buttons) hold pointer speed and acceleration, tap to click, natural scrolling, **scroll sensitivity** (how far a page moves for the same finger movement, from 0.5× to 3×), **ignore palms**, **ignore the screen edges**, the Windows bar (on or off, and how far your finger travels per window), and haptic feedback: on or off, light or strong, whether to feel a touch, movement and scrolling, and a **Try it** row so you can feel each effect. They are kept on the phone. The lock button freezes the pad while you hold the phone.

Limits: Windows does not let Quick Starts control windows that run as administrator, the lock screen, the sign-in screen or the UAC prompt, and Ctrl+Alt+Delete cannot be sent. The phone stops controlling when you leave the Control screen or close the app, and the tray icon says when a phone is controlling.

## Choose what the phone sees (on the PC)
- **Apps:** switch off **On phone** to hide an app. **Add custom app** adds a program, shortcut, file, folder or web address; dragging one onto the window does the same.
- **Groups:** name a group, add apps in the order to start them, and set a wait before any of them.
- **Plugins:** add choices for one app, such as which Steam account to start. A plugin can do anything you can do on this PC, so install only ones you trust.

## Stop remote control
Right-click the tray icon and choose **Pause phone access**. The pause lasts until you resume it, even after a restart. To stop a phone for good, open **Phones** and choose **Remove**.

## If something does not work
| Problem | Try |
|---|---|
| The phone cannot find the PC | Same network, not a guest network. In Windows, the network should be set to **Private**, and the firewall should allow Quick Starts on it. |
| Control says it is off | Turn on **Allow the mouse and keyboard** in the tray menu or the manager's Settings. |
| The PC shows as offline | A sleeping or signed-out PC cannot be reached. Laptops with Modern Standby cannot be woken from the phone. |
| An app will not close | It may be waiting for you to save. Apps running as administrator must be closed on the PC. |
| An app stays in the tray | Every program quits completely when closed from the phone. If one still stays, or you want one to keep running, open Edit for it and check **Quit completely when closed** under Advanced. |
| An app never shows as open | Edit it, and under **Advanced** fill in its program name. |

## Update or remove
- **Update:** choose **Exit** from the tray icon, then run the newer setup program. Phones stay paired.
- **Remove:** choose **Exit**, then uninstall **Quick Starts** in Windows Settings, Apps. It asks whether to delete your settings and paired phones too.

## Privacy
Everything stays between your phone and your PC. See the [privacy policy](play/privacy-policy.md).

## The Control layout
On the PC, open **Control** (the mouse and keyboard switch is at the top right; **Layout** and **Keys** are its two tabs) and arrange the phone's screen on a grid of square cells (6 columns by 16 rows; a layout saved on the older, coarser grid is scaled up when it is read): drag a panel to move it, pull its corner to resize it, or select it and use the arrow keys (Shift and arrows resize, Delete removes). The touchpad, scroll bar, Windows bar, left and right click, key bar, keyboard pill, lock and settings buttons are panels; the ones you leave off the grid are not drawn. The drawing of the phone beside the grid shows the result. Your changes are a draft: the phone does not change until you press **Save** (or Ctrl+S), and **Discard** goes back to what was saved. Closing the window with unsaved changes asks first. **Restore the original layout** puts the original panels in the draft. Once saved, the phone follows within a few seconds.

On the **Keys** tab, keys on the bar are listed first (drag the grip to reorder) and the ones kept but switched off follow. **Edit** (the pencil) opens the key; **Delete** is inside it, and an **Undo** bar stays for eight seconds.

## Sorting the app list
On the Apps page, click Name, Source or Added to sort, or use **Sort**. The default is the date the app was added, newest first. Sorting only changes this list, not the phone.

## Finding keys, and folding the side panel
Under Control, **Add**, then **Find a key or shortcut** searches every key and shortcut the PC can press (try *paste*, *ctrl v* or *f5*); select one or several and press Add. The search box above your list narrows the keys you already have. The side panel folds to a row of icons with the button at its top, or with Ctrl+B, and remembers its state.

## Open apps, the tray, and sorting the drawer
The **Open** filter of the app drawer lists the apps open on the PC with a window, and the apps running in the tray with no window (marked "In the tray"; tap to bring one forward, Close to quit it). Windows' own background tasks are not listed: only apps from your own list.

The sort button offers **A to Z**, **Recently used** and **Recently added**. Recently used counts what you opened on the PC as well as from the phone (the PC reports it); apps never used come last. With A to Z the Pinned and Open rows sit above the list; with the other orders the list itself is the order, with pinned and open apps in their place.
