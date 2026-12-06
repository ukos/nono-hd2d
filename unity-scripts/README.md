# HD-2D試作「湖畔」スクリプト一式 ― 組み立て手順

対象：Unity（LTS）＋ URP の新規プロジェクト。仕様書 `hd2d-waterside-prototype-spec-2026-11-17.md` と検証リスト `hd2d-prototype-checklist-2026-11-17.md` に対応する実装部品です。
nono は Unity を実行できないため、**組み立てとビルドは PC 側（Claude Code 等）で行ってください**。このフォルダのファイルはすべてテキストなので、プロジェクトへコピーするだけで使えます。

## ファイル構成

```
Scripts/
  PlayerController.cs      8方向歩行（キーボード＋仮想スティック）
  SpriteFrameAnimator.cs   既存シートのフレーム送り（方向別）
  CylindricalBillboard.cs  スプライトを Y 軸だけカメラへ向ける
  SpriteShadowCaster.cs    スプライトの形の影を落とすプロキシ
  CameraFollow.cs          固定角・緩やか追従カメラ
  VirtualJoystick.cs       タッチ用仮想スティック（Canvas UI）
  FootstepRipple.cs        浅瀬歩行時の足元波紋（プール方式）
Shaders/
  LakeWater.shader         軽量な湖面（反射なし、ゆらぎ＋フレネル＋グリント）
  RippleRing.shader        波紋リング
  ShadowOnly.shader        影だけ描く専用シェーダー
Editor/
  BuildWebGL.cs            WebGL ビルド（Decompression Fallback 自動設定）
  SpriteImportSettings.cs  Art/Sprites への自動取り込み設定
```

配置先：`Scripts/` と `Shaders/` は `Assets/` 直下（または任意のフォルダ）、`Editor/` の2ファイルは必ず **`Assets/Editor/`** に置くこと。

## 自動組み立て（Unity 6000.3 LTS で確認、2026-12-05）

下の手順 2〜3 は `Editor/BuildLakesideScene.cs`（メニュー **NONO > Build Lakeside Scene**）が自動で行う。

1. URP テンプレートでプロジェクトを作り、`Scripts/`・`Shaders/`・`Editor/` を `Assets/` に置く
2. キャラシート2枚（`nono_sheet8u.png`・`kurogane_sheet.png`）を `Assets/Art/Sprites/` に置く
   - `nono_sheet8u.png` は北西の中間コマの頭が逆向きなので、`python Tools/fix_nono_nw_head.py <元画像> <出力先>` で直した版を置く
3. 背景類を `Assets/Art/Env/` に置く：`lite/assets/` の `far_mountains.jpg`・`far_trees.png`・`shore_grass.png`・`glow_dot.png`・`gtex_grass.png`・`gtex_sand.png`、`assets-src/textures/` の `tree_a.png`・`prop_stones.png`・`prop_driftwood.png`
4. **Active Input Handling** を `Input Manager (Old)` か `Both` にしてから、メニューを実行する

追加ファイル：`Scripts/Fireflies.cs`・`Scripts/TitleOverlay.cs`・`Shaders/Additive.shader`・`Shaders/Backdrop.shader`・`Editor/CaptureScreenshot.cs`

## 置物の 3D モデル（2026-12-06 追加）

木・岩・小石・葦・茂み・切り株・流木は 3D モデルに置き換えた。**モデルと画像はこのリポジトリに含めない**（Asset Store の規約上、公開リポジトリに置けないため）。自動組み立ての前に、Unity プロジェクトの `Assets/ThirdParty/` に次を用意する。`shore_grass.png`・`tree_a.png`・`prop_*.png` は使わなくなった。

追加ファイル：`Editor/SceneryModels.cs`・`Editor/PlayCheck.cs`・`WebGLTemplates/NONO/index.html`（`Assets/WebGLTemplates/NONO/` に置く）

**Asset Store（無料、Standard Unity Asset Store EULA）**：下の5件をダウンロードしてから
`python -I Tools/extract_scenery.py "%APPDATA%\Unity\Asset Store-5.x" <プロジェクト>/Assets/ThirdParty`

