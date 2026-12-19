# Unity 6.3 URP と Blender 5.2.5 を組み合わせる実装メモ

2026-12-19　対象は海辺の町の学校と競技場。長さはすべて m。位置は原則 (x, y, z) で、東・上・北の順。事実と提案を分けた。寸法と許容差はゲーム内の設計値。

**最初の作業は、北の階段1か所で手すりだけを交換すること。** 既存の校舎、走路、車道、地形全体の生成方法を変更しない。既存シーンを上書きせず、比較用の区画または複製で行う。

### まず実行すること

付属の「手すり付き階段_Blender試作.zip」をAssetsの外に展開し、stair_kit フォルダーで実行する。生成済み見本は Models にある。Blenderの実行ファイル名は環境に合わせる。

~~~text
blender --background --factory-startup --python-exit-code 1 --python stair_kit.py -- --config site.json --out Build --render --blend
blender --background --factory-startup --python-exit-code 1 --python verify_steps.py
~~~

最初の行は生成・撮影、次の行は2回の再生成比較。日常は --render と --blend を外す。終了コードが非0なら取り込まない。README.txt にPowerShell例と任意のUnity検査を収録。**今回の比較に必要な項目は第1・3・7節**。公式資料と機能別の判断は第5節にまとめた。

## 1　この町での担当案

| 対象 | 担当 | 作り方と理由 |
|---|---|---|
| 地形の台、土の斜面、切土・盛土、舗装、歩道への取付、前庭 | C# | 道の計画高を先に決め、土を合わせる。道と土の境界を同じ頂点列から作れる |
| 階段、坂、踊り場 | C# | 踏面・蹴上げ・横断面・衝突判定を同じ数列で作る。平場の面を二重にしない |
| 擁壁、縁石、手すり | 併用 | C# が上下端・曲がり・見付高さを計算して断面を押し出す。Blender は笠石の端、曲げ管、根元と継ぎ手。特殊な曲げだけ確定した線から一括生成 |
| 透ける柵、高さ1.8、約370 | 併用 | Blender は柱、金具、標準パネル1枚。C# が門・隅・勾配変化で区切り、鉛直な柱と斜めの上下桟を作る |
| 部活門2か所各4、正門6、前庭8×8 | 併用 | 開口・戸袋・扉軌跡・舗装はC#。門柱頭、蝶番、取っ手、扉の原型はBlender。可動扉を固定柵に結合しない |
| スタンド約90 | 併用 | C# が段床・横通路・昇降段・開口・柱芯・屋根の勾配を決める。Blender は4人掛け1組、柱脚、梁の接合、軒先の断面 |
| 単体の座席原型、金具、テントなど | Blender | 今のPython計算と自前のOBJ・PNG出力を継続。複数箇所に置けるローカル原点を取る |
| 校舎と体育館 | C# | 既存の建物生成を維持。必要な場合だけ共通の金具を追加 |

**使い分けの判断**　門を1か所動かしただけで数百 m の柵をBlenderで焼き直す設計を避ける。C#の1〜2秒の再生成を維持する。Blenderで得られた利点のうち、面ごとのUV割当・色表・断面形状は通常の計算でも作れる。まずC#に「距離からUVを返す関数」と「断面を線に沿わせる関数」の2つを加える。

## 2　位置と高さの受け渡し案

### 正本と更新手順

