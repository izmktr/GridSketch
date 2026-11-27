# マクロの使い方（実装済み API v1）

2026-11-27。以前の macro-design / macro-api / macro-examples は拡張案を含む。現在動作する入口・APIはこの文書と `examples/macros/*.js` を参照する。

## 実行

1. プロジェクトを開き、必要なら対象のレイヤーやマスを選択する。
2. 「マクロ → 実行…」を開き、JavaScriptファイルを選ぶ。初期フォルダはアプリに同梱する `Macros`。
3. 入力項目があればレイヤーツリーから対象を選び、数値・選択肢などを指定する。
4. 「実行」を押す。ログと検証結果をフローティングウィンドウに表示する。「停止」で中断できる。
5. 対象付きの結果をダブルクリック（または選択してEnter）すると、そのページ・レイヤー・マス・辺へ移動する。複数の対象がある結果はメニューで移動先を選ぶ。強調は編集用の表示だけで、出力には含めない。

ウィンドウは開いたプロジェクトに紐づく。別タブを編集中でも、再実行は元のプロジェクトを対象にする。元のプロジェクトを閉じたら再実行できない。ウィンドウを閉じると実行も停止する。

ログをコピーできる。盤面を変更すると「編集前のデータに対する結果」と表示し、古い結果からの移動は行わない。非表示の答えも検証対象に含むが、結果への移動で表示フラグは変更しない。

入力の割り当ては実行時にプロジェクトへ保存し、Undoで戻せる。ファイルパスとマクロのコードは保存しない。コードは外部エディターで編集できる。再実行時に変更を検出した場合は再読込だけを行い、入力を確認してもう一度「実行」を押す。ファイルを選んだだけでは実行しない。

## ファイル形式

1ファイル1機能。入口は同期関数 `main(gs)`。補助関数・定数は同じファイルに自由に定義できる。モジュールのimport、Node.js・ブラウザーAPI、asyncのmainには対応しない。mainの戻り値は使用しない。

```javascript
/* @gridsketch
{
  "id": "my-puzzle.check-answer",
  "name": "答えのチェック",
  "description": "文字の空欄を確認します。",
  "apiVersion": 1,
  "inputs": [
    { "key": "answer", "label": "答えの文字", "type": "textLayer", "required": true }
  ]
}
*/
function main(gs) {
    const answer = gs.inputs.get("answer");
    const grid = gs.objects.gridOf(answer);
    for (const cell of gs.cells.all(grid)) {
        if (gs.text.get(answer, cell.column, cell.row) === "") {
            gs.report.warning("空欄です。", {
                targets: [{ ...cell, objectId: answer.id }]
            });
        }
    }
}
```

ヘッダーは任意。ヘッダーを置く場合はファイル冒頭のコメント内にJSONを書く。idは入力割り当てを保持する識別子なので、コード更新でも変えない。同じidを持つマクロは同じ入力割り当てを共有する。ヘッダーなし（またはidなし）はコードのハッシュをidに使うので、編集すると別マクロになる。

名前と説明はコードを実行せずに読み取る。APIバージョンは1。入力は32項目まで、保存するマクロの入力設定は128件まで。

## 入力定義

- `key`：半角英字で始まる英数字・アンダースコア、64文字以内、一意。
- `label`：表示名。省略時はkey。
- `type`：`object`, `grid`, `textLayer`, `cellSwitch`, `edgeSwitch`, `fill`, `border`, `integer`, `boolean`, `string`, `choice`。
- `required`：既定true。任意の未割り当てレイヤー・整数・選択肢はnull。文字列の空欄は空文字、チェックはfalseとなる。
- `grid`：所属グリッドを指定する別のgrid入力のkey。所属の不一致は実行前にエラー。
- `default`：省略時の値。booleanはtrue/false、integerは整数など。
- `choices`：choiceの候補配列。
- `min`, `max`：integerの範囲。既定−1000000～1000000。

レイヤーはIDで保存するので名前変更・並び替えに影響されない。削除された対象は実行前エラーとなり、別のレイヤーへ自動的に差し替えない。マクロの設定変更は次回実行時に保存する。

## 読み取りAPI

データは実行開始時点の不変スナップショット。プロジェクト本体や画像バイナリ、ローカルのファイルパスを渡さない。変更しようとするとエラーになる。マクロ内の通常の変数・配列は自由に編集できる。

マス・頂点は左上が `(1, 1)`、列は右、行は下。JavaScriptの配列添字は0から。表示の移動・回転やフォント装飾は論理上のマス配置には適用しない。2文字以上のセル内容も1つの文字列として取得する。

