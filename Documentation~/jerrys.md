# Jerry'sからの移行

English: [jerrys.en.md](jerrys.en.md)

## Jerry'sと同じアバターでの併用は勧めない

Jerry's Face Tracking Templatesを、本製品と同じアバターで併用することは勧めません。Jerry'sには、VRCFTのOSCで動く従来版と、VRChatのネイティブFace Trackingで動く8.0系のプレハブがあり、併用を勧めない理由が違います。本製品はどちらもインスペクタとビルドの警告で知らせます。

| Jerry'sの版 | プレハブ | 併用すると起きること | 警告 |
| --- | --- | --- | --- |
| 従来版（7系まで。8.0系では `Deprecated` フォルダへ移り、名前に「 - Deprecated」が付いた） | `MA_UE_VRCFT`、`VF_UE_VRCFT` など | Use All Tracking KeysのアバターではJerry'sが動かず、同期bitだけが残る | KxNFTM-W-27 |
| 8.0系のネイティブ版 | `VF_FT_UE`、`VF_FT_ARKit`、`VF_FT_SRanipal` など | Jerry'sのBlendshapes SetとParameter Behaviorsが、本製品の処理の後にVRCFuryから加わる。そのSetには本製品のトグル、感度、表情補正が掛からず、同じシェイプキーをJerry'sと本製品の両方が動かす設定になる | KxNFTM-W-28 |

8.0系の行は、Jerry's 8.0.2とVRCFuryのソースを読んで判断したもので、VRChat上の動作では確かめていません。

本製品はJerry'sを取り除かないので、従来版は不要ならプレハブを外し、8.0系はJerry'sと本製品のどちらか一方を外してからアップロードしてください。Jerry's版と本製品の版を使い分けたいときは、アバターを分けてアップロードします。

警告は、プレハブの名前と、Jerry'sのFXが宣言するパラメーターから判定します。プレハブをUnpackして名前を変え、さらにFXを作り変えたアバターでは出ません。

## 変わること

本製品の表情補正は、Jerry's 7.0.5（従来版）のFXから移しています。次の表はその7.0.5との比較です。8.0系のネイティブ版は入力が本製品と同じVRChatのネイティブFace Trackingで、補正の内容は本製品とまだ比べていません。

| 項目 | Jerry's 7.0.5 | 本製品 |
| --- | --- | --- |
| 入力 | VRCFTのOSC（`FT/v2/*`） | VRChatのネイティブFace Tracking |
| 瞳孔の既定 | 無効 | 有効 |
| エミュレーションの合成 | 追跡した値に足す | 追跡した値を下限にする |
| 配線から外れている制限の木（Limit Mouth Closed (JawOpen) など3つ） | 効いていない | 移していない |
| スムージング | あり | なし（VRChat側の補間に任せる） |
| 感度 | 7系統の連続値 | 目と口の2系統、8段階（既定では作らない） |

パラメーターの接頭辞は `KxNFTM/` で、今後の版でも変えません。
ビルド時に作るメニューの表示名は、Jerry'sと同じく英語です。右クリックで作ったヒエラルキーのメニュー（MA Menu Item）も、エディタの言語によらずオブジェクト名と表示名が英語で、Jerry'sと同じくヒエラルキーで並べ替えや改名ができます。