1. C# の設計値を唯一の正本にする。門、通路幅、平場、計画高、排水用の横断勾配を先に確定。既存地形は切盛量を求める資料とする。
2. C# で面を分割する。始終端・門・平場・曲折・勾配変化・支柱・断面変化の位置を必ず含める。カーブ上の点は弦と設計線の誤差から追加する。中心線のサンプルだけでは外側の長さや左右の高さを復元できない。
3. 汎用原型は一度書き出し、C# が配置。特注形状だけ、下のJSONを作業用フォルダーに出す。Blenderは入力値を検算し、形、UV、検査値を書き戻す。高さを独自に地形へ投影し直さない。
4. 正常終了、入力照合、ファイル検査を通過した組だけをUnityに反映。作業途中のファイルをAssetsに置かない。再生成時は同じIDの旧結果を入れ替え、既存の .meta を保持。失敗時は直前の合格品を残す。
5. 原型のキャッシュはローカル形状、密度、色表、生成器、必要なBlender版で判定。位置だけの変更は配置表だけを更新。絶対座標を含む配置情報の検査は毎回行う。

| 本番JSONの項目案 | 内容 |
|---|---|
| schema, units, axes, id, origin | 版、m、X東 Y上 Z北、安定したID、世界原点。回転があればローカル基底も明記 |
| sections[] | 駅程 s は水平累積長。断面ごとに center, left, right の局所XYZ、区間種別、接合ID、必要なら上下端。各点は x,y,z のあるオブジェクト |
| joins[], supports[], gaps[] | 境界の全頂点と順序、支柱の接地点・上端、門の開口と動作禁止域。JsonUtility向けには入れ子配列を行オブジェクトで包む |
| profile, density, materials, lod, inputHash | 断面・密度・色表・段階・入力照合用の値。結果側に入力ID、境界、非対称な検査点、三角形数、範囲、ファイルのハッシュを返す |

同梱の site.json は北向き直階段専用の縮小版。origin は最下段の蹴上げ下端中央、upper は最上段の蹴上げ上端中央。世界座標から差を取り、OBJは局所座標にする。本番の不規則な階段は各段端の座標列を渡す。

### 継ぎ目と軸

- **面の所有者を1つにする。** 舗装の下の地表三角形を外周で切り、外の地表と舗装の縁を同じ位置・同じ分割数で接続。片方だけ中間点があるT字接続を残さない。平滑な継ぎ目には同じ法線、段鼻や壁際には別の法線を割り当てる。土の斜面が急なら擁壁を入れる。重なる面を微小量持ち上げて解決しない。
- **最終面で検査。** 勾配は 100 × |Δy| / hypot(Δx,Δz)。左右・中心で、全折点と区間内を調べる。三角形内の勾配と接合段差も記録。階段の蹴上げ、壁、法面には歩道の5%判定をかけない。歩行帯に元地形が突き出す面積、同一平面の二重描画、意図しない穴は0。境界・接地の許容誤差は初期値0.001。高さ関数の一致だけで済ませず、最終メッシュ同士で照合する。
- **単位は一度だけ変換。** 1マス=4 と 1 Unity unit の長さは別設定。標準の原型は1座標単位=1 m。地図の親だけに unitsPerMetre を掛ける。既存が1 unit=4 mなら0.25、1 unit=1 mなら1。親の下の原型の localPosition も m のまま。インポート倍率と親の二重変換を禁止。
- **軸は入口で固定。** この町の座標 (東,上,北) を Blender 内部 (東,北,上) にする。添付の自前OBJだけは「現状の取り込みがX反転」という仮定で (−東,上,北) を出力。Blender内部からこのOBJへは行列式が正。全OBJ共通の規則とはみなさない。取り込み後、上り方向 +Z、段高1.4、全幅3.4、東側だけの金具を検査。失敗時は変換を1か所で直す。負のTransformを物ごとに置かない。
- 独自変換で向きが反転するときは面順・法線・接線の符号を一組で整合させる。Unityは正面から時計回り。インポーターの処理まで含め、上向きの踏面と横からの片面表示で確認する。
- **形式の採用案**　静止した原型は既存のOBJ＋PNG＋JSONを継続。FBXは階層、可動部の親子、アニメ等をまとめる必要が出たら試す。glTFは利用可能なインポーターを確認し、glTFast等の導入が必要なら今回は保留。生成済みの .blend は確認用にAssets外へ保存。

