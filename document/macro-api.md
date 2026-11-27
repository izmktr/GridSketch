# 検証マクロ API案 v1

> 2026-11-27：ファイル指定・main(gs)による読み取り専用実行を実装しました。**実装済みの仕様は[マクロの使い方](macro-usage.md)**を参照してください。この文書は未実装の拡張案を含み、validate(gs)などは現在の入口と異なります。
更新日：2026-11-18。未実装の設計案。公開名・引数・戻り値・エラー時の扱いを定義する。

[全体設計](macro-design.md) ／ [記述例](macro-examples.md)

## 1. 共通規約と型

ホストが `validate(gs)` を呼び出す。`gs`配下だけがアプリとの接点。返されるデータは不変のスナップショットで、変更を試みた場合は例外にする。JavaScriptの通常のローカル変数や配列は自由に作れる。

主な型：

- `ObjectRef`：`id, name, kind, parentId, visible, effectiveVisible, locked, effectiveLocked`。
- `GridRef`：ObjectRefに `columns, rows, cellWidthPx, cellHeightPx` を追加。
- `TextLayerRef`：グリッド文字のObjectRefに `gridId` を追加。
- `CellRef`：`gridId, column, row, key`。
- `VertexRef`：`gridId, column, row, key`。マスの角。
- `EdgeRef`：`gridId, a: VertexRef, b: VertexRef, key`。上下左右に隣接する角の間の辺。
- `LinkRef`：`gridId, a: CellRef, b: CellRef, key`。隣接するマス中心同士のリンク。
- `StateInfo`：`id, index, objectId, objectName`。indexは現在の表示順で1から。意味の識別にはidを使う。
- `Target`：ObjectRef／CellRef／VertexRef／EdgeRef／LinkRefのいずれか。
- `CellSet`／`EdgeSet`／`LinkSet`：それぞれのRefの重複なし配列。
- `Graph`：後述の関数で作る不変の無向グラフ。ノードはCellRefまたはVertexRef。両方を同時に混ぜない。

`kind`はAPI固有の固定名。`canvas, group, frame, part, grid, border, centerBorder, gridText, fill, regionFrame, cellSwitch, edgeSwitch, image, text, line, shape`。画面の日本語名や内部enum名へ依存させない。group／frame／partなどの判定はアダプターが担当する。

### 座標と比較

- マスのcolumnは1〜列数、rowは1〜行数。左上が(1,1)。半マス座標はこの論理APIでは受け付けない。
- 頂点のcolumnは1〜列数+1、rowは1〜行数+1。左上の外角が(1,1)。CellRefとは異なる型。
- 通常の配列の添字はJavaScriptどおり0から。座標と配列添字を混同しない。
- 列が右方向、行が下方向。同じグリッドの論理座標で判定し、表示回転は反映しない。
- 辺は端点を辞書順（row、column）に並べて正規化する。リンクも同様。逆順で作っても同じkey。
- Refは `===` では比較しない。`gs.same(a,b)` または集合関数を使う。keyは同一実行内の比較に使えるが、表示文字列や保存用IDとして解析しない。
- コレクションは、マス／頂点は行→列、辺／リンクは正規化端点順、オブジェクトはレイヤーツリーの上から下への深さ優先順。
- 指定座標が範囲外、所属グリッドが異なる、型が異なる場合は `MacroInputError`。空集合やfalseへ黙って変換しない。
- `neighbors`などの列挙では、盤面外の候補を返さない。
- 省略可能な入力の未割り当てと、データの未設定にはnullを使う。0や空配列と区別する。

## 2. 入力とオブジェクト

### `gs.inputs.get(key) -> Ref | Set | primitive | null`

メタデータで宣言した入力の解決済みの値。必須入力の欠落・型不一致・所属グリッド不一致は実行前エラー。未知のkeyもエラー。任意入力の未割り当てだけnull。

対応する入力型：`grid, object, textLayer, cellSwitch, edgeSwitch, cellSet, edgeSet, linkSet, state, integer, boolean, string, choice`。state型には `owner` で切り替えオブジェクトの入力キーを指定する。integerにはmin/max、stringにはmaxLength、choiceには候補を宣言する。

`cellSet, edgeSet, linkSet`はUIで指定した元と状態を展開した集合。選択した状態がなくなった場合は空集合ではなく割り当てエラー。必須集合でも、対象が存在し、結果が空であることは許可する。

### `gs.project.info() -> { name, revision, apiVersion }`

プロジェクトの表示名と実行時リビジョン。ローカルの絶対ファイルパスは返さない。

### `gs.objects.get(id) -> ObjectRef | null`

IDで取得。存在しない場合はnull。スクリプトにIDを直書きするより入力割り当てを推奨する。

### `gs.objects.find({ kind?, name?, under?, recursive? }) -> ObjectRef[]`

