# 配布パッケージ

English: [packaging.en.md](packaging.en.md)

リリースへ添付するzipは `.github/scripts/build-packages.sh` が作る。
release.ymlとprerelease.ymlの両方がこれを呼ぶため、安定版とプレリリースで中身が食い違うことはない。

| 生成物 | 中身 | 用途 |
| ---- | ---- | ---- |
| `com.qazx7412.kx-vrc-native-ft-manager-<版>.zip` | `package.json` `LICENSE` `Runtime/` `Editor/`（`.meta` を含む） | VCC/ALCOM |
| `VRCNativeFTManager_<版>.zip` | このパッケージのunitypackage | booth |

unitypackageは `.github/scripts/booth_package.py` がUnityを使わずに組み立てる。
unitypackageの実体はgzip tarで、アセット1件につきGUIDを名前とするディレクトリを持ち、その中に中身とメタと取り込み先のパスを並べた形式である。
リリース経路へUnityライセンスを持ち込まずに済ませるため、Pythonで直接組み立てている。

## Generatorを同梱しない理由

ARKit BlendShape GeneratorはVPM版では必須の依存で、VCC/ALCOMが `vpmDependencies` から入れる。
booth版は依存解決を通らないが、booth用zipにGeneratorは並べない。

booth版でもGeneratorが無ければ困る機能は限られている。
Setの対応表とARKit名からUE名への変換は、Generatorから移して本製品の中に持っている（`Editor/Domain/ShapeMappingTable.cs`、`Editor/Infra/UnifiedExpressionsConverter.cs`）。
Generatorが要るのは、MMDやVRChatの表情からARKitのシェイプキーを作るときと、UE専用シェイプキーを生成するときだけである。
その利用者は、インスペクタの「MMDのシェイプキーからシェイプキーを作る（プラグインを導入してアタッチ）」（`Editor/Infra/GeneratorInstaller.cs`）から最新のGeneratorを入れられる。このボタンは、アバターがGeneratorを必要とするときだけ出る（`GeneratorInstallPlan.DecideButton`）。UE専用シェイプキーの生成だけが目的の利用者は、Generatorを手動で取り込む。
同梱していたころは、同梱するGeneratorの版がこのパッケージのリリースを作った時点で決まり、Generatorだけを新しくできなかった。

自己更新（`Editor/Infra/SelfUpdater.cs`）は、zipの中から `VRCNativeFTManager_` で始まるunitypackageを取り込む。

## booth用zipの条件

booth用zipの直下に `package.json` を置かないことが条件になる。
VPMリスティングの生成はリリースのzipをすべて舐めて直下の `package.json` を読むため、置いてしまうとbooth用の配布物がリスティングへ混ざる。
`packaging` ジョブ（[ci.md](ci.md)）がこれを検証する。

同梱対象のGUIDは `.meta` としてリポジトリで固定している。
VPM用zipも `.meta` を同梱する。外すと導入のたびにGUIDが振り直され、更新した瞬間に利用者のアバターからコンポーネントの参照が切れる。
**同梱対象の `.meta` のGUIDは変更しないこと。** ファイルの追加時に新しいGUIDを起こすのは問題ない。
アセットを意図して配布物から外すときは、`booth_package.py` の `RETIRED_GUIDS` にGUIDを載せる。載せないと `packaging` ジョブが消えたGUIDとして止める。
