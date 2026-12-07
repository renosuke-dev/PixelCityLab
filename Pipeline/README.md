# 整形の道具（Pipeline）

ChatGPT などで作った原案の画像を、ドット絵のテクスチャに整形し、検査する道具です。Phase 1 で相談役が手で書いた計算（`Docs/参考_整形スクリプト_相談役/`）を、同じ手順・同じ値で作り直しました。素材の自動生成パイプライン構想（`Docs/メモ_素材の自動生成パイプライン構想_20261207.md`）の「④整形」と「⑤検査」の一部です。原案を作る部分（外部サービスへの接続）はありません。

- 作り：.NET 9（このPCに入っている）の C#。**外部のパッケージは使っていません**（PNG の読み書きも自前）。Python は入っていないため使っていません。
- Unity のプロジェクトの外にあり、Unity とは関係なく動きます。`SourceArt/テクスチャ整形済み/` と `Assets/` には書き込みません。

## できること

| 処理 | 内容 | 相談役の元の処理 |
| --- | --- | --- |
| `fit` | 向きのない絵を、全体 N ドットに読み取り直す（減色してから、マスごとに一番多い色） | `fit_fixed` |
| `resynth` | レンガ・瓦・石：目地の線を見つけて1個ずつ読み取り、決めたドット数で組み直す | `resynth` |
| `cutout` | 房・草：背景（マゼンタ）を透明にし、4つに分け、余白を詰め、同じ大きさのマスに並べる | `fit_key`・`split`・`tidy`・`pack` |
| `adjust` | 色の調整（彩度・明るさ・色寄せ） | `adjust` |
| `adjustGreens` | 緑だけの色相・彩度・明るさ（花の白や黄色は動かさない） | `adjust_greens` |
| `liftDarks` | 暗い所だけ持ち上げる | 暗い房のメモ |
| `multiply` | チャンネルごとに掛ける | 石の明るさ |
| `softenJoints` | 瓦の左右の継ぎ目を弱める | `soften_vertical_joints` |
| `quantize` | 減色だけ | `quant` |
| `grass`・`road` | 計算で作る芝生・車道 | `make_grass`・`make_road` |

ほかに、検査（合否と警告）と、原案のドット数の推定ができます。

## 実行のしかた

PowerShell で、プロジェクトのフォルダ（`PixelCityLab`）から：

```
.\Pipeline\pixelpipe.cmd run                         # レシピを全部実行（比較・検査・推定も）
.\Pipeline\pixelpipe.cmd run wall_brick_02_hi        # 1つだけ
.\Pipeline\pixelpipe.cmd inspect 画像.png wall_brick_02_hi   # 1枚を、そのレシピの決まりで検査
.\Pipeline\pixelpipe.cmd estimate 原案.png            # 原案の全体のドット数を推定
```

- 出力は `Pipeline/runs/日付_時刻/`（Git には入れない）。整形後の画像、`比較/`（左：今の整形済み、中：作り直し、右：±8 を超えて違う画素を赤）、`結果.md`（比較・検査・推定の表）。
- 1回の `run` は10件で約6秒。
- `pixelpipe.cmd` は、.NET の利用状況の送信（テレメトリー）を止めてから動かします。`dotnet` を直接使うときは、環境変数 `DOTNET_CLI_TELEMETRY_OPTOUT=1` を付けてください。

## レシピの書き方

`Pipeline/recipes/素材名.json` に1素材1ファイル。`//` の行は説明（読み飛ばされる）。

```jsonc
{
  "name": "wall_brick_02_hi",                    // 出力のファイル名
  "description": "外壁のレンガ",
  "source": "SourceArt/テクスチャ原案/brick-wall-gen-20261206.png",   // 原案（計算で作る絵は書かない）
  "reference": "SourceArt/テクスチャ整形済み/wall_brick_02_hi.png",  // 比べる相手（なくてもよい）
  "kind": "tile",                                // tile＝繰り返す絵、sprite＝部品を並べた絵、single＝繰り返さない絵
  "expect": { "width": 224, "height": 256 },     // 検査で求める大きさ。4の倍数でない理由があれば "sizeException": "理由"
  "pattern": { "brickW": 16, "brickH": 8, "shift": 8 },   // 並びの決まった絵だけ：1個の幅、段の高さ、段ごとのずれ
  // "parts": 4, "cell": 48,                     // 部品の絵だけ：個数と、マスの大きさ
  "steps": [                                     // 上から順に実行する
    { "op": "resynth", "brickW": 16, "brickH": 8, "columns": 14, "rows": 32,
      "rowGap": 25, "colGap": 60, "rowDarkPercent": 22, "colDarkPercent": 20, "colors": 24 }
  ]
}
```

