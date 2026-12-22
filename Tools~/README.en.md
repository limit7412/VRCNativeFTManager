# Tools for verification in the client

日本語: [README.md](README.md)

This folder holds tools for checking the items of issue #2 (M0 in-client verification) in the VRChat client.
The folder name ends with `~`, so Unity does not import it.
It is not part of the distributed packages (the VPM zip and the booth zip) either.

The UI of both tools is in Japanese. The labels below are quoted as they appear, with an English gloss.

| Folder | Contents | Check items it is used for |
| ---- | ---- | ---- |
| `ft-sender/` | A script that sends fixed face data to VRChat | 1, 3, 5, 7, 11 to 13 and others where the input values need to be fixed |
| `test-write-layer/` | An editor extension that places an FX layer which keeps writing 0 / 50 / 100 to the same shapes as FT | 1 (how the animator and the FT output are combined) |

## ft-sender: sending face data

Sends a 102-byte blob to the OSC address `/tracking/face/v1`, in the same format as `BinaryFaceDataSender` of VRCFT.
Byte i is the value of the i-th key of `VRCAvatarDescriptor.FaceTrackingKey`, with 0 to 1 quantized to 0 to 255.
The order and the quantization are the same as `UnifiedTrackingData.CopyTo` of VRCFT (master as of 2026-10-29).

It runs on Python 3 with the standard library only. The GUI uses tkinter, which is included in Python from the official Windows installer.

**Stop VRCFT before using it.** When both send, the values alternate and the result cannot be judged.

```
python ft_sender.py                                  # open the GUI
python ft_sender.py --list-presets                   # list the presets
python ft_sender.py --preset a4-jaw-half             # keep sending a preset (stop with Ctrl+C)
python ft_sender.py --set JawOpen=0.5 --set MouthCornerPull=1
python ft_sender.py --sine EyeClosedRight --sine-period 1.5
```

- Write key names as the SDK names (`python ft_sender.py --list-keys`). Writing the common part of a Right and Left pair, such as `MouthCornerPull`, refers to both. `LipFunnel` refers to the four keys (upper, lower, left, right), and `LipSuckUpper` to the upper left and right
- In the GUI, set the value of each key with its slider and start sending with 「送信開始」 (Start sending). 「送信停止」 (Stop sending) stops the packets themselves, so it can reproduce check item 3 (behavior when no data arrives). A key with 「sin」 checked becomes a sine wave with the given period in seconds. Applying a preset and 「すべて 0」 (All 0) also clear the sine checkboxes
- The default destination is `127.0.0.1:9000` (VRChat's OSC receive port). Use `--host` and `--port` to change it
- Run the tests with `python -m unittest test_ft_sender`

VRCFT sends this blob only when the avatar has Use All Tracking Keys set (`avatarfullfacetracking` in OSCQuery).
This script keeps sending without looking at the avatar.

## test-write-layer: test layer

To check item 1, this places an FX layer that keeps writing a fixed value to the same shape that FT moves.
The layer is packed into a single GameObject (`KxNFTMTest Write`) with an MA Merge Animator and MA Menu Items, placed directly under the avatar, so deleting it after the check restores the avatar.

1. Copy the `test-write-layer/` folder under `Assets/` of the Unity project used for the check
2. Open Tools > Kx VRC NativeFT Manager > Verification > Test Write Layer from the Unity menu
3. Select the avatar, and specify the FT key (JawOpen by default) and the shape that FT moves with that key
   - When the Descriptor has Sets, their assignments are offered as candidates. In a setup where the Generator or the Manager builds the Set at build time, the Descriptor in the scene has no Set, so specify the shape name from the list or by typing it
4. Press 「テスト用レイヤーを置く」 (Place the test layer). The generated files go to `Assets/KxNFTMTest/Generated/<avatar name>_<per-avatar identifier>/`
5. When the check is done, press 「取り除く」 (Remove). It deletes the GameObject and the generated folder. The copied `test-write-layer/` can be deleted too

The `Test Write` submenu of the Expressions Menu gets the following three toggles. They switch on the value of the parameter `KxNFTMTest/Write` (Int, local only, not saved).

| Toggle | Value | Value written |
| ---- | ---- | ---- |
| (all off) | 0 | Nothing is written |
| Write 0 | 1 | 0 |
| Write 50 | 2 | 50 |
| Write 100 | 3 | 100 |

The layer is given a high layer priority in MA Merge Animator so that it sits at the bottom of FX and is evaluated last on the animator side.
Write Defaults is off for every state.
Because of that, the last written value can remain on the animator side even after going back from Write 100 or the like to "all off".
To compare with the FT-only state, reload the avatar and look at it before the test layer has been activated even once.