## 3　学校と競技場のつなぎ

前回のA案を仮置きする。元図の北柵をそのまま使うと、連絡区画の途中を塞ぐ。新しい競技場境界と学校境界を作り、旧柵・旧地表・古い衝突面を範囲内で撤去する。

| 順 | C# で確定する形 | その場で点検 |
|---|---|---|
| 1 | 区画 x=36.9〜61.5、z=52〜61。競技場門 (39.9,0,52)、学校門 (39.9,1.4,61)、各有効4。学校平場を門まで延長 | 旧地形の高さと切盛差を出す。門開口に支柱・戸袋・手すりがない |
| 2 | 直階段は x=39.9、z=55.1→57.9。蹴上げ1.4÷9≒0.15556を9回。踏面0.35を8枚。最上面は平場。前後3.1ずつ | 3.1＋2.8＋3.1=9。最後の高さは直接1.4に合わせる。有効3、左右の固定帯各0.2、全幅3.4 |
| 3 | 上の坂は z=59.5、x=42→58、高さ1.4→0.7。折返しは x=58〜61、z=52.3〜60.7、高さ0.7。下は z=53.5、x=58→42、高さ0.7→0。幅各2.4 | 水平16に0.7、各4.375%。折返しは水平。各端を同じ高さで階段前後の平場へ接続。折返しに手すりを突き通さない |
| 4 | 坂の間の高低差は x=42 で1.4、x=58 で0。上下の端線から壁、法面、必要な防護を作る。外側の土も接続 | 土が舗装より上に出ず、壁の両端に穴がない。折返しの外側余白は南北各0.3。手すり・門の引戸が競合すれば区域を広げる |
| 5 | 段と坂の接地点から鉛直な柱を置く。Blenderの原型と曲げ部を接続。外周は門と曲がりと勾配の折点で切る | 区間長 L、仮の最大柱間 p に対し区間数 ceil(L/p)。実間隔 L/区間数。両端柱の重複0。地面と下桟の離れを中間でも検査 |
| 6 | 段別の足位置、移動用の簡易斜面、歩けない斜面、門の開閉を別に設定 | 放課後に学校から階段と坂の両方で場内へ到達。閉門時は侵入不可。俯瞰、近景、目高1.5で撮影 |

階段キットの本体には上下それぞれ0.75の平場がある。全体OBJを採用する場合だけ、x=38.2〜41.6、z=54.35〜58.65 の範囲を本体に任せる。門までの平場の残りは両側2.35。**手すりだけを使う場合はC#が平場全部と階段を持つ。**

## 4　90 m スタンド

**先に衝突を解く。** 事実表の現スタンドは x≒−8〜32、z≒−49.2〜−44.9。中心 x≒12 のまま90にすると x≒−33〜57。同じ奥行なら本部テント x=33.6〜39、用具庫 x=48.2〜59.8 の両方に平面で重なる。旧資料の外寸と端点には丸め差があるので最終判定は実メッシュで行う。

| 順 | 実装案 | 点検 |
|---|---|---|
| 1 | まず x=−60〜30 の仮箱を置く。前後は従来位置付近。本部テント・用具庫を保つ案 | 西の照明、走路曲線、ベンチ、南柵、屋根の張出しを再検査。前案の x=−12 の回り込みと仮設便所候補を更新。収まらなければ短縮または分割 |
| 2 | 南口 (x=16,z=−55.8) から裏通路 z≒−52.3 へ。仮の背面入口中心 x=15 と −15 に奥行方向の通り抜けを確保 | 先に段床を欠いた通路を確保。4段のまま低い客席下をトンネルにしない。人の頭と手すり、屋根、観客の列が干渉しない |
| 3 | 10ずつ9区画。仮に通常区画は幅2.25の4人掛けを横に4組。入口区画は中央の席を外す。通路、昇降階段、踊り場の必要幅を優先して組数を減らす | 通路から全列へ行ける。客席段差と階段の1段を別に計算。前側の余地は約2.9しかないので走路側を主入口にしない |
| 4 | Blenderで1組分の座面、背、脚、座面下の横材、固定具を作る。原点は接地面中央。北を向く。C#で各段へ配置 | 真横で座面の厚み、脚の下の空き、背の傾きが確認できる。席と段床の貫通を検査 |
| 5 | C#で屋根・柱・手すりを配置し、Blender製の柱脚、梁の接合、軒先を足す | 前後列の着席視点から走路への線が前席や柱で遮られない。後方・真横・人物目線・俯瞰を出す |
| 6 | 近景は個別の脚、遠景は座面と背の連続形。区画別に切替 | 遠景も出入口と階段の空きが残る。席数より可視区画数、三角形、描画時間を確認 |