| op | 値（省略時の値） |
| --- | --- |
| `fit` | `dots`、`dotsY`（=dots）、`colors`（14）、`key`（`none`／`narrow`／`wide`） |
| `resynth` | `brickW`、`brickH`、`columns`、`rows`（省略で見つけた段の数）、`rowGap`・`colGap`（線どうしの最小の間隔、画素）、`rowDarkPercent`（15）・`colDarkPercent`（12）（暗い方から何％までを線の候補にするか）、`colors`（16） |
| `cutout` | `dots`、`colors`（20）、`key`（`wide`）、`cell`、`align`（`center`／`bottom`） |
| `adjust` | `sat`（1）、`val`（1）、`hueTo`（[r,g,b]、なし）、`mix`（0） |
| `adjustGreens` | `dh`（0）、`sat`（1）、`val`（1） |
| `liftDarks` | `below`（0.35）、`a`（0.10）、`b`（0.92）：明るさ v が below 未満なら v = a + b×v |
| `multiply` | `r`・`g`・`b`（1） |
| `softenJoints` | `tile` |
| `quantize` | `colors` |
| `grass`・`road` | `size`（512）、`seed` |

新しい素材は、近い素材のレシピを写して、原案のファイル名と値を変えるのが早いです。ドット数が分からないときは `estimate` を使います（当たらないこともあります。下の「分かっている限界」）。

## 検査の項目としきい値

仕様（`Docs/絵柄仕様.md`）に反するものは**不合格**、見た目の指標は**警告**です。警告は数値だけで良い絵を捨てないためのもので、見て判断します。

| 項目 | 扱い | しきい値 | 理由 |
| --- | --- | --- | --- |
| 大きさ | 合否 | レシピの `expect` と同じ、かつ4ドットの倍数（`sizeException` があれば免除） | 仕様「部品の寸法は4ドットの倍数」。「何マス分か」は 1マス128ドットで割って表示 |
| 色数 | 合否 | 64色以下 | 仕様は「12〜24色ほど。色数では縛らない」。そのため、減色されていない（ぼかし・グラデーションが残る）ことだけを落とす。今の絵は最大47色 |
| 半透明の画素 | 合否 | 0 | ドット絵は透明か不透明のどちらか。半透明は切り抜きの失敗 |
| 左右の明るさの偏り（繰り返す絵） | 警告 | 左半分と右半分の明るさの差が平均の6%超 | 仕様「左右どちらかが明るい描き方はしない」。今の絵は最大2.0% |
| 左右の明るさの偏り（部品の絵） | 警告 | となりの画素との明るさの差の偏りが ±0.10 超 | 部品は形が左右対称でないため、半分ずつの平均では形まで拾う（草の房で −8% と出た）。変化の向きで見る |
| 1個の幅・段の高さ・ずれ | 合否 | レシピの値の半分〜1.5倍の範囲で、レシピの周期の強さが最強の0.8倍以上、段ごとのずれがレシピ±1 | 幅は明るさの「変わり目」の周期で測る（瓦は継ぎ目を弱めてあり、明るさそのものでは半分の幅と読み違えた） |
| 継ぎ目 | 警告 | 端どうしの差が、内側の同じ位置（周期の切れ目）の境目の最大の1.15倍超 | 並びのある絵では、目地の境目はもともと大きい。同じ種類の境目どうしで比べる |
| 輪郭に残った背景色 | 合否 | 0画素 | 背景色の見分け方（narrow）か、色相がマゼンタの範囲 |
| 切り出せた個数 | 合否 | レシピの `parts` と同じ | |

窓とドアの検査（桟がつながっているか、鏡板の数）は作っていません（窓とドアを整形の対象外にしたため）。

## 分かっている限界

- **減色**：相談役は Pillow の MEDIANCUT を使っていた。ここでは自前のメディアンカットなので、パレットの色が少しずれる。今の整形済みとの一致率は、並び・形は同じでも 90〜99.5%（レンガが一番低い）。
- **計算で作る絵（芝生・車道）**：乱数の実装が numpy と違うので、同じ種でも別の絵になる（画素の一致は 16%・38%）。色の割合はほぼ同じ（差 0.00・0.02）。
- **窓とドア**：相談役が原案の構成と色を見て手で描き直した物なので、対象外にした。描く処理を作る場合は、`04_snippets.py` のメモ（枠2ドット、桟の位置、鏡板4枚、ノブ3×3）が出発点になる。
- **ドット数の推定**：6件中3件が2%以内で当たった（草の房、葉、芝生）。房の2件は推定が約2倍（原案の描画の格子が細かく、相談役は房の大きさに合わせて半分で読み取った可能性。推測）、幹は外れた（63.75 対 93）。推定は「候補を出す」用途にとどめ、値は見て決める。

