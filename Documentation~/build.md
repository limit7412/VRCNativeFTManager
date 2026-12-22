# ビルド時に行うこと

English: [build.en.md](build.en.md)

本製品はNDMFのビルド中に、ビルド用の複製へ次のものを加えます。シーンのアバターとアセットは書き換えません。
それぞれを有効にする設定は[設定項目](settings.md)にあります。

- DescriptorのBlendshapes Setを、トラッキングキーの種類でEye / EyeClosed / Pupil / Brow / Lip / Otherに分ける（`KxNFTM/Eye` など）。元のSetは消え、キーとシェイプの対応の総数は変わらない。「分割しないSet」に入れたSetと、既存のParameter BehaviorかState Behaviorが名前で参照しているSet（KxNFTM-W-10）は分けずに残す
- 顔のメッシュのシェイプを割り当てたSetがDescriptorに無く、アバターにGeneratorのコンポーネントも無ければ、「シェイプキーを自動でセット」に従って本製品の対応表でSetを作る。Modular AvatarのMA Native Facial Trackingが耳などのSetだけを足したアバターでも作る
- 耳など顔以外のシェイプだけを割り当てたSetは「連動のみ」として扱う。グループに分けてトグルで切り替えるが、感度の倍率と表情補正は掛けず、Eye Lookを直す理由にもしない。扱いはインスペクタの「Setの扱い」で変えられる（[設定項目](settings.md)）
- メニューに出すトグルごとに同期Boolのパラメーターを作り（ビルド時に作る形ならメニューも作り、ヒエラルキーのMenu Itemの形ならMenu Itemから既定値と保存を読み）、FXのレイヤーでSetの重みを0と1に切り替える。パラメーターは `KxNFTM/FaceTracking`、`KxNFTM/EyeTracking`、`KxNFTM/LipTracking`、`KxNFTM/Pupil`、`KxNFTM/Visemes`、`KxNFTM/Emulation`、`KxNFTM/Limits`、`KxNFTM/EyeSync` で、既定の設定なら計8bit
- 切り替えるSetが無いトグル（ARKitのシェイプしか持たないアバターのPupilなど）は、EXメニューの項目と同期パラメーターを外す（KxNFTM-I-05）。生成しない表情補正のトグルのMenu Itemがヒエラルキーに残っているときも同じく外す
- 感度を有効にした系統は、Setの倍率を上限の倍率まで上げ、Radialの段階ごとのステートでSetの重みを書く（下の「感度の仕組み」）
- Visemesを切ると、FT ∧ Lip の間だけゲートSet `KxNFTM/Gate/Visemes` の重みを1にし、口パクのシェイプに置いた上限0のLimitBlendshapeMaxを効かせる。Tracking Controlは使わない（Mouth & JawをAnimationにするとFTの口まで止まるため）
- 「FT中は目と口のトラッキングを戻す」がオンなら、FXに `KxNFTM TrackingReapply` を作り、FT ∧ Eye の間は目を、FT ∧ Lip の間は口を、0.5秒ごとにTracking Controlで Tracking へ戻す。アバターのFXやFaceEmoがAnimationにしてFTの視線や口が止まるのを防ぐ
- 表情補正を、DescriptorのParameter Behaviors（Custom式）として足す。係数はJerry's 7.0.5のFXから移した（出典は[THIRD_PARTY_NOTICES](../Editor/THIRD_PARTY_NOTICES.md)）
  - エミュレーション: 笑うと頬と口角のくぼみを上げる、口から眉を動かす、見開くと瞳孔を縮めるなど。追跡した値を下回らない下限（Limit Min）として書く
  - 制限: 唇をすぼめると口の上下を抑えるなど、同時に動かすと崩れる組み合わせの上限（Limit Max）を書く
  - Eye Sync: 左右のまばたきを平均して両目へ書く
  - 補正の切り替えには、対応を持たない空のSet（`KxNFTM/Gate/...`）の重みを使う。規則が読み書きするキーの側のトグル（目・瞳孔・口）を切ったときも、その規則は止まる
  - 対象のシェイプがSetに無い規則は作らない（KxNFTM-I-01）。Custom式の命令数がアバター全体の上限2048を超えるときは、優先度の低い規則から落とす（KxNFTM-W-12）
  - カスタム補正: インスペクタの一覧に書いたシェイプ名とCustom式から、同じくParameter Behaviorを作る。組み込みの規則より前に並べるので、命令数が上限を超えるときも先には落ちない。シェイプ名や式に誤りのある項目（KxNFTM-W-23）と、対象のシェイプがFace Tracking Meshに無い項目（KxNFTM-W-22）は作らない
