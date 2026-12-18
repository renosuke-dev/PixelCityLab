# 相談：Phase 4 のライブ感の手法（ChatGPT の意見。原文の写し）

- 受け取った日：2026-12-18。本人が ChatGPT に頼み、返ってきた答えを、相談役のチャットに貼った
- 依頼文：`Docs/依頼文_Phase4のライブ感の手法_ChatGPT_20261218.md`
- ChatGPT が一緒に作った詳細版：`Docs/相談_岬のジオラマ_動きと撮影の実装メモ_ChatGPT_20261218.md`
- 相談役が比べた結果：`Docs/調査_Phase4のライブ感_実現の手法_20261218.md` の第8節
- 下は、原文のまま（相談役は、手を入れていない。文中のリンクの一部は、ChatGPT の画面の中だけで開く物）

---

# 結論

**今回は「今のまま」をおすすめします。** Unity 6.3＋URPを継続し、新しいパッケージ、自作シェーダー、有料ツールの追加は見送ります。

すでに風・波・煙・光・人物・撮影の仕組みがあるため、かなり有利な状況です。相談役の8案も、大筋で賛成です。ただし、灯台の光、舟の揺れ、水ぎわのもや、動画撮影には修正をおすすめします。

Claude Codeにそのまま渡せるよう、実装方法・代替案・撮影手順・公式資料のURLをまとめた詳細版も作成しました。

**:chatgpt-content-reference{index="17"}[岬のジオラマ_動きと撮影の実装メモ.md](sandbox:/workspace/scratch/af37c0ac526d/岬のジオラマ_動きと撮影の実装メモ.md)**

以下、**公式確認済みの事実・私の提案や推測・実機での要確認事項**を区別して説明します。

---

# A. 今の道具で実現する方法

## 1. 添付絵で特に効果が大きい動き

**【私の評価】**

添付絵には、画面の左上・左下・右側に、それぞれ独立した見どころがあります。この構図を生かすと、少ない動きでも見応えが出ます。

| 優先度 | 対象 | 期待する効果 | 追加の手間 |
|---|---|---|---|
| S | 海面と夕日の反射 | 画面全体に生命感が出る | 小〜中 |
| S | 灯台の光の回転 | この場面を象徴する演出になる | 小〜中 |
| S | 滝・岩に砕ける波 | 左側の崖に迫力が出る | 小 |
| A | 草・木・煙 | 同じ場所に風が吹いていると感じる | 小 |
| A | 舟の揺れ・帰港船 | 港が実際に使われていると感じる | 小〜中 |
| A | 窓の点灯・ランタン | 人の暮らしと時間の経過を感じる | 小 |
| B | 階段を歩く人・カモメ | 場面の広さが伝わる | 中 |
| B | 洗濯物・猫 | 見返した時の発見になる | 小〜中 |
| C | 水ぎわのもや | 奥行きや湿度が出る | 中 |

私なら、**海面・灯台・滝の3つに最も時間を使います。**

## 2. 相談役の8案のレビュー

**【提案・推測】** 数値は最初に試す設定です。

| 案 | 判定 | 修正・追加したいこと |
|---|---|---|
| ① 洗濯物 | ◎ 採用 | 3コマをA→B→C→Bの順で再生。上辺を固定し、既存の突風と連動 |
| ② ランタン | ○ 修正 | まず±5%で試す。光の輪だけを変化させ、灯ごとにタイミングをずらす |
| ③ 灯台 | △ 要修正 | 板を単純に回すと横向きで消える。光軸に沿って板の形を更新する |
| ④ 舟 | ○ 修正 | 手前は上下±1画素、傾き±0.5〜1°から。大きな漁船は振れを小さく |
| ⑤ もや | △ 要修正 | 網点を流すとちらつきやすい。網点の位置を固定し、もやの輪郭だけ変える |
| ⑥ 猫・カモメ | ◎ 採用 | 待機時間を長くする。猫は12秒に1回、耳が動く程度でも十分 |
| ⑦ 決まった道 | ◎ 採用 | 航路も同じ仕組みに含める。階段は踏み面の位置を生成時に記録 |
| ⑧ 動画撮影 | ○ 採用 | 公式APIで実現可能。時間管理・描画後の取得・バッチ実行に注意 |

大きな抜けは、**海面の反射、帰港船の航跡、滝つぼの泡、各演出の時間管理**です。

