# orz_Shop Core

Unity 2022.3 の Editor 拡張向けの共通ライブラリです。VRChat SDK、Modular Avatar、NDMF への依存はありません。Core 単体ではメニュー、コンポーネント、イベント監視を追加しません。

## 導入

- VPM で `com.orzshop.core` を導入します。各製品は別途入手した `.unitypackage` を Unity にインポートします。
- 旧形式の Core 同梱版は `Assets/orz_Shop/Core` を使用します。VPM の Core と併用しないでください。
- ソースから開発する場合は、Unity Package Manager でリポジトリの `package.json` をローカルパッケージとして指定するか、開発プロジェクトの `Assets/orz_Shop/Core` に配置します。両方を同時に使うとアセンブリが重複します。

**VPM への移行時は `legacyFolders` に指定された `Assets/orz_Shop/Core` が削除対象になります。** この場所で Git 管理している場合は、未コミットの変更や `.git` を含む作業フォルダをプロジェクト外に退避してから移行してください。

## 利用方法

利用側の Editor 用 asmdef から `OrzShop.Core.Editor` を参照し、同名の名前空間を使用します。ランタイム用アセンブリからは参照できません。

| クラス | 用途 |
| --- | --- |
| `AssetPaths` | ファイル名の禁止文字の置換、Assets 相対パスへの変換、フォルダの検証と作成 |
| `EditorTargets` | シーン上の対象判定、表示用の階層パス、選択の有無を指定できる Ping、Undo グループの開始 |
| `TriangleBvh` | 三角形の空間探索、頂点移動後の境界更新、面の絞り込み |
| `MeshRaycaster` | ローカル座標のメッシュに対するワールド座標のレイ判定と重心座標の取得 |
| `MeshGeometryCache` | 読み取り可能な永続メッシュの頂点・インデックス・BVHの共有 |
| `MeshGeometry` | 三角形数の集計と三角形の境界ボックス計算 |
| `TextureReadback` | GPU 上のテクスチャをリニア RGBA32 に読み戻す処理 |

`DisplayPath` はルートを含む表示用のパスです。Undo の確定と取り消しは呼び出し側で行います。`TextureReadback.CreateLinearCopy` の戻り値は呼び出し側で使用後に `DestroyImmediate` してください。

`TriangleBvh` は渡された配列を参照します。頂点を変更したら `Refit()` を呼び、インデックスが変わったら再構築してください。`FrontFaces` は表面のみ、`BothSides` は両面を対象とします。`Surface` は小さな面や境界のサンプリング用に面の大きさに応じた許容差を使います。

`MeshRaycaster` は `Surface` で判定します。判定結果の面番号は `mesh.triangles` の並びに対応します。再インポート・Undo・編集後に `Geometry.IsCurrent` が false なら作り直してください。非永続メッシュは共有されないため、直接書き換えた後は再取得が必要です。キャッシュを使う製品側で、Undo・Redo 時に `MeshGeometryCache.Clear()`、インポート・削除・移動元のパスごとに `MeshGeometryCache.InvalidateAssets(paths)` を呼んでください。

## VPM 配布

GitHub Actions の **Build VPM package** を手動実行するか、`package.json` と一致する `vX.Y.Z` タグを Push すると、Core の ZIP とその SHA-256 を含む `index.json` が生成されます。PowerShell 7 でもリポジトリ直下から同じ処理を実行できます。入力はコミット済みの HEAD、出力先は新規ディレクトリです。

```powershell
pwsh -File .github/Build-Vpm.ps1 -OutputDirectory ../Core-VPM
```

公開時は同じビルドの ZIP と `index.json` を、そのバージョンの GitHub Release に添付し、最新の安定版に設定します。Actions は公開を行いません。一覧にはこのバージョンの Core のみが含まれます。

VCC・ALCOM の登録先は `https://github.com/orz-Shop/Core/releases/latest/download/index.json` です。公開リポジトリに対象の Release がある場合に利用できます。
