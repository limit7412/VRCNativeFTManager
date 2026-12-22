# Migrating from Jerry's

日本語: [jerrys.md](jerrys.md)

## Using Jerry's on the same avatar is not recommended

Using Jerry's Face Tracking Templates on the same avatar as this package is not recommended. Jerry's comes in two kinds: the earlier prefabs driven by VRCFT over OSC, and the 8.0 prefabs driven by VRChat's native Face Tracking. The reason differs between them. This package reports both with a warning in the inspector and at build time.

| Jerry's version | Prefabs | What happens when combined | Warning |
| --- | --- | --- | --- |
| Earlier version (up to 7.x; in 8.0 it moved to the `Deprecated` folder and got " - Deprecated" in its names) | `MA_UE_VRCFT`, `VF_UE_VRCFT` and so on | On an avatar with Use All Tracking Keys, Jerry's does not run and only its synced bits remain | KxNFTM-W-27 |
| 8.0 native version | `VF_FT_UE`, `VF_FT_ARKit`, `VF_FT_SRanipal` and so on | VRCFury adds Jerry's Blendshapes Sets and Parameter Behaviors after this package has run. The toggles, sensitivity and corrections of this package do not apply to those Sets, and both Jerry's and this package end up driving the same shape keys | KxNFTM-W-28 |

The 8.0 row is based on reading the source of Jerry's 8.0.2 and VRCFury, and has not been confirmed in VRChat.

This package does not remove Jerry's for you. Remove the earlier prefabs before uploading if you do not need them, and for 8.0 remove either Jerry's or this package. To keep both a Jerry's version and a version with this package, upload them as separate avatars.

The warnings are based on the prefab names and on the parameters declared by Jerry's FX. They do not appear on an avatar where the prefab was unpacked and renamed and the FX was also rebuilt.

## Differences

The corrections of this package are ported from the FX of Jerry's 7.0.5 (the earlier version), and the table below compares against that 7.0.5. The 8.0 native version takes the same input as this package, VRChat's native Face Tracking, and its corrections have not been compared with this package yet.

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
