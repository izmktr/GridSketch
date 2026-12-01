/* @gridsketch
{
  "id": "gridsketch.maze.sum100.simple-paths",
  "name": "合計100の迷路・複数経路チェック",
  "description": "左上から右下まで上下左右に進み、同じマスは2回通りません。始点・終点を含む数値の合計が100になる経路を最大2本探します。指定した罫線だけを壁とし、文字などのマスは0として扱います。",
  "apiVersion": 1,
  "inputs": [
    { "key": "board", "label": "盤面", "type": "grid", "default": "4bb4da4bd94d44e0b7a29e05358e38cb" },
    { "key": "walls", "label": "壁（外枠罫線）", "type": "border", "grid": "board", "default": "d3903895a93544ffbc7c87c5fd7d5559" },
    { "key": "numbers", "label": "数字（グリッド文字）", "type": "textLayer", "grid": "board", "default": "3a94dba68f26443d9b11fe7f4c8db03e" }
  ]
}
*/
function main(gs) {
    const board = gs.inputs.get("board");
    const walls = gs.inputs.get("walls");
    const numbers = gs.inputs.get("numbers");
    if (walls.kind !== "border") throw new Error("壁には通常の罫線を指定してください。中心罫線は壁として使用できません。");

    const width = board.columns, height = board.rows, count = width * height;
    const goal = count - 1, targetSum = 100;
    const values = new Array(count).fill(0);
    const glyphs = new Array(count).fill("");
    for (const entry of gs.text.entries(numbers)) {
        const i = (entry.row - 1) * width + entry.column - 1;
        // Accept whole numeric strings, including full-width digits and signs.
        // Do not partially parse labels such as "10点" as a number.
        const text = entry.text.normalize("NFKC").trim().replace(/\u2212/g, "-");
        glyphs[i] = entry.text;
        if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(text)) continue;
        const value = Number(text);
        if (!Number.isFinite(value) || value < 0 || !Number.isSafeInteger(value))
            throw new Error(entry.column + "列 " + entry.row + "行：このマクロでは0以上の安全な整数だけを数値として扱います（" + entry.text + "）。");
        values[i] = value;
    }

    const blocked = new Set();
    for (const edge of gs.edges.all(walls)) {
        if (edge.diagonal) throw new Error("斜めの壁には対応していません。");
        const c = edge.column - 1, r = edge.row - 1;
        // Vertical edge at (c,r) separates (c-1,r) and (c,r).
        // Horizontal edge at (c,r) separates (c,r-1) and (c,r).
        if (edge.vertical && c > 0 && c < width && r >= 0 && r < height)
            blocked.add((r * width + c - 1) * count + r * width + c);
        if (!edge.vertical && r > 0 && r < height && c >= 0 && c < width)
            blocked.add(((r - 1) * width + c) * count + r * width + c);
    }
    const adjacent = Array.from({ length: count }, () => []);
    for (let i = 0; i < count; i++) {
        const c = i % width, r = Math.floor(i / width);
        const candidates = [c + 1 < width ? i + 1 : -1, r + 1 < height ? i + width : -1,
            c > 0 ? i - 1 : -1, r > 0 ? i - width : -1];
        for (const next of candidates)
            if (next >= 0 && !blocked.has(Math.min(i, next) * count + Math.max(i, next))) adjacent[i].push(next);
    }

    // Iterative DFS avoids call-stack limits. The visited set is per path:
    // merging states by (position,sum) would incorrectly discard distinct routes.
    const visited = new Uint8Array(count);
    const path = [0], totals = [values[0]], choices = [0], solutions = [];
    visited[0] = 1;
    let examined = 0, limited = false;
    const searchLimit = 20000;
    function pop() { visited[path.pop()] = 0; totals.pop(); choices.pop(); }
    while (path.length && solutions.length < 2) {
        const depth = path.length - 1, here = path[depth], sum = totals[depth];
        if (choices[depth] === 0) {
            if (++examined > searchLimit) { limited = true; break; }
            if (examined % 1000 === 0) gs.run.progress(examined, searchLimit, "経路を探索中（探索上限に対する割合）");
            if (sum > targetSum) { pop(); continue; }
            // Reaching the goal ends the route, even if the sum is not 100 yet.
            if (here === goal) {
                if (sum === targetSum) solutions.push(path.slice());
                pop(); continue;
            }
        }
        if (choices[depth] >= adjacent[here].length) { pop(); continue; }
        const next = adjacent[here][choices[depth]++];
        if (visited[next]) continue;
        visited[next] = 1; path.push(next); totals.push(sum + values[next]); choices.push(0);
    }

    const coordinate = i => "(" + (i % width + 1) + "," + (Math.floor(i / width) + 1) + ")";
    const cellTarget = i => ({ ...gs.cells.at(board, i % width + 1, Math.floor(i / width) + 1), objectId: numbers.id });
    gs.log("壁：" + walls.name + "／数字：" + numbers.name + "／盤面：" + width + "×" + height);
    gs.log("上下左右・再訪禁止・始点終点を加算・文字は0・100超で打ち切り。探索した状態数：" + examined);
    if (solutions.length >= 2)
        gs.report.error("合計100の経路が少なくとも2通りあります。2本見つけた時点で探索を終了しました。", { targets: [board] });
    else if (limited)
        gs.report.warning("探索上限に達したため未確定です。現在の発見数：" + solutions.length + "本。解なし・一意とは判定できません。", { targets: [board] });
    else if (solutions.length === 1)
        gs.report.info("全探索が完了しました。合計100の経路は1通りです。", { targets: [board] });
    else
        gs.report.error("全探索が完了しました。合計100でゴールする経路はありません。", { targets: [board] });

    for (let index = 0; index < solutions.length; index++) {
        const route = solutions[index];
        gs.report.info("経路" + (index + 1) + "：" + route.map(coordinate).join(" → "), { targets: route.slice(0, 100).map(cellTarget) });
        gs.log("経路" + (index + 1) + "の数字：" + (route.filter(i => values[i] !== 0).map(i => values[i]).join(" + ") || "0") + " = 100");
        gs.log("経路" + (index + 1) + "のマス内容：" + route.map(i => glyphs[i] || "□").join(" → "));
    }
    if (solutions.length >= 2) {
        const a = solutions[0], b = solutions[1];
        let divergence = 0;
        while (divergence < Math.min(a.length, b.length) && a[divergence] === b[divergence]) divergence++;
        if (divergence > 0 && divergence < Math.min(a.length, b.length))
            gs.report.warning("2経路の最初の分岐：" + coordinate(a[divergence - 1]) + " から、経路1は " + coordinate(a[divergence]) + "、経路2は " + coordinate(b[divergence]) + "。",
                { targets: [cellTarget(a[divergence - 1]), cellTarget(a[divergence]), cellTarget(b[divergence])] });
    }
}