## 3. 動かしたい物ごとのおすすめ手法

**【提案】** すべて既存の仕組みと標準機能の範囲で試せます。

| 対象 | おすすめ | 控えの方法 |
|---|---|---|
| 草 | 既存Shader Graphの風 | 手前のみ動かす |
| 木の葉 | 既存の風で葉先を揺らす | 外周の葉だけ |
| 海 | 絵の移動＋既存の白波 | 白波だけ動かす |
| 滝 | 縦に絵を送り、下に3コマの泡 | 泡だけ動かす |
| 洗濯物 | 3コマ・6fps | 突風時のみ2コマ |
| 煙 | 既存Particle System＋風 | 煙突を2本に限定 |
| 窓 | 家ごとに時間差で点灯 | 船小屋だけ点灯 |
| ランタン | 3段階の明るさ変化 | 手前の1灯だけ |
| 灯台 | 光軸に沿った加算の板 | 見える範囲だけ板を移動 |
| 係留船 | 水線を中心に上下・回転 | 上下だけ |
| 帰港船 | 3点の航路＋V字の航跡 | 直線移動 |
| 空のカモメ | 楕円の一部を滑空＋時々羽ばたく | 1枚絵で滑空 |
| 杭のカモメ | 2コマの首振り | 静止 |
| 寝ている猫 | 耳・尻尾だけ2〜3コマ | 静止 |
| 階段の人 | Blenderで歩き8コマ＋点列移動 | 一方向4コマ |
| 遠くのもや | 標準の霧の色を徐々に変更 | 固定 |
| 水ぎわのもや | 小さな網点板1枚の形を変化 | 滝の泡で代用 |
| 日没の空・光 | 既存の時刻制御で色をゆっくり変更 | 空と環境光のみ |

特に、船・人物・カモメには共通の「指定した道を進む処理」を用意すると、今後のゲームにも使い回しやすくなります。

### 素材作成の分担

| 道具 | 今回担当させるもの |
|---|---|
| Codexの画像生成 | 洗濯物、猫、カモメ、泡、反射の原案 |
| Blender | 歩行のコマ撮影、必要に応じた船の形の調整 |
| Meshy | 岩、小舟1種類、漁船1種類 |
| UnityのC# | 移動、回転、明るさ、コマ送り、撮影 |

小舟4艘・漁船2艘をすべて別モデルで生成する必要性は低いです。塗装、積み荷、向きで変化を付ければ、Meshyのクレジットを節約できます。

---

## 4. 水面への映り込み

**今回、最もおすすめしたい追加演出です。**

### 夕日の光の道

添付絵では、画面右側の海に縦長の金色の反射があります。

固定カメラという条件を生かし、次の方法で作ります。

1. 金色の短い横線が、縦に途切れながら並ぶ絵を作る。
2. 奥は細く、手前ほど幅を広げる。
3. 水面の少し上に貼る。
4. 横線の一部だけ変えた4コマを用意する。
5. 6fpsで切り替える。

光の道全体の位置は固定します。個々の光が現れたり消えたりする部分だけを動かします。

### 窓・ランタンの反射

| 光源 | 水面の表現 |
|---|---|
| 夕日・残照 | 長い金色の光の道 |
| 船小屋の窓 | 短い橙色の横線の集まり |
| 桟橋のランタン | 数画素の小さな反射 |
| 灯台 | 必要なら光が海を通過した時だけ明るくする |

窓の点灯と反射の出現を同時にすると、説得力が増します。

**【公式確認】** URPの標準Unlitには、加算合成、両面描画、透明部分の切り抜きがあります。一方、リアルタイムの反射プローブは6方向の描画を伴います。今回の構図では、反射用の絵を置く方法が有利と判断します。[docs.unity.com](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/built-in/shaders-in-universalrp/reference/unlit-shader?utm_source=chatgpt.com)

