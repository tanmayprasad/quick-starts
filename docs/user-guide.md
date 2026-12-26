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

**Control** (touchpad and keyboard) and **Dock** are planned. They show in the bar, dimmed and marked **Soon**.

Categories are a guess from each app's name and program. If one is wrong, change it on the PC: **Apps**, **Edit**, **Category**.

Closing is polite: an app with unsaved work stays open and the phone offers **Force close**, which loses that work.

After a restart you must sign in on the PC before the phone can reach it. After a shut down the phone cannot turn the PC on.

## Choose what the phone sees (on the PC)
- **Apps:** switch off **On phone** to hide an app. **Add custom app** adds a program, shortcut, file, folder or web address; dragging one onto the window does the same.
- **Groups:** name a group, add apps in the order to start them, and set a wait before any of them.
- **Plugins:** add choices for one app, such as which Steam account to start. A plugin can do anything you can do on this PC, so install only ones you trust.

## Stop remote control
Right-click the tray icon and choose **Pause remote control**. The pause lasts until you resume it, even after a restart. To stop a phone for good, open **Phones** and choose **Remove**.

## If something does not work
| Problem | Try |
|---|---|
| The phone cannot find the PC | Same network, not a guest network. In Windows, the network should be set to **Private**, and the firewall should allow Quick Starts on it. |
| The PC shows as offline | A sleeping or signed-out PC cannot be reached. Laptops with Modern Standby cannot be woken from the phone. |
| An app will not close | It may be waiting for you to save. Apps running as administrator must be closed on the PC. |
| An app stays in the tray | Edit it, and under **Advanced** turn on **Quit completely when closed**. |
| An app never shows as open | Edit it, and under **Advanced** fill in its program name. |

## Update or remove
- **Update:** choose **Exit** from the tray icon, then run the newer setup program. Phones stay paired.
- **Remove:** choose **Exit**, then uninstall **Quick Starts** in Windows Settings, Apps. It asks whether to delete your settings and paired phones too.

## Privacy
Everything stays between your phone and your PC. See the [privacy policy](play/privacy-policy.md).
