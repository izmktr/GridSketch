/* @gridsketch
{
  "id": "gridsketch.sample.selection-info",
  "name": "選択内容を確認",
  "description": "現在のページ、選択レイヤー、選択マスをログへ出します。対象付きの結果をダブルクリックすると、そのレイヤーへ移動できます。",
  "apiVersion": 1
}
*/
function main(gs) {
    gs.log("現在のページ: " + gs.pages.current().name);
    const layers = gs.selection.layers();
    gs.log("選択レイヤー: " + layers.length + "件");
    for (const layer of layers) {
        gs.report.info(layer.name + "（" + layer.kind + "）", { targets: [layer] });
        const grid = gs.objects.gridOf(layer);
        if (grid) gs.log("グリッド: " + grid.columns + "列 × " + grid.rows + "行");
        if (layer.kind === "gridText") gs.log("入力済みのマス: " + gs.text.entries(layer).length);
        if (layer.kind === "cellSwitch") gs.log("状態の配置数: " + gs.states.cells(layer).length);
        if (layer.kind === "border" || layer.kind === "centerBorder") gs.log("線の数: " + gs.edges.all(layer).length);
    }
    gs.log("選択マス: " + gs.selection.cells().length + "件");
}