- `gs.project.info()`：プロジェクトの表示名とapiVersion。
- `gs.pages.current()` / `gs.pages.all()`：現在のページ／全ページ。ページはid, name, index（1始まり）, canvasId。
- `gs.selection.layers()`：選択中レイヤーの配列。
- `gs.selection.cells()`：選択範囲のマス配列。未選択は空配列。マウスオーバー中の辺は選択として扱わない。辺の選択取得は未実装。
- `gs.inputs.get(key)`：入力設定の値。レイヤー入力はレイヤー参照、その他はプリミティブ値。
- `gs.objects.get(id)`：レイヤー参照、存在しなければnull。
- `gs.objects.find({kind?, name?, under?, recursive?, pageId?})`：レイヤー検索。既定は現在のページ全体。under指定時はその子以下。recursiveの既定true。kind・nameは完全一致。別ページを検索する場合はpageIdを指定する。
- `gs.objects.parent(object)`：親、なければnull。
- `gs.objects.children(object, {recursive?: false})`：子の配列。
- `gs.objects.gridOf(object)`：所属グリッド、なければnull。
- `gs.cells.at(grid, column, row)`：マス参照。範囲外はエラー。
- `gs.cells.all(grid)`：行→列の順の全マス配列。
- `gs.cells.filled(layer)`：セル塗り／領域枠の対象マス配列。
- `gs.text.get(layer, column, row)`：グリッド文字の文字列。未入力は空文字。
- `gs.text.entries(layer)`：入力済みマスの配列。column, row, text, gridId, objectId, key。
- `gs.states.list(layer)`：マス／辺切り替えの状態一覧。id, name, index（1始まり）, objectId, objectName。
- `gs.states.cells(layer, stateId?)`：マス切り替えの配置一覧。stateId省略は配置済み全件。stateIdは状態番号ではなく安定したID。
- `gs.states.edges(layer, stateId?)`：辺切り替えの配置一覧。
- `gs.edges.all(layer)`：罫線・中心罫線の有効な線一覧。外枠などのパターンも展開する。column, row, vertical, diagonal, a, b, gridId, objectId, key。通常罫線のa/bは頂点、中心罫線のa/bはマス中心座標。
- `gs.same(a,b)`：参照をid／keyで比較。

レイヤー参照はid, name, kind, parentId, pageId, gridId, visible, effectiveVisible, locked, effectiveLockedなどを持つ。グリッドにはcolumns, rows, cellWidthPx, cellHeightPx, columnWidths, rowHeightsがある。可変行列の実寸はcolumnWidths／rowHeights。文字・文字フレームの本文はtext。

kindは `canvas`, `group`, `frame`, `part`, `grid`, `border`, `centerBorder`, `gridText`, `fill`, `regionFrame`, `cellSwitch`, `edgeSwitch`, `image`, `text`, `textFrame`, `line`, `shape`。

## 出力・停止

- `gs.log(message)`：開発用ログ。
- `gs.report.info(message, {targets?: []})`：情報。
- `gs.report.warning(message, {targets?: []})`：警告。
- `gs.report.error(message, {targets?: []})`：検証エラー。出力後も処理を継続。
- `gs.report.check(name, callback)`：検証項目をまとめ、開始・終了をログに出す。名前の重複・入れ子は禁止。現在の版ではchecksメタデータを必須にせず、checkの外でも結果を出せる。
- `gs.report.require(condition, message, options?)`：falseなら検証エラーを出し、現在のcheckを打ち切る。check外では実行エラーとして終了。
- `gs.report.skip(reason)`：checkを未検証として打ち切る。警告を残す。
- `gs.run.progress(completed, total, message?)`：進捗表示。0≦completed≦total、total>0。
- `gs.run.checkpoint()`：通常の関数呼び出しとして実行制約のチェックを通す。呼ばなくても停止・時間制限は有効。

targetsはレイヤー参照／マス参照／辺参照の配列（100件以内）。マスにobjectIdを加えると、そのグリッド文字などのレイヤーを選んで対象を表示できる。ログ・結果はテキストとして表示し、HTMLを解釈しない。

「実行完了」はプログラムが最後まで走った意味で、パズルの正しさや解の存在・一意性は保証しない。検証エラーと、例外による実行エラーは区別する。停止・時間切れ・例外は完了にしない。

## 実行エンジンと制限

Jint 4.18.1を使用する。CLRアクセスや外部モジュール読み込みは有効にせず、JSONから作ったデータと専用APIだけを公開する。アプリと別の非表示プロセスで動かし、停止時はそのプロセスを終了する。OSの権限を制限するサンドボックスを構築する機能ではない。

- スクリプト：256KBまで。スナップショットを含む実行リクエスト：32MBまで。
- 実行制約：200万ステートメント、再帰128段、Jintのメモリ割当制限128MB、各実行操作15秒、ホスト全体20秒。制限超過は実行エラー。
- 正規表現：250msのタイムアウト。
- ログ・結果・進捗の合計：2000件／4MBまで。1メッセージは4000文字まで。

グラフ探索・制約ソルバー・盤面の変更／生成・マクロ管理エディター・コードのプロジェクト埋め込みは未実装。以前のAPI案にある未記載の関数はまだ使用できない。

エンジンの資料：[Jint](https://github.com/sebastienros/jint/tree/4.x)。ライセンスは `document/licenses` と配布物の `Licenses` に収録する。