kind／nameは完全一致。underは親ObjectRef、recursiveの既定はtrue。under自身は含まない。under省略時はキャンバス以下（キャンバスも含む）。同名が複数あっても先頭を勝手に選ばない。

### `gs.objects.parent(object) -> ObjectRef | null`

キャンバスの親はnull。

### `gs.objects.children(object, { recursive: false }) -> ObjectRef[]`

既定は直下のみ。子がない場合は空配列。

### `gs.objects.gridOf(object) -> GridRef | null`

オブジェクトの論理データが属するグリッド。グリッド自体なら自身。自由配置の図形や部品内部などで論理グリッドを特定できなければnull。単に画面上で重なったグリッドは返さない。

### `gs.same(a,b) -> boolean`

型・所属グリッド・正規化キー、またはオブジェクトIDで比較する。null同士はtrue。異種Ref同士はfalse。

## 3. グリッド・マス・辺

### `gs.grid.cell(grid,column,row) -> CellRef`

範囲内のマスを取得。

### `gs.grid.vertex(grid,column,row) -> VertexRef`

範囲内の角を取得。

### `gs.grid.cells(grid) -> CellSet`

矩形グリッド内の全マス。黒マス・未使用マスは除外しない。パズルの使用範囲は明示した集合との差・積で作る。

### `gs.grid.row(grid,row) -> CellRef[]`
### `gs.grid.column(grid,column) -> CellRef[]`

行は左→右、列は上→下。

### `gs.grid.rectangle(grid,column,row,width,height) -> CellSet`

左上とマス数で矩形を取得。幅・高さは正の整数。範囲外は切り詰めずエラー。

### `gs.grid.neighbors(cell, { diagonal: false }) -> CellSet`

既定は上下左右。diagonal=trueなら斜めも含む8近傍。自分自身は含まない。

### `gs.grid.side(cell, direction) -> EdgeRef`

directionは `top, right, bottom, left`。隣接するマス同士の共有辺は同じkey。

### `gs.grid.sides(cell) -> EdgeSet`

top、right、bottom、leftの順。常に4辺。

### `gs.grid.edge(a,b) -> EdgeRef`

隣接するVertexRef同士を結ぶ。通常罫線の斜めは不可。

### `gs.grid.link(a,b) -> LinkRef`

8近傍のCellRef同士を結ぶ。斜めリンクを作れるが、読む対象が縦横のみなら自動的に補完しない。

### `gs.grid.adjacentCells(edge) -> CellSet`

辺に接するマス。内側なら2個、外周なら1個。仮想的な盤面外マスは返さない。

### `gs.grid.runs(grid, { direction, activeCells }) -> CellRef[][]`

directionは `right` または `down`。activeCells内の連続する最大区間を返す。1マスの区間も含む。rightは行→区間開始列、downは列→区間開始行の順。クロスワードの単語区間を作るための補助関数。

## 4. 文字・塗り・状態・罫線

### `gs.text.get(layer,cell) -> string | null`

指定グリッド文字レイヤーの文字列。配置なし、または空文字列ならnull。空白だけの文字列はそのまま返す。別の文字レイヤーを重ねても合成しない。

### `gs.text.entries(layer) -> { cell, text }[]`

getがnullでないマスを列挙。全マスを読む場合はgrid.cellsとgetを使う。

### `gs.text.integer(layer,cell) -> { status, value, text }`

statusは `empty, valid, invalid`。valueはvalid時のみ安全に表現できる整数、それ以外null。textは元の文字列またはnull。

符号付き半角整数（`^[+-]?[0-9]+$`）を読み、JavaScriptの安全な整数範囲を超えたらinvalid。先頭0は許可する。小数・空白・全角数字を勝手に変換しない。パズル固有の正規化はマクロで明示する。

### `gs.text.characters(value) -> string[]`

書記素クラスタ単位に分ける。結合文字や絵文字をUTF-16コード単位で分断しない。Unicode正規化は行わない。1マス1文字制約の検証で利用する。

### `gs.text.join(layer,cells, { empty: "" }) -> string`

渡した順に連結。nullは指定したemptyで置き換える。空欄の有無を検証する関数ではないため、必要なら先にgetで検査する。

### `gs.fill.cells(fillLayer) -> CellSet`

セル塗りの所属マス。色・余白・透明度・表示状態は判定に使わない。

### `gs.states.list(selector) -> StateInfo[]`

マス切り替え／辺切り替えの現在の順序。見本未割り当ての状態も含み、objectId／objectNameはnull。

### `gs.states.get(selector,cellOrEdge) -> string | null`

その位置の状態ID。未設定はnull。マス切り替えに辺、辺切り替えにマスを渡すとエラー。

