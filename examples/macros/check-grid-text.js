/* @gridsketch
{
  "id": "gridsketch.sample.check-grid-text",
  "name": "文字グリッドの空欄・行内重複チェック",
  "description": "指定した文字グリッドの空欄と、同じ行の文字列の重複を検出します。数独の全ルールや解の一意性は検証しません。",
  "apiVersion": 1,
  "inputs": [
    { "key": "answer", "label": "対象の文字グリッド", "type": "textLayer", "required": true },
    { "key": "checkEmpty", "label": "空欄も検査する", "type": "boolean", "default": true }
  ]
}
*/
function main(gs) {
    const answer = gs.inputs.get("answer");
    const grid = gs.objects.gridOf(answer);
    gs.report.check("空欄と行内の重複", () => {
        for (let row = 1; row <= grid.rows; row++) {
            const seen = new Map();
            for (let column = 1; column <= grid.columns; column++) {
                const value = gs.text.get(answer, column, row);
                const target = { ...gs.cells.at(grid, column, row), objectId: answer.id };
                if (value === "") {
                    if (gs.inputs.get("checkEmpty")) gs.report.warning("空欄: " + column + "列 " + row + "行", { targets: [target] });
                } else if (seen.has(value)) {
                    gs.report.error(row + "行で「" + value + "」が重複しています。", { targets: [seen.get(value), target] });
                } else seen.set(value, target);
            }
            gs.run.progress(row, grid.rows, "行を検査中");
        }
    });
}
