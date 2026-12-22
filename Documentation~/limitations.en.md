# Limitations and notes

日本語: [limitations.md](limitations.md)

The features of this package (Blendshapes Set grouping, toggles for face tracking, eyes, mouth, pupils and visemes, expression corrections (emulation, limits, Eye Sync), sensitivity, and FaceEmo suppression) have been checked on the VRChat client.
The behaviors below are worth knowing when you use it.

## When animations and face tracking drive the same shape

While Face Tracking is on, the shapes in a Set are overwritten by the tracking values. Values that FX animations (such as hand gesture expressions) write to the same shapes are not visible.
Turning "Face Tracking" (or "Eye Tracking" / "Lip Tracking") off in the Expressions Menu sets that Set's weight to 0, and the animation values show again.
Shapes that are not in any Set (such as blush) keep showing the animation values during face tracking.

## Corrections that are not generated

A correction rule is generated only when the shape it writes to is in a Set (the build reports KxNFTM-I-01 otherwise). For example, on an avatar without an inner brow raise shape, the correction that makes sad brows from a frown has no effect.

## When no tracking data arrives

When the tracker stops or VRCFaceTracking exits, face shapes do not stay at the last value; they go back to their rest state (0) right away. For example, if data stops while the mouth is open, the mouth closes.
Turn "Face Tracking" off in the Expressions Menu while you are not using a tracker. The Set weights become 0 so animation expressions show again, and FaceEmo suppression is released.
If you often use the avatar without a tracker, you can also set the toggle's default value to off.

## Driving non-face shapes such as ears with face tracking

A Set that only assigns non-face shapes is treated as "Linked Only" automatically (see "Set treatment" in [Settings](settings.en.md)).
The decision looks at whether the assigned shapes exist on the face mesh. A Set that drives ear shapes on the same mesh as the face is decided as a face Set, so choose "Linked Only" for it in "Set Treatment" in the inspector.

When ears are driven by Parameter Behaviors (Apply To Blendshape and so on), this package leaves those Behaviors untouched. The ears keep moving when "Face Tracking" in the Expressions Menu is turned off.

The "Linked Only" behavior is built from reading the SDK code. It has not been verified in the VRChat client.