- FaceEmoの抑制を有効にしたときは、FaceEmoと追加で書き込むパラメーターを制御するFXレイヤーを作り、「取り除くFXレイヤー」に挙げたレイヤーをFXから取り除く
- DescriptorのFace Trackingを有効にする。Use All Tracking KeysとViseme Dampenは、インスペクタの「Descriptorの設定」に従って書く
- Setに目（EyeLook・EyeClosed）のキーがあるのに、DescriptorのEye LookがそれをFTで使わない設定なら、Eye LookをFT向けにする（KxNFTM-I-07）。Eye Gaze ModeがBone Rotationで目のボーンが割り当てられていなければFace Trackingに、Eyelids TypeがNoneかBlendshapesならFace Trackingにし、Eye Lookが無効なら有効にする。目のボーンがあるときのEye Gaze Modeと、Eyelids TypeのBonesは変えない。インスペクタにも警告（KxNFTM-W-21）が出て、ボタンでシーンのDescriptorを同じ値にできる
- 「目の可動域を上書きする」が有効なら、Eye Lookの上下左右の回転を指定した角度の回転に置き換える。上の補正を終えてもEye Lookが無効なら書き込まない（KxNFTM-I-08）

## 感度の仕組み

Jerry'sの感度は7系統の連続値でしたが、ネイティブFTのParameter Behaviorsはアニメーターのパラメーターを読めないため、本製品はSetの重みで近似しています。
ビルド時に対象のSetの倍率を上限の倍率まで上げておき、Radialの段階ごとにSetの重みを割り戻して書きます。
そのため段階の間は連続して変わらず、倍率は元のSetの倍率にだけ掛かります。
感度を変えても、表情補正の効き方は変わりません。

## Modular AvatarのMA Native Facial Trackingとの関係

MA Native Facial Tracking（Modular Avatar 1.20.0以降）は、コンポーネントに書いたFace Tracking Meshes・Blendshapes Set・Parameter Behaviorを、ビルド時にDescriptorへ足します。
本製品はその後で動くので、足されたSetも分割とトグルの対象になります。足されたParameter Behaviorには手を加えません。EXメニューのトグルを切っても、そのBehaviorは動き続けます。

両方が同じ設定を書くときは、後から書く本製品の値がビルド結果になります。対象は、Viseme Dampen（本製品がDoNotChange以外のとき）とEye Lookの補正です。

MA Native Facial Trackingの「元のアバター設定をクリア」をオンにすると、Modular AvatarはDescriptorのFace Tracking Meshes・Set・Parameter Behaviorを空にしてから足します。
Kx VRC ARKit BlendShape Generatorは、Setの書き込みをModular Avatarの後で行う版なら、このときもSetが残ります。それより前の版はModular Avatarより先にSetを書くので、Setが消えます。本製品はそれをKxNFTM-W-24で知らせます。

インスペクタは、DescriptorとMA Native Facial Trackingを合わせたFace Tracking Meshesが上限の16件を超えるとき（KxNFTM-W-25）と、Setの名前が重複するとき（KxNFTM-W-26）にも警告を出します。この2つはインスペクタだけの警告です。
