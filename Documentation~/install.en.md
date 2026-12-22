# Installation and updates

日本語: [install.md](install.md)

There are three ways to install Kx VRC NativeFT Manager, and how you update depends on which one you used.

## Through VCC/ALCOM (recommended)

1. Add the [VPM repository](https://limit7412.github.io/vcc-vpm/) to VCC/ALCOM
2. Add "Kx VRC NativeFT Manager" to your project

The listing is rebuilt automatically whenever a release is published, so updates appear in the VCC/ALCOM list.

## Manual installation

1. Download `com.qazx7412.kx-vrc-native-ft-manager-<version>.zip` from [Releases](https://github.com/limit7412/VRCNativeFTManager/releases)
2. In the VCC project management screen, choose "Add Package" and then "Add from Archive"
3. Select the downloaded zip file

VCC/ALCOM does not detect updates for a package installed this way, so replace it with a new version by hand.

## Booth version (unitypackage)

`VRCNativeFTManager_<version>.zip` in Releases contains a single unitypackage of this package.
Extract it and drag the unitypackage into Unity. It is imported to `Assets/AtelierKairox/VRCNativeFTManager/`.

The booth version does not include Kx VRC ARKit BlendShape Generator.
Splitting the Sets on the Descriptor works without the Generator. On an avatar that already has ARKit- or UE-named shape keys, building the Set and "Convert ARKit to UE" also work with this package alone.
The Generator is needed to create ARKit shape keys from MMD or VRChat expressions, and to use "Also Generate UE-only Shape Keys".
A warning (KxNFTM-W-20) is shown when the Generator is not found and the avatar has no Blendshapes Set, no ARKit- or UE-named shape keys and no MA Native Facial Tracking (see [Requirements and companion packages](requirements.en.md)).

On such an avatar, the "Create Shape Keys from MMD Shape Keys (Install & Attach Plugin)" button in the inspector brings in the Generator. It fetches the latest stable Generator from its GitHub releases, verifies it against the digest (sha256) that GitHub reports, imports it to `Assets/AtelierKairox/VRCARKitBlendShapeGenerator/`, and then adds the Generator component to the avatar.
When the Generator is already installed through VCC/ALCOM or from its own booth version, nothing is imported and that Generator is added to the avatar.
The button is not shown when an old Generator without the features needed for the integration is installed. Update the Generator manually in that case.
To install the Generator for "Also Generate UE-only Shape Keys", import it by hand from the Generator's booth version or its releases.

**Do not install this together with the VPM version.**
Both use the same assembly names, so a project that contains both does not compile.

You can update from the notice described in "Update check" below.
To reinstall by hand, delete the whole `Assets/AtelierKairox/VRCNativeFTManager/` folder and then import the new unitypackage.
Importing a unitypackage only adds and overwrites files, so overwriting alone leaves behind the files that the new version removed.

Components already added to your avatars are not lost when you delete the folder and reinstall.
The GUIDs of the distributed files are fixed in the repository so that references stay intact across versions.

## Update check

The package asks [Releases](https://github.com/limit7412/VRCNativeFTManager/releases/latest) whether a newer version has been published.
The query runs automatically when the editor loads, so you do not need to open the inspector.

The editor makes an outbound request, but the only thing it sends is the request for the release information, at most once a day.

If you do not want this request, turn it off in Preferences > Kx VRC NativeFT Manager.
When it is off, no query is made and no update notice is shown.

How an update is applied depends on how the package was installed, so the handling differs accordingly.

Under `Packages/` (installed through VCC/ALCOM), the inspector only tells you that a new version is available.
VCC/ALCOM manages the version in `vpm-manifest.json`, and replacing the files from here would make its record disagree with what is actually installed.

Under `Assets/` (installed from the unitypackage), the package can update itself.
When it finds a new version, it tells you in a dialog, once per version.
If you choose "Later" there, you can run the update at any time from the "Update" button at the top of the inspector.

The update downloads the booth zip from Releases, verifies it against the digest (sha256) that GitHub reports, and then imports it.
Only the unitypackage of this package is imported. Update the Generator separately.
Before importing, it deletes the files that no longer exist in the new version and saves a copy of the current folder under `Temp/`.
The import cannot be undone, so you are asked to confirm before it runs.
If you have edited files in the folder yourself, back them up first.

This update is not available when the folder has been moved away from `Assets/AtelierKairox/VRCNativeFTManager/`.
The import destination is decided by the unitypackage and does not follow the folder's current location, so running the update would leave two copies of the same assemblies in the project.
In that case, reinstall by following the steps under "Booth version" above.