| パッケージ | 作者 | 用途 |
|---|---|---|
| Big Oak Tree FREE | Objective Environment | 手前の木 |
| Big Poplar Tree FREE | Objective Environment | 手前の木 |
| Realistic Pine Tree Pack | Hipernt | 現在のシーンでは未使用（対岸は背景写真に置き換えた） |
| Gen04-Reeds-FREE | Mr Andrew Chapman | 水際の葦 |
| Yughues Free Bushes | Nobiax / Yughues | 茂み |

**Poly Haven（CC0、1K の FBX と diffuse 画像）**：手で置く。

| 素材（polyhaven.com/a/…） | 置き先 |
|---|---|
| rock_07、rock_09、rock_moss_set_02 | `Rock/` |
| tree_stump_01 | `Stump/` |
| dead_tree_trunk | `Drift/`（取り込み時に約2千ポリゴンへ間引く） |
| rock_07、rock_moss_set_02 の nor_gl（jpg） | `Rock/` |
| gravelly_sand（テクスチャ。diff と nor_gl の 1K jpg） | `Ground/` |

**芝・湖岸・タイトル（2026-12-06 追加）**

- `Scripts/GrassField.cs`・`Shaders/Grass.shader`：全面の芝（起動時に生成）
- `Shaders/ShoreGround.shader`・`Shaders/Meadow.hlsl`：草から水中まで続く地面。水際の形は `GrassField.cs` の `Shore` と `LakeWater.shader` で同じ式
- タイトルとアイコン：`assets-src/logo-hd2d-full.jpg` と `appicon-512.png` を `Assets/Art/Title/` に置く。favicon などは `WebGLTemplates/NONO/icons/`

**対岸の背景・水の映り込み・泡（2026-12-06 追加）**

