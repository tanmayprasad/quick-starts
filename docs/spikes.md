# Sprint 0 spike results

## Service basics: passed (trimmed build, not yet NativeAOT)

`spikes/Spike.Service`, run on the target laptop:

| Check | Result |
|---|---|
| App scan (`shell:AppsFolder`) | 200 entries in 0.6–0.7 s |
| Icons at 96 px to PNG, without GDI+ | 200/200, 1.3 MB, 3.5–7 s → load lazily and cache on disk |
| TLS with pinned self-signed certificate | works |
| mDNS advertise and discover | works (same machine; phone not yet tested) |
| Idle private working set, Kestrel + mDNS | 15 MB |

Notes:
- The scan returns everything in the Applications folder, so the catalogue needs a filter for uninstallers, help and web links.
- Trimming warns about `Common.Logging`, a dependency of the mDNS library. That path reads logging config by reflection and is not used. Recheck under NativeAOT.

## Wake and sleep: does not work from Modern Standby (parked)

Laptop: Modern Standby (S0) and hibernate, no S3. Wired Realtek adapter armed for magic packets; Wi-Fi disconnected.

| Tried | Result |
|---|---|
| Magic packet from the phone | arrives at the wired adapter and is correct, but does not turn the screen on |
| Asking the service over HTTPS to turn the screen on | service and agent are frozen for the whole standby; the request arrives only as the PC resumes, and `SendInput` is refused |
| Power request "execution required" in both (Windows accepted it) | still frozen |

Not tried: magic packet from **hibernate** (no hibernate was logged in the test).

Ideas for later:
- Test hibernate + magic packet (`shutdown /h`). If it works, the phone's Sleep button hibernates.
- Re-test with the service installed as a real Windows service (session 0), which standby treats differently. It still could not turn the screen on by itself.
- Phone "Sleep" locks the PC and blanks the screen without entering standby, so waking is instant.

## Not yet run

NativeAOT publish and Credential Provider: both need tools that are not installed.
