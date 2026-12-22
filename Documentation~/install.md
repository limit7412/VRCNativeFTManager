# インストールと更新

English: [install.en.md](install.en.md)

Kx VRC NativeFT Managerの入れ方は3通りあり、どの経路で入れたかによって更新の手段が変わります。

## VCC/ALCOM経由（推奨）

1. [VPMリポジトリ](https://limit7412.github.io/vcc-vpm/)をVCC/ALCOMへ追加する
2. プロジェクトへ「Kx VRC NativeFT Manager」を追加する

リリースを公開するとリスティングが自動で作り直されるため、更新はVCC/ALCOMの一覧に出ます。

## 手動インストール

1. [Releases](https://github.com/limit7412/VRCNativeFTManager/releases)から `com.qazx7412.kx-vrc-native-ft-manager-<バージョン>.zip` をダウンロードする
2. VCCのプロジェクト管理画面で「Add Package」から「Add from Archive」を選ぶ
3. ダウンロードしたzipファイルを選ぶ

この方法ではVCC/ALCOMが更新を検知しないため、新しいバージョンは手で入れ替えます。

## booth版（unitypackage）

Releasesの `VRCNativeFTManager_<バージョン>.zip` に、本製品のunitypackageが1つ入っています。
展開してUnityへドラッグすると `Assets/AtelierKairox/VRCNativeFTManager/` へ取り込まれます。

booth版には、Kx VRC ARKit BlendShape Generatorを同梱していません。
DescriptorにあるSetの分割は、Generatorが無くても行えます。元からARKit名・UE名のシェイプキーを持つアバターなら、Setの作成と「ARKitをUEに変換」も本製品だけで行えます。
Generatorが要るのは、MMDやVRChatの表情からARKitのシェイプキーを作るときと、「UE専用シェイプキーを追加で生成する」を使うときです。
アバターにBlendshapes Setも、ARKit名・UE名のシェイプキーも、MA Native Facial Trackingも無いのにGeneratorが見つからないときは、警告（KxNFTM-W-20）が出ます（[必要環境と併用するパッケージ](requirements.md)）。

そのようなアバターでは、インスペクタの「MMDのシェイプキーからシェイプキーを作る（プラグインを導入してアタッチ）」ボタンでGeneratorを取り込めます。GitHubのリリースからGeneratorの最新の安定版を取得し、GitHubが示すダイジェスト（sha256）と照合してから `Assets/AtelierKairox/VRCARKitBlendShapeGenerator/` へ取り込み、続けてアバターへGeneratorのコンポーネントを付けます。
GeneratorをVCC/ALCOMやGeneratorのbooth版ですでに入れている場合は取り込まず、そのGeneratorをアバターへ付けます。
連携に必要な機能を持たない古い版のGeneratorが入っているときは、ボタンが出ません。Generatorを手動で更新してください。
「UE専用シェイプキーを追加で生成する」のためにGeneratorを入れるときは、Generatorのbooth版かリリースから手動で取り込みます。

**VPM版と同時に入れないでください。**
どちらもアセンブリ名が同じため、1つのプロジェクトへ両方を入れるとコンパイルが通りません。

更新は下の「更新の確認」の通知から行えます。
手で入れ直す場合は `Assets/AtelierKairox/VRCNativeFTManager/` をフォルダごと削除してから、新しいunitypackageを取り込んでください。
unitypackageの取り込みはファイルの追加と上書きだけを行うため、上書きするだけでは、そのバージョンで削除されたファイルが残ります。

アバターに追加済みのコンポーネントは、削除して入れ直しても失われません。
配布物のGUIDをリポジトリで固定しており、バージョンが変わっても参照が切れないようにしています。

## 更新の確認

新しいバージョンが出ているかを[Releases](https://github.com/limit7412/VRCNativeFTManager/releases/latest)へ問い合わせます。
問い合わせはエディタの読み込み時に自動で走るため、インスペクタを開く必要はありません。

エディタから外部へ通信しますが、送るのはリリース情報の取得要求だけで、1日1回までです。

通信を望まない場合は Preferences > Kx VRC NativeFT Manager から止められます。
止めれば問い合わせを行わず、更新の通知も出ません。

更新の手段はインストール方法で違うため、扱いもそれに合わせて変わります。

`Packages/` 配下（VCC/ALCOM経由）の場合は、新しいバージョンが出ていることをインスペクタで知らせるだけにとどめます。
バージョンはVCC/ALCOMが `vpm-manifest.json` で管理しているため、こちらでファイルを置き換えると管理側の記録と実態がずれます。

`Assets/` 配下（unitypackageから導入）の場合は、そのまま更新できます。
新しいバージョンを見つけると、そのバージョンについて一度だけダイアログで知らせます。
そこで「あとで」を選んだ場合は、インスペクタの先頭に出る「更新する」ボタンからいつでも実行できます。

更新は、Releasesからbooth用zipを取得し、GitHubが示すダイジェスト（sha256）と照合してから取り込みます。
取り込むのは本製品のunitypackageだけです。Generatorは別に更新してください。
取り込みの前に、新しいバージョンに無くなったファイルを削除し、更新前のフォルダを `Temp/` へ控えます。
取り込みは取り消せないため、実行前に確認を挟みます。
フォルダの中を自分で書き換えている場合は、先に控えを取ってください。

フォルダを `Assets/AtelierKairox/VRCNativeFTManager/` から動かしている場合、この更新は行えません。
取り込み先はunitypackageの側で決まっており、手元の位置へは追従しないため、実行すると同じアセンブリがプロジェクトに二組できてしまいます。
この場合は上の「booth版」の手順で入れ直してください。