[URP Unlit公式資料](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/unlit-shader.html) ／ [反射の負荷](https://docs.unity3d.com/6000.3/Documentation/Manual/RefProbePerformance.html)

---

## 5. Timelineと追加パッケージ

### 導入済みの機能

**【公式確認】** Timelineは物の表示・非表示やアニメーションを時間順に管理できます。C#からトラックを作成し、指定時刻の状態を計算することも可能です。[docs.unity3d.com](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/trk-add.html?utm_source=chatgpt.com)

| 機能 | 今回の判断 | 用途 |
|---|---|---|
| Timeline | △ | 点灯、歩き出し、帰港の演出順を管理 |
| AI Navigation | 不要 | 決まった経路なので探索不要 |
| Test Framework | ○ | コマ数、点灯順、経路の検査 |
| Visual Scripting | 不要 | C#で共通化できる |
| Input System | 不要 | 操作がない |

今回は、C#で演出の開始時刻を一覧にする方が短時間で済むと考えます。

今後、イベントムービーを何本も作る段階になれば、Timelineの価値が上がります。

### 追加する価値のある公式パッケージ

| パッケージ | 今回 | 追加を検討する条件 | 代替 |
|---|---|---|---|
| Recorder | △ | 通常Editorで動画を頻繁に撮影 | MediaEncoder |
| Splines | △ | 複雑な曲線経路が増える | 点列・楕円 |
| Cinemachine | 不要 | カメラを動かす | 固定カメラ |
| VFX Graph | 不要 | 大量の特殊効果が必要 | 標準Particle System |
| 2D Animation | 不要 | 骨組みで2Dキャラを動かす | 既存のコマ送り |

Unity 6.3向けにRecorder 5.1.8、Timeline 1.8.13、Splines 2.9.2の公式掲載を確認しました。ただし、RecorderにはEditorのバッチ実行で録画が開始されないという公式の制約があります。今回の制作体制では特に重要です。[docs.unity.com](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-recorder?utm_source=chatgpt.com)

[Timeline](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.timeline.html) ／ [Recorderの既知の制約](https://docs.unity3d.com/Packages/com.unity.recorder@5.1/manual/KnownIssues.html) ／ [Splines](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.splines.html)

---

## 6. Iris Xeで重くなりやすい所

**【公式確認】** Iris XeはメインメモリをCPUと共用します。Unityも、描画する画素数、追加の影、カメラ数、半透明の重なりを負荷の要因として挙げています。[intel.com](https://www.intel.com/content/www/us/en/support/articles/000020962/graphics.html?utm_source=chatgpt.com)

**【私の優先対策】**

| 負荷の原因 | 危険度 | 避け方 |
|---|---|---|
| リアルタイムの水面反射 | 高 | 反射の絵で表現 |
| 多数の影付きランタン | 高 | 発光の板と地面の光だまり |
| 大きな半透明のもや | 高 | 小さい切り抜き板に限定 |
| Meshyの細かすぎる形 | 高 | Blenderで面数削減、形の使い回し |
| 草や葉の板の重なり | 中〜高 | 見えない部分を減らす |
| 撮影時の画像読み出し | 中〜高 | 1枚ずつ保存、メモリ再利用 |
| 船の上下移動・回転 | 低 | 通常のC#で十分 |
| 数人のコマ送り | 低 | 既存方式を継続 |

今回の大きな利点は、**実際の描画速度が24fpsに届かなくても、24fpsの動画を作れること**です。

たとえば、1枚の描画・保存に0.5秒かかっても、288枚なら約144秒で撮影できます。これは計算例で、実機の測定値ではありません。

[Unity 6.3のURP負荷対策](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/configure-for-better-performance.html) ／ [Intelのグラフィックスメモリ解説](https://www.intel.com/content/www/us/en/support/articles/000020962/graphics.html)

---

## 7. ドット絵の絵柄を守る方法

**【おすすめの初期値】**

| 対象 | 用意する絵 | 更新頻度 |
|---|---:|---:|
| 動画全体 | ― | 24fps |
| 舟・灯台・経路移動 | ― | 24fps |
| 草・葉・波の移動 | ― | 24fps |
| 歩行 | 8枚 | 8fps |
| カモメの羽ばたき | 3〜4枚 | 8fps |
| 洗濯物 | 3枚 | 6fps |
| 海の反射 | 4枚 | 6fps |
| 猫・杭のカモメ | 2〜3枚 | 動く時だけ4〜6fps |

24fpsを選ぶ理由は、4・6・8・12fpsで均等にコマを切り替えられることです。

### ドットの格子にはどこまでそろえるか

ここは重要です。

**1mに32ドットという素材の密度と、完成動画の1画素は別のものです。**

- 絵の読み込みはPoint（隣の色を混ぜない方式）を基本にする。
- 人物の足元、猫の接地位置、洗濯物の上辺は全コマで固定する。
- 舟や人物の移動計算は小数のまま行う。
- 画面上でちらつく物だけ、最終的な表示位置の整数化を試す。
- 網点の模様自体を毎フレーム移動させない。

特に、舟の揺れ幅は素材の2ドットで決めず、完成動画で何画素動いて見えるかを確認してください。

[Unityの画面座標変換](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Camera.WorldToScreenPoint.html) ／ [テクスチャの読み込み設定](https://docs.unity3d.com/6000.3/Documentation/Manual/texture-type-default.html)

---

## 8. 動画撮影の方法

相談役の⑧は、**公式資料で実現可能と確認できました。**

| 項目 | 推奨設定 |
|---|---|
| 解像度 | 1280×720 |
| 動画時間 | 12秒 |
| 動画速度 | 24fps |
| 撮影枚数 | 288枚 |
| 保存形式 | MP4・H.264 |
| 静止画 | 動画と同じ描画結果からPNG保存 |

### 実装上の注意

| 注意点 | 対応 |
|---|---|
| 時間の固定 | `Time.captureFramerate = 24` |
| 時間のずれ | `unscaledTime`を使う演出を確認 |
| 煙の再現性 | 乱数の初期値を固定 |
| 動画の保存 | `MediaEncoder.AddFrame()`で1枚ずつ追加 |
| 保存終了 | `Dispose()`で動画ファイルを閉じる |
| 自動実行 | 撮影時は`-nographics`を付けない |

MediaEncoderはEditor専用です。また、`Time.captureFramerate`による時間固定は、実時間を参照するすべての処理には適用されません。[docs.unity.com](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/time/capturedeltatime?utm_source=chatgpt.com)

もう一つ重要なのは、**Editorのバッチ実行では`WaitForEndOfFrame`が動作しない**ことです。

既存のRenderTexture撮影処理を利用し、必要に応じてURPの描画完了通知や手動描画機能を使ってください。[docs.unity.com](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/waitforendofframe?utm_source=chatgpt.com)

公式資料はすべてUnity 6.3版です。

- [Time.captureFramerate](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-captureFramerate.html)
- [MediaEncoder](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Media.MediaEncoder.html)
- [H.264の映像設定](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Media.VideoTrackEncoderAttributes.html)
- [URPの手動描画](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/User-Render-Requests.html)

---

# B. 別の道具を使う案

## 1. 比較結果

**【私の評価】**

| 形 | 道具 | 見た目・手間の改善 | 移行負担 | このPCとの相性 | おすすめ度 |
|---|---|---|---|---|---|
| 現状 | Unity継続 | 既存機能を最大限活用 | なし | ○ | ★★★★★ |
| 形1 | FFmpeg追加 | 動画の品質調整・再変換 | 極小 | ◎ | ★★★★☆ |
| 形2 | Blender EEVEE | 光や材質の調整 | 大 | △ | ★★☆☆☆ |
| 形2 | Blender Cycles | 精密な光・反射 | 大 | △〜× | ★★☆☆☆ |
| 形3 | Godot | 動画撮影の自動化 | 非常に大 | ○ | ★★☆☆☆ |
| 形3 | Unreal Engine | 高度な映像演出 | 非常に大 | ×寄り | ★☆☆☆☆ |

相性は公式の動作条件と現在のPC構成からの推測です。

## 2. 形1　UnityにFFmpegだけを追加

**追加するなら、これが第一候補です。**

FFmpegは、コマンドで画像や動画を変換するソフトです。

Unityで連番PNGを保存し、最後にFFmpegでMP4へ変換します。

| 項目 | 評価 |
|---|---|
| 良くなる所 | 圧縮品質を変えて何度でも動画化できる |
| 失うもの | PNGの保存容量と書き込み時間 |
| 作り直し | 撮影処理の一部だけ |
| AIによる操作 | コマンドだけで可能 |
| スマホへの再利用 | 動画・連番画像を利用可能 |

**【実際に検証済み】** 今回、別のLinux環境でテスト用連番PNGを変換し、1280×720・24fps・288枚・12秒のH.264動画になることを確認しました。

なお、追加ソフトを避けたい場合は、既存のBlenderでも連番画像から動画を作れます。[ffmpeg.org](https://ffmpeg.org/ffmpeg-formats.html?utm_source=chatgpt.com)

[FFmpeg公式](https://ffmpeg.org/) ／ [Blenderの動画出力](https://docs.blender.org/manual/ja/5.2/render/output/introduction.html)

## 3. 形2　場面全体をBlenderで作る

Blenderには主に次の2つの描画方式があります。

| 方式 | 特徴 | 今回の懸念 |
|---|---|---|
| EEVEE | GPUを使った高速描画 | Iris Xeの性能が制約になる |
| Cycles | 光の反射を物理的に計算 | CPU描画に時間がかかる |

**【公式確認】** Blender 5.2のCyclesでIntelのGPU描画を利用するには、Xe HPG世代のIntel Arcが必要です。今回のIris Xeは対象外です。EEVEEも描画にはGPUを使用します。[Blender 5.2 LTS Manual](https://docs.blender.org/manual/ja/latest/render/cycles/gpu_rendering.html?utm_source=chatgpt.com)

Pythonによる画面なしの操作には適しています。

ただし、今回の目標であるドット絵の質感では、物理的に正確な反射を導入することで、必ずしも目標絵に近づくとは限りません。

**Blenderは引き続き、人物のコマ撮影やモデルの調整に使うことをおすすめします。**

## 4. 形3　ゲームエンジンを替える

### Godot

Godotの特に魅力的な所は、動画撮影が標準機能に含まれていることです。

コマンドから解像度・fps・撮影枚数を指定できます。互換描画方式はOpenGL 3.3対応の内蔵GPUを最低条件としています。C#も利用できますが、Android向けC#対応は公式資料上、実験段階です。[Godot Engine (stable) documentation in English](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html?utm_source=chatgpt.com)

[Godotの動画撮影](https://docs.godotengine.org/en/stable/tutorials/animation/creating_movies.html) ／ [動作条件](https://docs.godotengine.org/en/stable/about/system_requirements.html)

### Unreal Engine

映像制作機能は充実しています。Pythonやコマンドによる撮影にも対応しています。

ただし、公式推奨環境はメモリ32GB、グラフィックスメモリ8GB以上で、今回のPCは推奨環境を下回ります。[Epic Developer Community](https://dev.epicgames.com/documentation/unreal-engine/hardware-and-software-specifications-for-unreal-engine?utm_source=chatgpt.com)

[Unreal Engineの動作条件](https://dev.epicgames.com/documentation/unreal-engine/hardware-and-software-specifications-for-unreal-engine)

### 既存資産をどこまで引き継げるか

**【推測】**

| 既存資産 | FFmpeg追加 | Blender移行 | Godot移行 | Unreal移行 |
|---|---|---|---|---|
| ドット絵 | ◎ | ◎ | ◎ | ◎ |
| 生成済み3Dモデル | ◎ | ○ | ○ | ○ |
| C#建物生成 | ◎ | 作り直し | 一部流用 | 作り直し |
| 風の計算式 | ◎ | 一部流用 | 一部流用 | 一部流用 |
| Shader Graph | ◎ | 作り直し | 作り直し | 作り直し |
| 光・天気の仕組み | ◎ | 作り直し | 作り直し | 作り直し |
| 撮影処理 | 一部変更 | 作り直し | 標準機能で代替 | 作り直し |
| AIのコマンド操作 | ◎ | ◎ | ◎ | ○ |

Godotは新規開発なら有力な選択肢ですが、現在の資産を考えると、乗り換えのメリットは小さいです。

## 5. 料金・使用条件

**【公式確認済み・2026年12月18日時点】**

| 道具 | 料金・主な条件 |
|---|---|
| [Unity Personal](https://unity.com/products/unity-personal) | 条件内で無料。直近12か月の財務基準は20万米ドル。[Unity](https://unity.com/products/unity-personal?utm_source=chatgpt.com) |
| [FFmpeg](https://ffmpeg.org/legal.html) | 無償。構成によりLGPLまたはGPL。ゲームへの同梱時はライセンス確認が必要。[ffmpeg.org](https://ffmpeg.org/legal.html?utm_source=chatgpt.com) |
| [Blender](https://www.blender.org/about/license/) | 無料。本体はGPL。自作の画像・動画は商用利用可能。[Blender](https://www.blender.org/about/license/?wvideo=akzb57a5z3\&utm_source=chatgpt.com) |
| [Godot](https://godotengine.org/license/) | 無料・MITライセンス。エンジンを含むゲーム配布時は著作権・許諾文の表示が必要。[Godot Engine](https://godotengine.org/license/?utm_source=chatgpt.com) |
| [Unreal Engine 5.9](https://www.unrealengine.com/news/whats-changing-in-the-unreal-engine-eula-with-5-9?lang=ja) | 2026年12月10日の規約変更で、静止画・動画のみの制作は無料。通常の配布ゲームは製品ごとの生涯総収入100万ドル超の対象収入に原則5%。[Unreal Engine](https://www.unrealengine.com/news/whats-changing-in-the-unreal-engine-eula-with-5-9?lang=ja\&utm_source=chatgpt.com) |

なお、Meshyについては、無料プランで生成したモデルはCC BY 4.0によるクレジット表記が必要です。有料プランで生成した非公開モデルは、適切な入力素材を使用している場合、クレジット不要と案内されています。将来のスマホゲームへの流用を考え、生成時のプランを記録しておくと安心です。[Meshy Help Center](https://help.meshy.ai/ja/articles/16102098-can-i-use-meshy-assets-commercially?utm_source=chatgpt.com)

---

# C. 最終提案

## 1. 私ならこういう12秒の動画にします

**【演出案】**

| 時間 | 主な見せ場 |
|---|---|
| 0〜3秒 | 夕映えの海がきらめき、沖の漁船が港へ近づく |
| 3〜6秒 | 中央の階段を人が上り、家の窓が順番に点灯する |
| 6〜9秒 | 灯台の光が暗くなった空をゆっくり横切る |
| 9〜12秒 | 船小屋の窓が灯り、水面に反射が現れる。猫が耳を動かす |

全編を通じて、草木、煙、白波、滝、舟の揺れが続きます。

大きな動きを同時に集中させず、眺めている人の視線が自然に移るようにします。

静止画は、灯台の光が横に伸びた7.5秒付近を候補にします。

## 2. 8時間の使い方

**【見積もり】** 地形や建物の生成、主要素材がある程度準備できている場合です。

| 順番 | 作業 | 時間 |
|---|---|---:|
| 1 | 2秒間の動画出力テスト | 30分 |
| 2 | 静止画の構図・光・色の調整 | 90分 |
| 3 | 海面反射・白波・滝・既存の風と煙 | 90分 |
| 4 | 灯台・窓・ランタン・舟の揺れ | 60分 |
| 5 | 帰港船・航跡・階段の人物 | 90分 |
| 6 | 洗濯物・カモメ・猫・もや | 45分 |
| 7 | 動画確認・修正・最終出力 | 75分 |
| | **合計** | **8時間** |

**地形・建物・船の素材づくりも含めてゼロから8時間の場合は、添付絵の密度と全演出を達成するのは厳しい**と考えます。その場合は静止画の制作に4時間を確保し、帰港船、歩行、小動物を次回に回します。

## 3. 判断が変わる条件

| 将来の状況 | 検討するもの |
|---|---|
| 動画の圧縮でドットが崩れる | FFmpeg |
| イベント動画を何本も制作する | Timeline |
| 長い道路を多数の車や人が移動する | Splines |
| カメラが移動・接近する | Cinemachine |
| 静止画の光や反射を最優先し、制作時間に余裕がある | Blenderでの全景描画 |
| 新しいGPU搭載PCで大規模な映像を作る | Unreal Engine |

## 4. 実機で確認すべきこと

今回、公式仕様は確認しましたが、現在のUnityプロジェクトやIris Xe上での実測はできていません。

最初の2秒間・48枚の撮影で、次の3点を確認してください。

- 網点や海の反射が、動画にした時にちらつかないか。
- PNGとMP4で明るさやドットの鮮明さが変わらないか。
- 草・煙・波が、撮影中も同じ時間の進み方で動くか。

---

**私の最終的な意見は、今回の実験ではUnityを継続し、動きの演出を作り込む方が、完成度と将来の再利用性の両方で有利というものです。**

特に、固定カメラを生かした水面の反射と、既存の風・光・時刻を連動させる仕組みは、今後の街経営ゲームや陸上育成ゲームの背景演出にも価値のある実験になると思います。