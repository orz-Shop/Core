# orz_Shop Core

orz_Shop の Unity Editor 拡張で使う共通ライブラリです。Unity 2022.3 に対応し、VRChat SDK、Modular Avatar、NDMF への依存はありません。Core 単体ではメニューや常駐処理を追加しません。

## 導入

- VPM で配布する製品は、`package.json` の `vpmDependencies` に `"com.orzshop.core": ">=1.0.0 <2.0.0-a"` を指定します。配布元のパッケージ一覧には Core も登録します。
- UnityPackage 版では `Assets/orz_Shop/Core` に各製品が同じ Core を共有します。VPM 版または新しい Core が導入済みの場合は、インポート時に同梱の Core を外してください。
- ソースから開発する場合は、Unity Package Manager でリポジトリの `package.json` をローカルパッケージとして指定するか、開発プロジェクトの `Assets/orz_Shop/Core` に配置します。両方を同時に使うとアセンブリが重複します。

**VPM への移行時は `legacyFolders` に指定された `Assets/orz_Shop/Core` が削除対象になります。** この場所で Git 管理している場合は、未コミットの変更や `.git` を含む作業フォルダをプロジェクト外に退避してから移行してください。

## 利用方法

利用側の Editor 用 asmdef から `OrzShop.Core.Editor` を参照し、同名の名前空間を使用します。ランタイム用アセンブリからは参照できません。

| クラス | 用途 |
| --- | --- |
| `AssetPaths` | ファイル名の禁止文字の置換、Assets 相対パスへの変換、フォルダの検証と作成 |
| `EditorTargets` | シーン上の対象判定、表示用の階層パス、選択の有無を指定できる Ping、Undo グループの開始 |

`DisplayPath` は指定したルート名を含みます。同名の兄弟を区別する識別子には使えません。`BeginUndoGroup` が返すグループの統合や取り消しは呼び出し側が行います。

## 配布用 ZIP

GitHub Actions の **Build VPM package** を手動実行するか、`package.json` のバージョンに対応する `vX.Y.Z` タグを Push すると、VPM 用 ZIP が生成されます。ローカルでもリポジトリのルートから同じ内容を作成できます。

```sh
git archive --format=zip --output=../com.orzshop.core-1.0.0.zip HEAD -- package.json Editor.meta Editor
```

ZIP のファイル名は配布するバージョンに合わせます。GitHub Release への添付と VPM 一覧の更新は別途行います。
