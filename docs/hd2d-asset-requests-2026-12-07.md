# 足りない素材の探し方（妖怪の里・霞の竹林・ジャングル）

作成日：2026-12-07 ／ 目的：3 地方の最終到達イメージに寄せるために、今は計算で作っている物を実物の素材に置き換える。
計算で作った物（竹、町家、敷石、蔓など）は残してあるので、素材が見つかった物から順に差し替えられる。

## 0. 探すときの共通条件（外すと使えない）

1. **商用利用可、改変可、ゲームに組み込んだ形での再配布可**（CC0、または Unity Asset Store の標準ライセンス）。「非商用のみ」「再配布禁止」は不可。
2. **Asset Store の原本は公開リポジトリに入れない**。Unity で取り込み、ビルド結果（WebGL）にだけ入る形にする。CC0 の素材は原本を置いてよい。
3. **形式**：3D は FBX / glTF（.glb）、画像は PNG / JPG（PBR 一式なら diff・nor_gl・rough）。
4. **容量**：現在の WebGL ビルドは約 50MB で上限ぎりぎり。**モデルは 1 個 500 三角形前後まで、テクスチャは 1k（1024px）まで**。差し替えのときは、同じ分だけ他の素材を削る。
5. 出典（URL とライセンス名）を必ず控える。`docs/` に一覧を残す。

## 1. 優先度 高：キャラ（妖怪の里の住人）

| 欲しい物 | 仕様 | 探し方・作り方 |
|---|---|---|
| 河童、狐面の子、天狗 | **ドット絵の歩行シート**。**3 列×3 行**（既存の NPC `kogane_sheet.png` などと同じ）、1 コマの高さは主人公の約 0.8〜1.0 倍、背景透過 PNG | 既存素材は見つかりにくい。**画像生成**で nono と同じ画風（細かいドット、黒に近い縁取り）にそろえて作るのが現実的。プロンプト例：`pixel art character sprite sheet, 3 columns x 3 rows, kappa (green turtle-shell yokai), front / side / back view, walking frames, transparent background, 16-bit fantasy RPG style` |

行の意味は既存の NPC シートに合わせる：1 行目＝正面、2 行目＝横、3 行目＝背面。各行 3 コマ（立ち・歩行 A・歩行 B）。

## 2. 優先度 高：敷石（石畳）のテクスチャ

- **ambientCG**（https://ambientcg.com 、CC0）：`PavingStones`、`Cobblestones`、`Tiles`、`Ground`（苔むし）。**1K-JPG** を選び、Color・NormalGL・Roughness を取る。
- **Poly Haven**（https://polyhaven.com/textures 、CC0）：`cobblestone_floor`、`mossy_cobblestone`、`stone_path` 系。
- 欲しい見た目：苔むした不ぞろいな平石（竹林、ジャングル）と、雨に濡れた暗い石畳（妖怪の里）。
- 検索語：`paving stones moss`、`cobblestone wet`、`stone path mossy`、`flagstone`

## 3. 優先度 高：ジャングルの植物（葉と蔓と花）

- **Poly Haven**（モデル、CC0）：`fern`、`monstera`、`banana_plant`、`jungle` 系、苔むした岩（`rock_moss_set` など）。
- **Quaternius**（https://quaternius.com 、CC0）：Stylized Nature、Ultimate Nature。低ポリで WebGL 向き。
- **Kenney**（https://kenney.nl 、CC0）：Nature Kit。
- **Unity Asset Store**（無料から探す）：`jungle plants`、`tropical foliage low poly`、`stylized vines`、`orchid flower`。
- 欲しい物：①広い葉の草（モンステラ、バナナ）、②シダ、③太い蔓（垂れ下がる、絡む）、④蘭の花、⑤苔むした大岩。
- **注意**：葉は透過（アルファ切り抜き）のテクスチャを使うことが多い。ポリゴン数が少ないのに見栄えが良いのは、この形式。

## 4. 優先度 中：竹と町家と天守

- **竹**：Poly Haven `bamboo`、Quaternius、Asset Store の `bamboo` 無料パック。検索語：`bamboo stalk low poly`、`bamboo forest`。太くて節がはっきりした物が欲しい（最終イメージの竹は幹が太い）。
- **日本家屋・町家**：Asset Store の `Japanese village`、`Edo town`、`machiya`、`feudal Japan`。Sketchfab は **CC0 か CC-BY** の物だけ（CC-BY は出典表示が必要）。検索語：`japanese townhouse low poly`、`edo street`。
- **天守**：`japanese castle`、`tenshu`、`Himeji`。遠景に置くだけなので、**500 三角形以下の簡易版**で十分。
- **提灯**：`paper lantern low poly`、`chochin`（紙の質感の発光）。
- **手水鉢、石灯籠、鳥居**：`stone lantern`、`tourou`、`torii`。

## 5. 優先度 中：水（小川）

- **Unity Asset Store**：`stylized water shader URP`、`river water` の**無料で URP 対応**の物。WebGL で動くこと（コンピュートシェーダーが要る物は不可）。
- 欲しい見た目：浅い透明な水、底の石が透けて見える、ゆるいさざ波。
- 当面は自作の板（`NONO/Toxic` シェーダー）で出す予定。

## 6. 優先度 中：ジャングルの遺跡

- `mayan temple`、`aztec pyramid`、`overgrown ruins`、`jungle temple` の低ポリ。苔と蔦つき。
- Poly Haven、Quaternius、Asset Store の `ruins`。

## 7. 遠景の背景画像

- 別紙の `docs/hd2d-backdrop-generation-brief-2026-12-06.md` に従って作る。
- 新しい遠景を作ったら `assets-src/` に置いてください（夜明けの湖は `assets-src/lake-dawn-backdrop.jpg` を正本として取り込み済み）。

## 8. 素材が見つかったら Claude に伝える内容

1. 素材の URL とライセンス名、2. ファイル（FBX / PNG など）の置き場所、3. どの地方のどの物と差し替えたいか。
Claude が Unity に取り込み、容量と見た目（実機のスクリーンショット）を確認して差し替える。