## 注文から比較画像まで（2026-12-07 追加。Phase 2 塊A）

構想メモ（`Docs/メモ_素材の自動生成パイプライン構想_20261207.md`）5-1 の ②注文書 → ③生成 → ④整形 → ⑤検査 → ⑥仮の取り込み → ⑦撮影・比較 →（⑧本人が選ぶ）→ ⑨本番へ反映、を通す仕組みです。

```
powershell -ExecutionPolicy Bypass -File Pipeline/tools/compare.ps1 -Order wall_brick_02 -Name 外壁レンガ_左が今の採用品_右が候補A
.\Pipeline\pixelpipe.cmd promote wall_brick_02 A        # 本人が選んだあとだけ。--root フォルダ で、複製の上で試せる
```

| 段階 | 何をするか | 道具 | 置き場所 |
| --- | --- | --- | --- |
| ②注文書 | 素材1つ分の指定（種類、ドット数、1個の大きさ、色の方向、守る決まり、候補の数、生成の道具、撮り方） | 手で書く | `Pipeline/orders/注文.json` |
| ③生成 | 原案を作る。`generator`：`existing`（既存の原案を入れる）／`codex`／`procedural`（計算） | Codex、または計算 | `SourceArt/テクスチャ原案/` |
| ④整形・⑤検査 | 候補ごとのレシピで整形し、検査する。レンガの並びの絵はノーマルマップも作る | `pixelpipe order 注文` | `Pipeline/candidates/注文/`（`current.png`＝今の採用品の写し、`候補.png`、`候補_n.png`、`result.json`、`検査.md`） |
| ⑥仮の取り込み | 候補を本番とは別の置き場に入れ、標準のシーンの複製で対象の物に当てる | Unity `CandidatePreview.Prepare` | `Assets/PixelCity/Art/Textures/Candidates/注文/`、`Materials/Candidates/注文/`、`Scenes/Candidates/Preview_注文.unity` |
| ⑦撮影・比較 | 複製のシーンで、L2・同じ光・止まった風で、今の採用品と候補を順に撮る。対象の部分の明暗を数値にする。1枚にまとめる | Unity `CandidatePreview.Capture`、`pixelpipe view 注文`、`tools/compose_compare.ps1` | `Pipeline/candidates/注文/captures/`、`Captures/日付_比較_名前_光.png` |
| ⑨本番へ反映 | 選んだ候補を `SourceArt/テクスチャ整形済み/` と `Assets/PixelCity/Art/Textures/` の本番の名前に写す。写す前の素材は残す | `pixelpipe promote 注文 候補` | 差し替え前：`Pipeline/差し替え前/日時_注文/` |
| 記録 | 1行＝候補1つ。検査・見え方の欄と採否は道具が書く。本人の分数、手で受け渡した回数、Claude Code の分数、備考は手で書く | `order`・`view`・`promote` | `Pipeline/ledger.csv`（UTF-8、BOM付き） |

- 本番の素材（`SourceArt/テクスチャ整形済み/`、`Assets/PixelCity/Art/Textures/` の本番の名前、本番のマテリアル）と標準のシーンは、⑨まで変えません。
- `promote` は画像の中身だけを替えます。Assets の `.meta`（GUID と読み込み設定）はそのままなので、マテリアルの参照は切れません。大きさが変わる場合は、使う物を作り直すよう表示します。
- 撮影は Unity の RenderTexture（1280×720、sRGB）で行います。Gameビューの画面とは 1〜4/255 違うことがありますが、候補どうしは同じ方法で撮るので比べられます。

### 見え方の検査（Unity上。警告だけで、合否にしない）

対象の部分（マテリアルを光の影響を受けない黒と白に替えて2回撮り、差の大きい画素）の、画面の明るさを測ります。

| 値 | 意味 | 警告 |
| --- | --- | --- |
| 平均 | 明るさの平均（0〜255） | 今の採用品と10%を超えて違う |
| 明暗の幅 | 下から10%と90%の明るさの差（色むらの強さ） | 今の採用品の0.75倍未満、または1.33倍超 |
| 細かな明暗 | となりの画素との明るさの差の平均（模様が読めるか） | 今の採用品の0.75倍未満（模様が見えにくい）、または1.33倍超（ざらつく） |

