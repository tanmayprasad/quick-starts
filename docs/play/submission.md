# Submitting to Google Play

Only you can do these. Check each rule in Play Console: they change.

## Before the first upload
1. Create a developer account (one-time fee, identity check).
2. Create the GitHub repository, publish a Windows release (`scripts/release-pc.ps1`), and set its address in `app/lib/links.dart` and `pc/QuickStarts.Core/Links.cs`.
3. The application ID is `com.tmesto.quickstarts`. It can never change after the first upload.
4. Use the privacy policy's address in the public repository as the policy URL: https://github.com/tanmayprasad/quick-starts/blob/main/docs/play/privacy-policy.md (date and contact are filled in).
5. Back up `%USERPROFILE%\.quickstarts`.
6. `cd app; flutter build appbundle --release` and upload `build/app/outputs/bundle/release/app-release.aab`. Enrol in Play App Signing.

## Testing requirement
A new personal account must run a **closed test with at least 12 testers for 14 days** before it can apply for production.

## Data safety form
- Does the app collect or share user data? **No.** Data goes only between the user's own phone and PC on their network and never reaches the developer.
- Is data encrypted in transit? Yes (HTTPS with a pinned certificate).
- Can users request deletion? Nothing is collected. Uninstall or "Forget this PC" removes local data.

## Permission justification
- `CAMERA`: scan the pairing QR code shown by the PC app. Pairing also works by pasting the code.

## App access (notes for the reviewer)
The app needs a Windows PC running Quick Starts on the same network. To test:
1. On a Windows 10 or 11 PC, download the release from https://github.com/tanmayprasad/quick-starts/releases/latest and run `QuickStarts.exe`. Allow private networks when asked.
2. Double-click the tray icon, open **Phones**, choose **Show pairing code**.
3. In the Android app tap **Scan code**.

Provide a short screen recording as well, since a reviewer may not have a Windows PC.

## Content rating, audience
Tool, not directed at children, no user-generated content, no ads.