### `gs.states.cells(cellSwitch,stateId) -> CellSet`
### `gs.states.edges(edgeSwitch,stateId) -> EdgeSet`

状態を持つ位置の集合。stateId=nullなら有効な全マス／全境界辺のうち未設定の位置。存在しない状態IDはエラー。状態indexによる指定は設けない。

### `gs.edges.read(borderLayer) -> EdgeSet`

通常罫線のパターンを展開した論理辺。中心罫線を渡すと型エラー。線幅0、透明色、非表示でも論理的に配置されている辺を読む。

### `gs.links.read(centerBorderLayer) -> LinkSet`

中心罫線のパターン・方向指定を反映した有効なリンク。通常罫線を渡すと型エラー。内部の0始まりGridEdgeをAPIの1始まりCellRefへ変換する。

### `gs.regions.cells(regionFrame) -> CellSet`

領域枠の有効な対象マス。

### `gs.regions.groups(regionFrame) -> CellRef[][]`

対象マスをRegionLinksによる連結成分に分ける。単に隣接しているだけのマスは結合しない。リンクで結ばれていないマスは1マスの領域。枠の線色・余白は無視する。

### `gs.sources(ref) -> ObjectRef[]`

入力集合や読み取りAPIから得たマス・辺・リンクについて、元になったレイヤーを返す。幾何的に作ったRefだけなら空配列。集合演算で同一キーが重なった場合は出所を統合する。

出所はRefごとの付加情報であり、同一性の判定には使わない。例えばgrid.cellで作ったマスは、同じ位置のfill.cells由来のマスとsame=trueでもsourcesは異なり得る。結果表示先として元レイヤーも必要なら、targetsに明示的に含める。

## 5. 集合・値の検証補助

### `gs.sets.has(collection,ref) -> boolean`
### `gs.sets.union(...collections) -> Set`
### `gs.sets.intersection(a,b) -> Set`
### `gs.sets.difference(a,b) -> Set`

同じ型・同じグリッドのRef集合を処理する。unionは1個以上の集合を要求する。重複を除き、共通規約の順序で返す。空集合同士の演算は空集合。同一グリッド情報のない空配列だけでは型を決められない処理は、呼び出し側の入力型情報から補う。

### `gs.values.duplicates(entries) -> { value, targets }[]`

entriesは `{ value: string | number | boolean | null, target: Target }[]`。nullは除外。数値1と文字列"1"は別物。NaN／Infinity／オブジェクト値は受け付けない。2件以上ある値と位置の組だけ返す。

### `gs.values.sum(numbers) -> number`

有限数のみを合計。空配列は0。結果が有限数でなくなった場合はエラー。大きい整数の厳密計算用には使わない。

通常のcount・filter・map・every・someはJavaScriptの配列メソッドを使い、同じ意味のAPIを増やさない。

## 6. 接続・経路・ループ

### `gs.graph.fromEdges(grid,edges) -> Graph`

境界辺の端点をノードにする無向グラフ。使用した頂点のみを含み、未使用の盤面頂点は含めない。重複辺は1本。指定グリッド以外の辺はエラー。

### `gs.graph.fromLinks(grid,links) -> Graph`

中心リンクの端のマスをノードにする。斜め線同士が画面上で交差しても、交差地点をノードにしない。交差禁止ルールが必要ならcrossingsで別途検証する。

### `gs.graph.fromCells(cells, { diagonal: false, blockedEdges: [] }) -> Graph`

渡した全マスをノードにし、隣接する使用マスを結ぶ。孤立したマスも含む。blockedEdgesにある共有辺を越える接続は作らない。壁で区切った領域や、黒マス以外の連結性の検証に使う。

diagonal=trueとblockedEdgesの併用は初期版では不可。斜め通行時の壁・角抜けの意味を暗黙に決めない。

### `gs.graph.nodes(graph) -> (CellRef | VertexRef)[]`
### `gs.graph.degree(graph,node) -> number`
### `gs.graph.neighbors(graph,node) -> Ref[]`

graphに含まれないノードはエラー。degreeは重複を除いた接続辺数。

### `gs.graph.components(graph) -> Ref[][]`

連結成分を返す。空グラフは空配列。各成分と成分の順序は最小ノードの正規化順で固定する。

### `gs.graph.isConnected(graph) -> boolean`

空グラフはfalse、1ノードはtrue。それ以外は連結成分が1個ならtrue。

### `gs.graph.reachable(graph,start) -> Ref[]`

startを含む到達可能ノード。

### `gs.graph.shortestPath(graph,start,end) -> Ref[] | null`

辺数を距離とする最短経路。両端を含む。同じ点なら1個の配列、到達不能ならnull。同距離の経路は正規化順で選ぶ。ノード不在はエラー。

### `gs.graph.isSingleLoop(graph) -> boolean`