以上はゲーム用の仮寸法。実施設の収容人数、避難計画、構造強度を保証するものではない。

前案の南口内側を高さ−0.47に保つ場合、x=15 の近い入口に0.47の段差が残る。ここには昇降段を置き、裏通路の x=12→−9 で21かけて高さ0へ上げる案なら、約2.24%で x=−15 の入口につながる。実装前に南口と裏通路の最終高を取り直す。

## 5　公式資料で確認したことと、この町での採否

### Blender 5.2 系

[5.2 LTS の版一覧](https://www.blender.org/releases/5-2/)に5.2.5の記載がある。以下は公式仕様の調査。試作が実際に使った範囲は第7節に分けた。

| 項目 | 公式資料で確認した機能 | 今のPython計算に足す価値と採用案 |
|---|---|---|
| a　モディファイア | [種類](https://docs.blender.org/api/5.2/bpy_types_enum_items/object_modifier_type_items.html)・[評価後の形](https://docs.blender.org/api/5.2/bpy.types.Depsgraph.html)・[OBJ出力](https://docs.blender.org/api/5.2/bpy.ops.wm.html#bpy.ops.wm.obj_export)。モディファイアを作り、評価後のメッシュを取得、または適用して出力できる | **高**　Bevelで座面の縁、Solidifyで成形板の厚み。**中**　Booleanは金具の複雑な穴に限定。**低**　Arrayは規則反復、Curveは原型の変形でよいときだけ。Weldは指定した継ぎ目、Decimateは遠景の試作だけ。段鼻・接地面・門幅を自動処理に任せない |
| b　ジオメトリノード | [グループ](https://docs.blender.org/api/5.2/bpy.types.GeometryNodeTree.html)・[点への配置](https://docs.blender.org/manual/en/5.2/modeling/geometry_nodes/instances/instance_on_points.html)・[5.2の入力変更](https://developer.blender.org/docs/release_notes/5.2/python_api/)。Pythonでノードを作り、つなぎ、入力値を設定できる | **今は低**　階段や等間隔の座席は既存のループで十分。複数形状を曲線に沿わせる加工を使い回す段階で検討。点群はC#の確定値を使う。柱を鉛直に保ち、傾きは桟にだけ渡す。OBJで一体化する場合にだけ実体化 |
| c　断面の押出し | [Curve to Mesh](https://docs.blender.org/manual/en/5.2/modeling/geometry_nodes/curve/operations/curve_to_mesh.html) と[カーブの断面](https://docs.blender.org/manual/ja/5.2/modeling/curves/properties/geometry.html)。曲線と輪郭断面から管・形材を生成できる | **高**　手すりの端の丸い返し、異形の笠石向き。端面、ねじれ、曲がりの内側の自己交差を検査。単純な縁石はC#で連続押出し |
| d　UV | [Meshの面コーナー](https://docs.blender.org/api/5.2/bpy.types.Mesh.html)・[UV操作](https://docs.blender.org/api/5.2/bpy.ops.uv.html)。コーナー別UVの指定、島の縮尺の均一化や配置が可能 | **固定密度は自前が有利**　面の実長で割り当てる。自動展開や詰め直しの後に全体を拡縮すると32・64が崩れる |
| e　陰 | [Cyclesの焼き込み](https://docs.blender.org/manual/en/latest/render/cycles/baking.html)。AOを画像やカラー属性に焼ける。画像はUVとアクティブな画像テクスチャ等を要する | **中**　椅子の継ぎ目や梁下の複雑な凹みに限定。規則的な段下は絵で1段暗くする。頂点色を使うなら受け渡し形式とシェーダーの対応を検証。今回はPNG優先 |
| f　LOD | [Decimate](https://docs.blender.org/manual/en/5.2/modeling/modifiers/generate/decimate.html)で面数を減らせる | **規則形では低**　先にボルト・中桟を省き、管の断面を12角から6角へ。手すりの端、座席の背、開口は残す。縮小して見比べる |
| g　検査 | [BMesh](https://docs.blender.org/api/5.2/bmesh.types.html)・[重複頂点探索](https://docs.blender.org/api/5.2/bmesh.ops.html#bmesh.ops.find_doubles)・[Mesh](https://docs.blender.org/api/5.2/bpy.types.Mesh.html)で辺・体積・頂点・三角形を調べられる | **高**　生成側と別の方法で検算。Mesh.validate はデータを直すことがあるため、コピーで実行し変更があれば不合格。閉じた部品ごとの検査と物同士の干渉検査を分ける |
| h　画面なし撮影 | [CLI](https://docs.blender.org/manual/en/5.2/advanced/command_line/arguments.html)・[CyclesのGPU条件](https://docs.blender.org/manual/ja/latest/render/cycles/gpu_rendering.html)・[EEVEEの制限](https://docs.blender.org/manual/en/5.2/render/eevee/limitations/limitations.html)。EEVEEはGPUを使用。CyclesのIntel oneAPI指定には対応機種の条件がある | **高**　Iris XeではCyclesのCPUを基準とし、EEVEEは動作確認後に任意。日常は形だけ検査、変更区画だけ低サンプルで撮影。最終の色はUnity URPで比較 |

**実装時の注意**　Arrayには新旧の仕様がある。古い記事のUI操作を再生せず、型・出力数を確認。通常は bpy.data と modifiers.new を使う。選択状態、アクティブ物体、編集モード、画面領域を前提にする操作は避ける。

~~~python
# Blender側の抜粋。ob は局所寸法が m、等倍の原型。接合面を動かさない部品だけに使う。
bevel = ob.modifiers.new(name="SeatEdge", type="BEVEL")
bevel.width, bevel.segments = 0.012, 2
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
evaluated = ob.evaluated_get(dg)
mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=dg)
try:
    mesh.calc_loop_triangles()
    print(len(mesh.loop_triangles))
    # 必要な頂点・法線・UV・三角形をこの中でコピー。物体の変換も一度だけ反映する。
finally:
    evaluated.to_mesh_clear()
~~~

標準OBJ出力を選ぶ場合は bpy.ops.wm.obj_export の apply_modifiers、apply_transform、forward_axis、up_axis、export_triangulated_mesh と評価モードを明示する。自前の変換済み座標に標準の軸変換を重ねない。5.2のノード入力は、作成した入力ソケットを sock、設定済みモディファイアを mod とすると、通常の数値入力なら `getattr(mod.properties.inputs, sock.identifier).value = 2.0` の形。旧来の添字代入コードや表示名への依存を避ける。

### Unity 6.3 URP

| 公式資料で確認したこと | この町での提案 |
|---|---|
| [形式一覧](https://docs.unity3d.com/6000.3/Documentation/Manual/3D-formats.html)・[モデルの倍率と軸](https://docs.unity3d.com/6000.3/Documentation/Manual/FBXImporter-Model.html)・[面順](https://docs.unity3d.com/6000.3/Documentation/Manual/mesh-index-data.html)・[glTFast](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.14/manual/index.html)。標準対応形式にOBJとFBXがある | 現行OBJを優先。原型を読み込んだ直後に向きと倍率を検査 |
| [SRP Batcher](https://docs.unity3d.com/6000.3/Documentation/Manual/SRPBatcher.html) はCPUの描画状態更新を減らす。[最適化の選択表](https://docs.unity3d.com/6000.3/Documentation/Manual/optimizing-draw-calls-choose-method.html)はURPでSRP BatcherとGPU Resident Drawerを推奨 | SRP Batcherを維持。材質を共有しても、Rendererの数、影、深度などにより描画は複数回になる。待機所の＋57〜84の内訳は未測定 |
| [GPU Resident Drawer](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/gpu-resident-drawer.html) はForward+、対応する計算シェーダー環境、MeshRenderer等を要する。[対象物の条件](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/make-object-compatible-gpu-rendering)もある | Forward+を既に使う場合は同一の4人席や標準柵に試す。SRP Batcher有効、BRG VariantsはKeep All、Instanced Drawing、Static Batchingは無効。MaterialPropertyBlockを避ける。通常のGPU Instancingのチェックを一律に付けない |
| [手動結合](https://docs.unity3d.com/6000.3/Documentation/Manual/combining-meshes.html) では一部が見えると結合全体が描かれる。[Mesh.CombineMeshes](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Mesh.CombineMeshes.html) で結合できる | 通常ForwardならまずEditor側で材質と区画別に結合。結合元は処理中に読み出せる状態にし、同じ材質・ライトマップ条件でまとめる。結合後は元の描画を止める |
| [Graphics.RenderMeshInstanced](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Graphics.RenderMeshInstanced.html) は明示的な一括描画。グループ単位で可視判定 | 配置行列を既に管理し、同じ形が非常に多い場合の別案。このAPIでは対応シェーダーと material.enableInstancing が必要。最初から独自の描画管理を増やさない |
| [Mesh LOD 自動生成](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/lod/mesh-lod/mesh-lod-generate-lods) は入力条件がある。[LODの種類](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/lod)・[Point設定](https://docs.unity3d.com/6000.3/Documentation/Manual/texture-type-default.html) | 手すりは明示的なLODGroup。近・遠で形が異なるので自動簡略化を重ねない。切替は画面上の大きさで決め、俯瞰と人物目線の両方で確認 |
| [Rendering Profiler](https://docs.unity3d.com/6000.3/Documentation/Manual/ProfilerRendering.html)と[Frame Debugger](https://docs.unity3d.com/6000.3/Documentation/Manual/FrameDebugger.html)で回数と描画の内訳を追える | Batches、Draw Calls、SetPass、三角形、CPU描画スレッドとGPU時間を別々に記録。GPU時間を取れない機種では未測と記録 |

## 6　絵の密度と描画単位の実装案

- UV0は、面上の距離 u,v、密度 D、区画の左下ピクセル X,Y、画像幅 W、高さ H から ((X+uD)/W, (Y+vD)/H)。斜面は実長、管は軸の長さと断面の周長を使う。水平16、高低差0.7の坂の表面は約16.015。32なら約512.49画素相当。踏面0.35は11.2画素相当。形を丸めず、終端で端数を受ける。
- 90×64=5,760、370×64=23,680画素。長さ全部を1枚に展開しない。同じ区画を繰り返す。アトラス内の反復は継ぎ目で面を分割し、UVを区画の先頭に戻す。画像全体のRepeatを小区画に使わない。
- 原型ごとのPNGを量産すると材質が分かれる。石・金属など描画条件が同じ物には用途別の共通アトラスと sharedMaterial を使う。区画ID・画素範囲・密度・余白をJSONで固定。既存の区画を詰め直さない。通常の不透明部と金網のAlpha Clippingは分ける。遠景は金網を省略する案も比較。
- 原画は材料ごとに4色。白のBase Color、Point、非圧縮、縮小なしを出発点とする。余白は同色で延長。試作は3画素。ミップを使う場合は遠方で隣の色が混入しないか別途点検する。Pointでも照明後の色数は4に固定されない。
- AOは遮蔽なしを1とし、暗さの段を例として round(3×clamp(AO,0,1)) で0〜3に落とす。材料別の色表から選び直し、既存の暗部に二重に焼かない。夕日方向の影はUnity側に残す。共有UVへ異なる場所のAOを重ねない。焼き込み用の重複なしUVを別に設けるか、原型に共通の陰だけを焼く。画面上まで厳密に4段にする場合だけ専用シェーダーを再検討。
- 結合の初期値は柵10〜20ごと、階段は1区間、座席は10の1区画、屋根は別。1本ずつのボルトや階段1段ごとにRendererを作らない。1周やスタンド全部を結合しない。C#の配置情報を残し、可動門・当たり判定・近遠切替を別管理。区画間で見え方が違うなら分割長を変えて計測する。

## 7　最初の比較と検収

**比較は北階段の手すり交換1件。** 初めに第3節の段床を今のC#で1基だけ作る。AはC#製の簡易手すり、Bは同じ階段と同じ支柱位置に RailPair.obj。A・Bとも左右を1メッシュにし、材質数と影の設定も合わせる。各側の支柱は局所 z=0.175、0.875、1.925、2.625、x=±1.6。全体版は寸法の見本。Aの階段に全体版を重ねない。

1. 比較画面用には同じ背景・同じカメラ位置関係で左右に並べる。性能は同じ場所でAかBの一方だけを表示して測る。非比較物、時計、カメラ、解像度、品質、描画経路、乱数を固定。
2. 真上、俯角約23°、目高1.5で、金具の東西、手の届く高さ、端の返し、根元の浮き、段鼻、シルエットを確認。支柱脚8点が接地し、手すりが有効幅に入らないこと。
3. Playerで例として60フレーム待って300フレームずつ3回。CPU・GPUの中央値と遅い側の95パーセンタイル、描画回数、三角形、再生成時間を記録。Frame Debuggerで本体・影・深度を切り分ける。観測時の停止を時間測定に混ぜない。
4. 接地と幅が合格し、近景か人物目線に差があり、時間の悪化が反復のばらつき内なら採用。遠景だけ悪化すれば RailPairFar.obj へ切替。三角形数の減少を描画回数や速度の改善として報告しない。

| 添付試作で実測 | 結果 |
|---|---|
| 近景一体版 | 階段84＋手すり4,412＝4,496三角形。1材質、512×512、4材料×4色 |
| 遠景 | 同じ階段84＋手すり296＝380三角形。手すり単体で約93.3%減 |
| 機械検査 | Blender 4.3.2 の別プロセス2回と通常PythonでOBJ4点・MTL・PNG・JSONの7点がバイト一致。OBJ4点をBlenderへ再読込。確認用 .blend の画像内蔵も確認 |
| 変形試験 | 3〜14段×有効幅2.5・3・4の36通りを計算。5種類の不正入力は拒否。閉じた部品ごとの辺、向き、重複座標、退化面、UV密度、接地をチェック |
| 未検証 | Blender 5.2.5実行、Unity 6.3でのC#コンパイル、実地形との接続、最終描画・性能、全三角形間の干渉、任意UV島の重なり。固定具は意図した食い込みを含む。単一の一体ソリッドではない |

本番の追加検査では、部品の外接箱が交わる候補だけ三角形同士を比較し、接合を許可する組をID登録。UVも島の外接矩形で絞った後に三角形の正面積の重なりを検出し、共有登録済みのUV0だけ除外する。木、ベンチ、通行人、扉の移動域も最後に再検査する。
