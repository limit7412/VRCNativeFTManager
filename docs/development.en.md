# Development and running tests

日本語: [development.md](development.md)

The tests are EditMode tests in `Tests/Editor`.
Decisions that do not depend on Unity are gathered in `Editor/Domain`, and the tests verify that code directly.

When you change `Editor/` or `Runtime/`, run the tests locally before opening a PR.
CI runs them too ([ci.en.md](ci.en.md)), but they are skipped in repositories and forks where the Unity license secrets are not set.

1. Place this repository under `Packages/` of a Unity project (a copy installed through VCC/ALCOM cannot be edited, so put a clone there directly during development)
2. Add the package name to `testables` in `Packages/manifest.json`

    ```json
    {
      "dependencies": { },
      "testables": [ "com.qazx7412.kx-vrc-native-ft-manager" ]
    }
    ```

3. Open Window > General > Test Runner from the Unity menu
4. Run `NativeFTManager.Editor.Tests` in the EditMode tab

Without the `testables` entry, the test assembly is not compiled and does not appear in the Test Runner list.
The tests are not part of the distributed packages (their contents are described in [packaging.en.md](packaging.en.md)).

## Assemblies

| Assembly | Location | Compiled when |
| ---- | ---- | ---- |
| `NativeFTManager.Runtime` | `Runtime/` | Always |
| `NativeFTManager.Editor` | `Editor/` | Always (editor only) |
| `NativeFTManager.Editor.Tests` | `Tests/Editor/` | When added to `testables` |

Code that touches the types of an optional dependency goes only in the integration assembly for that dependency.
If the main assemblies referenced those types, projects without the dependency would fail to compile.
Integration assemblies are enabled with `versionDefines` and `defineConstraints` in the asmdef.
The package does not touch Avatar Optimizer types, so it has no AAO workaround.
AAO supports native FT since 1.9.21 and protects the shapes targeted by Sets and Parameter Behaviors by itself.
The main asmdef only uses `versionDefines` to detect the AAO version (`KX_AAO_NATIVE_FT`, 1.9.21 or later) and the SDK version (`KX_VRC_SDK_AAO_FT`, 3.10.6-beta.4 or later, where AAO 1.9.21 enables its support), and shows warnings (W-14, W-15) for older combinations.
MA Native Facial Tracking of Modular Avatar (`ModularAvatarNativeFT`) is a type added in 1.20.0 and does not exist at the lower bound of this package's dependency (1.12.0).
The main and test asmdefs detect 1.20.0 or later with `versionDefines` (`KX_MA_NATIVE_FT`), and the code that touches the type is confined to `MaNativeFtReader` and its tests. When the symbol is not defined, it returns the same result as when there is no such component.
Apply in the build reads the Descriptor after Modular Avatar has merged into it, so this type is used only by the estimate in the inspector and by Prepare, which needs to know about "Clear base avatar configuration".
The empty assembly `NativeFTManager.Editor.AAOCompat` (`Editor/AAOCompat/`), once kept for an AAO workaround, has been removed, and its GUID is listed in `RETIRED_GUIDS` of `booth_package.py`.

