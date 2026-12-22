# Migrating from Jerry's

日本語: [jerrys.md](jerrys.md)

## Using Jerry's on the same avatar is not recommended

Using Jerry's Face Tracking Templates on the same avatar as this package is not recommended. On an avatar with Use All Tracking Keys, Jerry's does not run and only its synced bits remain. If it is still there, the inspector and the build show a warning (KxNFTM-W-27).
This package does not remove Jerry's for you, so remove its prefab before uploading if you do not need it. To keep both a Jerry's version and a native version, upload them as separate avatars.

## Differences

| Item | Jerry's 7.0.5 | This package |
| --- | --- | --- |
| Input | VRCFT over OSC (`FT/v2/*`) | VRChat's native Face Tracking |
| Pupil default | Off | On |
| How emulation combines | Added to the tracked value | Used as a lower bound of the tracked value |
| Limit trees not wired up (three, including Limit Mouth Closed (JawOpen)) | Have no effect | Not ported |
| Smoothing | Yes | No (left to VRChat's interpolation) |
| Sensitivity | Seven continuous values | Two channels (eyes, mouth) in 8 steps, not created by default |

The parameter prefix is `KxNFTM/` and will not change in future versions.
The labels of the menu generated at build time are in English, as in Jerry's. The menu created in the hierarchy from the right-click menu (MA Menu Items) also gets English object names and labels whatever the editor language, and can be reordered and renamed in the hierarchy as with Jerry's.