- `Assets/Art/Env/backdrop_evening.jpg`：Poly Haven の全天写真 [bell_park_pier](https://polyhaven.com/a/bell_park_pier)（CC0）の一部を左右反転し、夕景の色に加工したもの
- `Assets/Art/Env/foam_lace.png`：波打ち際の泡の模様。写真ではなく、計算で生成したもの
- 作り方：Poly Haven から tonemapped JPG を取得して `python -I Tools/make_art.py bell_park_pier.jpg <プロジェクト>/Assets/Art/Env`（numpy と Pillow が必要）
- `LakeWater.shader` は背景の板と同じ画像を映す。`far_mountains.jpg` は使わなくなった

**木の陰影と大木（2026-12-06 追加）**

- `Shaders/Foliage.shader`：木と茂み用。夕日が奥から当たっても手前側が黒くつぶれないように光を回り込ませ、葉は逆光で透け、塊ごとに明暗が付く
- 左右に大きなオークを1本ずつ配置（下枝は高めに払う）

**動作確認**：`-executeMethod PlayCheck.Run`（`-quit` は付けない）で、8方向・歩幅・当たり判定・波紋を数値でログに出し、置物に接触した画像を `Screenshots/check/` に保存する。

以下は手作業で組み立てる場合の手順。

## 地方を1つ足す手順（フェーズ2、2026-12-06）

地方は **1シーン1地方**。端の出口（Trigger）に入ると暗転して隣のシーンを読み込み、出口に決めた位置へ置く。
地方の中身は `Editor/RegionData.cs` のデータ（`RegionDef`）から、共通ビルダー `Editor/BuildRegionScene.cs` が作る。
湖畔（`Lakeside`）だけは湖と夕日の専用景観なので `BuildLakesideScene` が作る（lite の `custom:'lake'` に相当）。

1. **データを足す**：`RegionDefs` に `RegionDef` を1つ足し、`All` に入れる。
   - 歩ける範囲（minX/maxX/minZ/maxZ）、霧、環境光、背景色、露出、出現位置
   - `exits`：端（west/east）・出口の位置・行き先シーン名・行き先での出現位置と向き（2=東向き、6=西向き）。まだ無い地方へは `toScene = null`（壁のまま）
   - `npcs`：シート（3列×3行）・高さ・位置。クロガネと同じ静止スプライト
   - `scatter`：置物（pine / rock / frost / forest）の数・乱数の種・範囲・大きさ
   - lite の座標は `x - centerX`、`z` は符号を反転して写す
2. **素材を置く**：地面の画像は `Assets/ThirdParty/<名前>/`、遠景は `Assets/Art/Env/`、NPC は `Assets/Art/Sprites/`。ライセンスと出典を記録する（Asset Store の原本は公開リポジトリに入れない）
3. **相手側の出口**：隣の地方の `exits` に、こちらへ来る出口を足す（双方向）
4. **ビルド**：メニュー **NONO > Build Region Scenes**（バッチは `-executeMethod BuildRegionScene.Run`）。続けて `BuildLakesideScene.Run` で既存地方の出口も更新し、`BuildWebGL.Run`（シーン一覧は `RegionDefs.All` から作る）
5. **確認**：`CaptureScreenshot`（環境変数 `NONO_SCENE`、`NONO_AT="x,z"`。画面内の三角形数も出る）、`PlayCheck`（`NONO_SCENE=Assets/Scenes/X.unity`で8方向・当たり判定、`NONO_TRIP=1` で地方の往復）、実ブラウザでの往復は `Tools/web_trip_check.mjs`

注意：
- `MonoBehaviour` は**ファイル名とクラス名を一致**させる（`Region.cs` に複数入れると、シーンに保存したとき「スクリプトが見つからない」になる）
- 雪の地方は `Meadow.Snow`（地形の式）と `SceneryModels.Snow`（木・岩・草を `NONO/Foliage` の `_Snow` で雪かぶりにする）で切り替える。他の地形の地方は、同様に `Meadow.Height` の式とマテリアルを足す
- 遠景の写真は `Tools/make_snow_backdrop.py` のように、写真から空と稜線を検出して色を整える

### 実績：白嶺の雪山（目安。厳密な計測ではなく作業の体感）

| 工程 | 内容 | 所要の目安 |
|---|---|---|
| 素材探し | Poly Haven の雪（snow_02）、遠景のパノラマ写真（lago_disola）を選定 | 約0.5時間 |
| 取り込み・加工 | 雪の画像を取り込み、遠景写真を加工（空の置き換え・稜線検出） | 約1.5時間 |
| 仕組みづくり（初回のみ） | 地方切り替え、雪のシェーダー、データ駆動ビルダー | 約4時間 |
| 配置・調整 | 置物、光、霧、NPC、出口、歩ける範囲 | 約1.5時間 |
| ビルド・検証 | シーン生成、自動歩行、WebGL ビルド、実ブラウザ確認 | 約1時間 |

次の地方は「仕組みづくり」が不要なので、素材が決まっていれば半日以内が目安。

## 1. プロジェクト作成

1. Unity Hub で新規プロジェクト（3D URP テンプレート、LTS版）
2. この一式を上記の配置でコピー
3. URP アセット設定で **Depth Texture は任意**（本シェーダー群は未使用）、**Shadow の距離**はシーンが収まる範囲（例：30）に設定

## 2. 素材の取り込み

1. `lite/assets/` の `nono_sheet8u.png`・`kurogane_sheet.png`・背景素材を `Assets/Art/Sprites/` に置く（`SpriteImportSettings` が Point フィルタ・無圧縮を自動適用）
2. キャラシートは Sprite Editor で分割しなくてよい（`SpriteFrameAnimator` が実行時に分割し、Pivot を下中央にする）
3. **Project Settings > Player > Active Input Handling** を `Both` にする（本スクリプトは旧 Input Manager を使う。新規プロジェクトの既定が新 Input System のみの場合、そのままだと実行時に例外になる）

## 3. シーン「Lakeside」の組み立て

1. **地面**：岸のジオラマを Cube や ProBuilder で作る（歩ける平地＋水際の段差）。歩行範囲の外周に透明な壁コライダーを置く
2. **水面**：Plane を水位の高さに置き、`NONO/LakeWater` のマテリアルを適用。色は夕景に合わせて調整
3. **浅瀬ゾーン**：水際の帯に Box Collider（Is Trigger）を作り、Tag を `ShallowWater` に設定（なければ Tag を追加）
4. **遠景**：山並みシルエットの板ポリや既存背景を奥に配置。手前には草・小石の小物を配置（ぼかし確認用）
5. **光**：Directional Light を夕日の色・低い角度にし、Shadow を有効化。地面と小物は影を受ける設定に
6. **ポストプロセス**：Global Volume を作り、初期値は仕様書 §4（Bloom 弱め／Depth of Field は焦点をキャラ列に／Tonemapping = ACES）
7. **キャラクター（nono）**：
   - 空オブジェクト `Player`（CharacterController、PlayerController、FootstepRipple）
   - 子に `Visual`（CylindricalBillboard、SpriteRenderer、SpriteFrameAnimator）
   - さらに子に `Shadow`（MeshFilter、MeshRenderer、SpriteShadowCaster）※メッシュは実行時に自動生成。`shadowShader` に `ShadowOnly.shader` を割り当てる
   - SpriteFrameAnimator の `sheet` に `nono_sheet8u`、`rows` = 8、`worldHeight` = 1.18
   - FootstepRipple の rippleMaterial に `NONO/RippleRing` のマテリアルを設定
8. **ライバル1体**：同じ構造で PlayerController だけ外し、静止配置（`sheet` = `kurogane_sheet`、`rows` = 3、`worldHeight` = 1.12、`idleFps` = 1.6）
9. **カメラ**：Main Camera に CameraFollow を付け、target に Player（距離・高さ・画角の既定値は lite 版と同じ）
10. **タッチ UI**：Canvas にスティックの外枠 Image（VirtualJoystick）と内側ノブ Image を左下に配置し、PlayerController の joystick に外枠を割り当て

## 4. ビルドと公開

1. メニュー **NONO > Build WebGL**（またはバッチモードで `BuildWebGL.Run`）
   - Decompression Fallback と Brotli 圧縮が自動で設定される
2. 出力（`Build/WebGL`）をリポジトリ `ukos/nono-hd2d` の `unity/` にコピーして push
3. iPhone Safari で開き、検証リスト §2〜§3（ロード時間、fps、タブ落ち、発熱）を実測して記録

## 既知の割り切り（試作用）

- 入力は旧 Input Manager 前提（Input System パッケージは使わない）
- 水面はリアルタイム反射なし。物足りなければ仕様書 §3 の段階を上げる
- 影プロキシのバイアスは URP の標準設定に依存する。影が浮く／埋まる場合は Light の Shadow Bias を調整
- キャラクターの接地は CharacterController の高さで合わせる（足元＝ルート位置）

## 5. 地方（リージョン）の追加と今回の追加機能

- 地方は `Editor/RegionData.cs` の `RegionDef` を足すだけで作れる。`BuildRegionScene.Run` → `BuildLakesideScene.Run` → `BuildWebGL.Run` の順に実行
- 奥行き：陸の地方は `DeepenBy`（2.8）だけ北に広げ、北端の出口も同じだけ奥へ移動する。奥ほどキャラが小さくなる（`DepthScale`）
- 地方名ラベル：`RegionLabel`（画面左上、白・太字）。WebGL には日本語の端末フォントが無いため、`Fonts/RegionLabelFont.ttf`（Noto Sans JP 太字・OFL の切り出し、約55KB）を `Assets/Resources/` に置く。地方名を増やしたら `Tools/subset.py <元のNotoSansJP.ttf> Editor/RegionData.cs <出力.ttf>` で作り直す
- 足跡：`Footprints`＋`Decal.shader`（雪・砂で数秒かけて薄れる）。`Toxic`/`Ice`/`SnowGround` は沼・氷湖・オアシスと雪原の表現用
- `Editor/ProceduralRuins.cs`：枯れ木・アーチ・柱・鳥居・宝箱・霧・大樹・吊り橋・ランタン・光の筋などを手続き生成
- 遠景の背景画像は `Tools/make_*_backdrop.py` で生成。ブラウザ実機テストは `Tools/webtrip3.mjs`（全地方巡回）・`webtrip4.mjs`（足跡）
- **Asset Store の素材（Altar、Palm など）は公開リポジトリに含めない**。`Assets/ThirdParty/` はローカルのみ。無い場合その props は表示されない

## 2026-12-07 追加
- 地方：氷河、紅蓮の火山、機械遺跡、大溪谷、霞の竹林、妖怪の里、ジャングル（全16地方）、大迷宮（入るたびに地図が変わる）
- BGM（著作権切れの曲を含む17曲）：`Tools/bgm/render.py`（`ex.mjs` で lite の SONGS を書き出し）。ogg は Unity の `Assets/Resources/BGM/` に置く
- 雪・砂のふかふか、砂嵐、キャラ用の光のシェーダー、歩行シート nono_sheet8z3
- Asset Store の原本（Shrine Pack など）は `Assets/ThirdParty/` に置き、このリポジトリには入れない