3ノード以上、非空、全ノードの次数が2、全体が連結している場合だけtrue。空集合や複数の輪はfalse。使用辺だけで作ったグラフに適用する。

### `gs.graph.isSinglePath(graph,start,end) -> boolean`

startとendは異なるノード。連結で、両端だけ次数1、その他の全ノードが次数2ならtrue。余分な枝や別の輪も不合格になる。

### `gs.links.crossings(links) -> { first: LinkRef, second: LinkRef }[]`

同じグリッドで、異なる2本の斜めリンクが途中で交差する組を返す。端点を共有する接続は含まない。自由なラインの曲線交差判定ではない。

## 7. 検証結果と実行制御

### `gs.report.check(id,callback) -> void`

メタデータのchecksで宣言した項目を実行する。callback内でerrorがなければ、その項目は完了扱い。ただし、他の項目の完了や探索結果を推定しない。callbackが空でも検証の実質は保証できないため、UIは宣言した項目と説明を表示する。

同じ項目の二重実行、未宣言ID、検証項目の入れ子は禁止。通常の例外は実行エラーとしてマクロを中断し、完了していない項目を残す。

### `gs.report.error(message,{ targets: [], code? }) -> void`
### `gs.report.warning(message,{ targets: [], code? }) -> void`
### `gs.report.info(message,{ targets: [], code? }) -> void`

現在の検証項目へ結果を追加。targetsは省略可。errorを出してもcallbackは続行する。同じ場所の他の問題も列挙できる。checkの外では使えない。

messageはテキストとして表示し、HTMLとして解釈しない。codeはマクロ内で安定した識別子（例：`empty-answer`）。

### `gs.report.require(condition,message,options?) -> void`

falseならerrorを追加し、その検証項目だけを即時終了する。他のcheckの実行は継続可能。グラフを作る前の入力値検査などに使う。通常の例外とは区別した専用の終了処理にする。

### `gs.report.skip(reason) -> void`

現在の検証項目をスキップとして終了。項目を成功にはしない。全体の「違反なし」表示も抑止する。

### `gs.log(message) -> void`

開発用ログ。検証結果の代わりには使わない。項目外でも利用可。ログにも件数・文字数上限を適用する。

### `gs.run.progress(completed,total,message?) -> void`

進捗表示のみ。0≦completed≦total、total>0。呼び出し頻度はホストで間引く。プロジェクトへは保存しない。

### `gs.run.checkpoint() -> void`

キャンセル・時間上限を確認し、必要なら実行を中断する。長いループ内で使う。呼ばなくても、エンジン／実行プロセス側の強制停止は機能しなければならない。

## 8. 探索API（第2段階）

この節は将来APIの方向性。第1段階ではgs.solverを公開しない。完成した答えの検証と、問題からの解の探索を別のマクロとして登録できるようにする。

### モデル作成案

- `gs.solver.model() -> Model`：有限領域の制約モデル。
- `model.integer(name,domain) -> Variable`：domainは有限の整数集合。問題の未知数を作る。
- `model.boolean(name) -> Variable`：0/1変数。
- `model.equal(variable,valueOrVariable)`：等値制約。
- `model.notEqual(variable,valueOrVariable)`：非等値制約。
- `model.allDifferent(variables)`：重複禁止。
- `model.sumEquals(variables,total)`：合計制約。
- `model.allowedTuples(variables,tuples)`：取り得る値の組を列挙。

初期の探索モデルは数独などの有限整数制約を対象にする。連結性・一つの輪・辞書条件は別の制約拡張または専用ソルバーが必要。一般のJavaScript関数を渡しただけで効率的に解けるとは扱わない。

### `gs.solver.analyze(model,{ solutionVariables, maxSolutions: 2, timeoutMs })`

返却案：`{ status, solutions, exhaustive, elapsedMs, reason }`。

statusは `none, unique, multiple, unknown`。判定基準は全体設計に従う。キャンセル・上限到達で解が0〜1個の場合はunknown。2個見つかれば探索打ち切りでもmultipleと判定できる。

`solutionVariables`は答えを表す変数。補助変数だけが異なる割り当てを別解として数えない。同じ答えへの対称性（回転・反転など）を同一視するかはパズルのルールとして別に定義する。自動的に同一視しない。

timeoutMsは実行全体の残り上限を超えられない。取得した解をキャンバスへ自動配置しない。結果はマクロの結果欄に読み取り専用で表示する。

## 9. 公開しない操作

第1段階では、文字の書き込み、状態変更、レイヤー作成・削除、表示切り替え、ファイル保存・エクスポート、外部辞書の自動取得、別タブの参照は公開しない。

将来の変更APIを設計する場合も、上記の読み取り関数の意味は変えず、専用の変更トランザクションを追加する。