ARKit BlendShape Generator is a required dependency in the VPM version, but `NativeFTManager.Editor` does not reference the Generator's assemblies.
The booth version does not bundle the Generator and has to work in a project without it. With an asmdef reference, the whole Editor assembly would fail to compile there, and not even a warning could be shown.
Only `Editor/Infra/GeneratorAccess.cs` touches the Generator's types, through reflection. When a type or field is not found, `GeneratorAccess.IsInstalled` becomes false and the package behaves as if the avatar had no Generator. W-20 is then shown only when the avatar has no means of moving the face (a Blendshapes Set, ARKit- or UE-named shape keys, or MA Native Facial Tracking) (`AvatarFacts.GeneratorNeeded`).
`versionDefines` in an asmdef only works for packages under `Packages/` and cannot detect the booth version of the Generator under `Assets/`, so it is not used.
The Set name constant `FaceTrackingSetNames.Generator` is duplicated in `GeneratorAccess.DefaultSetName`. A test for the configuration with the Generator installed (`GeneratorAccessTests`) checks that they match.
When the avatar has no Generator component and no Set, a Set is built from the shape names of the mesh with this package's mapping table (`Editor/Domain/ShapeMappingTable.cs`) (`Editor/Infra/ShapeMappedSetReader.cs`, F-20 in section 10.1 of the specification).
When "Convert ARKit to UE" is on, UE-named shape keys are added to the same mesh before the Set is built (`Editor/Infra/UnifiedExpressionsConverter.cs`).
The mapping table and the conversion used to call `FaceTrackingSetMapping` and `UnifiedExpressionsConversion.ConvertArkitShapes`, which the Generator exposes, through reflection. They were moved into this package when the Generator was dropped from the booth version.
So that they do not diverge when the Generator changes, a test for the configuration with the Generator installed (`GeneratorParityTests`) checks that the same input gives the same result as the Generator.
When the avatar has a Generator component, this conversion is not called. Instead, Prepare rewrites the Generator's `outputNaming` field to `Both` when it is ARKit (`GeneratorAccess.EnableUnifiedExpressionsOutput`). The Generator runs in the Transforming Phase before the Manager's Apply, and when its output naming is anything other than ARKit, it also converts existing ARKit-named shape keys to UE names and writes the Set with the UE names preferred.
When "Also Generate UE-only Shape Keys" is on, the conversion is followed by a reflection call to the Generator's `UnifiedExpressionsConversion.GenerateUnifiedExpressionsOnlyShapes(SkinnedMeshRenderer)`, which adds the UE-named shape keys that have no ARKit counterpart to the same mesh (`GeneratorAccess.GenerateUnifiedExpressionsOnlyShapes`). When the avatar has a Generator component, Prepare switches the output naming and then turns on the Generator's `generateUnifiedExpressionsOnlyShapes` field (`GeneratorAccess.EnableUnifiedExpressionsOnlyGeneration`). Both the method and the field were added in versions later than the lower bound of the dependency (0.2.3), so with a version that lacks them nothing is done and the item is grayed out in the inspector. CI installs the Generator at the lower bound, so `GeneratorAccessTests` switches its checks on whether the method and the field exist.
`EditMode tests` in CI run in both configurations, with and without the Generator. The test asmdef defines `KX_TEST_GENERATOR_INSTALLED` with `versionDefines` and switches the checks per configuration.
The Generator used to be an optional dependency, and the integration lived in `NativeFTManager.Editor.GeneratorCompat`, compiled only when the Generator was installed. After it was merged into the main assembly, its GUID was listed in `RETIRED_GUIDS` of `booth_package.py`.

The lower bound of the Generator version is in `vpmDependencies` of `package.json`.
The current lower bound is the stable 0.2.3. Of the types used for the integration, the Set name constants (`FaceTrackingSetNames`) are available from 0.2.1-test3, and `UnifiedExpressionsConversion` with the UE-only shape key generation from 0.2.3.
The booth version does not go through dependency resolution and may sit next to an older Generator, so the package keeps working below the lower bound by disabling only the feature whose type is missing.
When you change the lower bound, also update `GENERATOR_VERSION` in the test workflow ([ci.en.md](ci.en.md)).

## Expressions Menu icons

The default icons of the Expressions Menu are the PNGs in `Runtime/Icons/` (256x256, transparent background, white line art), and their source SVGs are in `docs/icons~/src/`. To change a design, edit the SVG and run `node docs/icons~/render.js` at the repository root to write the PNGs (it uses Playwright's Chromium). Do not rewrite the `.meta` files of the PNGs. `Editor/Infra/MenuIconAssets.cs` holds the GUIDs, and users' Menu Items reference the images by these GUIDs. To add an icon, create its `.meta` and add the GUID to `MenuIconAssets` and `MenuIcon`.

## Tools for verification in the client

The tools used for the in-client verification of issue #2 are in `Tools~/` ([Tools~/README.en.md](../Tools~/README.en.md)).
The trailing `~` in the folder name keeps Unity from importing it, and it is not part of the distributed packages either.

- `Tools~/ft-sender/`: a Python script that sends fixed face data to `/tracking/face/v1` in the same format as VRCFT
- `Tools~/test-write-layer/`: an editor extension that places an FX layer which keeps writing a fixed value to the same shapes as FT. Copy it under `Assets/` to use it