しきい値は `CandidatePreview.cs` の `MeanWarn`・`RatioLow`・`RatioHigh`。

### ノーマルマップ（`pixelpipe normal 色の絵 出力 幅 高さ`）

Phase 1 の作り方（高さ＝目地0・面1、面の中にレンガ1個の平均との明るさの差を足す、中央差分、傾きの倍率2.0、端はつなげる）。当時のスクリプトは残っていなかったので、`pixelpipe normal-fit` で今の `wall_brick_02_hi_n.png` と比べて値を決めました（明るさを足す割合1.0で、画素の97.5%が各色±8以内、平均の差0.81）。G は画像の上が＋（Unity の既定）。瓦（のこぎり形の高さ）は作っていません。

### 計算で描く建物の部品（2026-12-07 追加。Phase 2 塊B）

| op | 値 | 絵 |
| --- | --- | --- |
| `shopWindow` | `width`、`height`、`panes`（3）、`transom`（14） | 店の窓（window_02 の構成と色） |
| `awning` | `size`（128）、`stripe`（8）、`seed` | 日よけの縞 |
| `flatRoof` | `size`（128）、`sheet`（32）、`seed` | 陸屋根の防水シート |
| `signBoard` | `width`、`height`、`inset`（2）、`seed` | 看板の板（文字なし） |

### 画像を格子に並べる（`Pipeline/tools/compose_grid.ps1`）

JSON（`title`、`cols`、`cropW`、`cropH`、`note`、`cells`＝[{`file`, `label`}]）を渡すと、各画像の中央を等倍で切り出して並べる。自然物の一覧と風のコマに使った。

### 計算で描く建物と設備の絵（2026-12-07 追加。Phase 2 建物と設備。`src/Facade2.cs`）

| op | 値 | 絵 |
|---|---|---|
| `signText` | `width`、`height`、`text`（英字の大文字と空白）、`cell`（3）、`inset`（2）、`palette`（green／navy／red／cream／white）、`seed` | 文字の入った看板。5×7のドットの文字を cell 倍 |
| `paving` | `size`（128）、`seed` | テラスの敷石 |
| `paintBase` | `size`（64）、`seed` | 塗装・金属の下地（色はマテリアルで付ける） |
| `recolor` | `hue`（0〜1）、`sat`、`val` | 色違い（source の絵の色相をそろえ、彩度・明るさを掛ける。瓦の赤茶・緑灰） |
| `render`・`woodSiding`（`board`）・`concrete`（`panel`） | `size`、`seed` | 白い塗り壁、板張り、コンクリート |
| `modernWindow` | `width`、`height`、`panesX`、`panesY` | 細い濃い灰色の枠の窓（モダンな家、大きな店のガラスの面と入口） |
| `modernDoor` | `width`、`height`、`seed` | モダンな家のドア |
| `awningColored` | `size`、`stripe`、`palette`（green／navy）、`seed` | 日よけの縞の色違い |
| `roadPaint` | `size`、`seed` | 道路の白い塗料 |
| `corrugated`・`corrugatedNormal` | `size`、`period`（8）、`seed`／`strength` | 波板と、そのノーマルマップ |
| `factoryWindow` | `width`、`height`、`cols`、`rows`、`tile` | 工場の格子窓（tile＝true は横につなげる帯の窓） |
| `shutter`・`slidingDoor` | `width`、`height`、`seed` | シャッター、倉庫の引き戸 |
| `vendingFront`・`roadSignCircle`・`roadSignTriangle`・`busStopSign` | 大きさ | 自動販売機の表、道路標識、バス停の標識 |
| `autoDoor`・`balconyDoor` | `width`、`height` | 自動ドア（ガラスの両引き戸）、掃き出し窓（2026-12-07 の直し） |
| `metalSlidingDoor` | `width`、`height`、`stiles`（2）、`seed` | 倉庫の金属の引き戸（筋かいなし。2026-12-07 の直し） |
| `roadSignSpeed` | `size`（40）、`text`（数字）、`ring`（4）、`cell`（2） | 最高速度の標識（ドットの文字に数字0〜9を足した。2026-12-07 の直し） |

### 台帳の手で書く欄（2026-12-07 追加）

```
.\Pipeline\pixelpipe.cmd set 注文 候補 列=値 [列=値 ...]   # 列がなければ右端に足す。行がなければ足す
```

- 2026-12-07 に「本人の選択の分数」「撮り直しを頼まずに選べたか」の列を足した（外壁のレンガの行）。
- `tools/compose_grid.ps1` に `scale`（整数倍に拡大）と、セルごとの `offsetX`・`offsetY` を足した。
