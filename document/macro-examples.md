# 検証マクロの記述例

> 2026-11-27：ファイル指定・main(gs)による読み取り専用実行を実装しました。**実装済みの仕様は[マクロの使い方](macro-usage.md)**を参照してください。この文書は未実装の拡張案を含み、validate(gs)などは現在の入口と異なります。
更新日：2026-11-18。すべて未実装の[API案](macro-api.md)に対する記述例。現行アプリではまだ実行できない。

[全体設計](macro-design.md)のとおり、各例は指定した条件だけを検査する。解の存在や一意性、作問の面白さ・難易度までは判定しない。

## 1. クロスワードの完成状態

確認すること：白マスに1書記素ずつ文字がある／黒マスに答えがない／白マスが上下左右でつながっている。

辞書にある単語か、ヒントと答えが対応するか、別解がないかは対象外。複数文字を許すパズルでは1書記素の制約を変更する。盤面の全マスを使用する矩形クロスワードが前提。未使用マスがある場合はactiveCells入力を追加して使用範囲を明示する。

メタデータ抜粋：

```json
{
  "name": "クロスワードの完成状態",
  "apiVersion": 1,
  "inputs": [
    { "key": "board", "label": "盤面", "type": "grid", "required": true },
    { "key": "answer", "label": "答えの文字", "type": "textLayer", "grid": "board", "required": true },
    { "key": "blackCells", "label": "黒マス", "type": "cellSet", "grid": "board", "required": true }
  ],
  "checks": [
    { "id": "letters", "title": "各マスの文字" },
    { "id": "connected", "title": "白マスの連結" }
  ]
}
```

```javascript
function validate(gs) {
  const board = gs.inputs.get("board");
  const answer = gs.inputs.get("answer");
  const black = gs.inputs.get("blackCells");
  const white = gs.sets.difference(gs.grid.cells(board), black);

  gs.report.check("letters", () => {
    gs.report.require(white.length > 0, "白マスがありません。", {
      targets: [board]
    });
    for (const cell of white) {
      gs.run.checkpoint();
      const value = gs.text.get(answer, cell);
      if (value === null || value.trim().length === 0) {
        gs.report.error("答えが未入力です。", {
          targets: [cell], code: "empty-answer"
        });
      } else if (gs.text.characters(value).length !== 1) {
        gs.report.error("このルールでは1マスに1文字を入れてください。", {
          targets: [cell], code: "multiple-characters"
        });
      }
    }
    for (const cell of black) {
      if (gs.text.get(answer, cell) !== null) {
        gs.report.error("黒マスに答えの文字があります。", {
          targets: [cell], code: "text-on-black"
        });
      }
    }
  });

  gs.report.check("connected", () => {
    const groups = gs.graph.components(gs.graph.fromCells(white));
    if (groups.length !== 1) {
      gs.report.error("白マスが一つにつながっていません。", {
        targets: groups.length ? groups.map(group => group[0]) : [board],
        code: "disconnected-white-cells"
      });
    }
  });
}
```

黒マスの入力には、セル塗りだけでなく、マス切り替えの「黒」に割り当てた状態も指定できる。同じコードで扱える。

単語単位の検証へ拡張する場合は `gs.grid.runs(board, { direction: "right", activeCells: white })` とdownを使う。文字列を作る時は `gs.text.join(answer, cells)` を使う。外部辞書やヒントの意味の判定はこのAPIだけでは提供しない。

## 2. 9×9の数独の答え

確認すること：数字の範囲、問題のヒントとの一致、行・列・3×3ブロックの重複。completeでは全マスの入力も必須。partialでは空欄を許す。

partialで違反がなくても、完成可能とは限らない。completeで通っても別解がないとは限らない。ヒントは答えを含まない独立した文字レイヤーを割り当てる。

メタデータ抜粋：

```json
{
  "name": "数独の答えを確認",
  "apiVersion": 1,
  "inputs": [
    { "key": "board", "label": "盤面", "type": "grid", "required": true },
    { "key": "clues", "label": "問題のヒント", "type": "textLayer", "grid": "board", "required": true },
    { "key": "answer", "label": "答え", "type": "textLayer", "grid": "board", "required": true },
    { "key": "mode", "label": "検証方法", "type": "choice", "choices": ["partial", "complete"], "default": "complete" }
  ],
  "checks": [{ "id": "sudoku", "title": "数字・ヒント・重複" }]
}
```

```javascript
function validate(gs) {
  const board = gs.inputs.get("board");
  const clues = gs.inputs.get("clues");
  const answer = gs.inputs.get("answer");
  const complete = gs.inputs.get("mode") === "complete";

  gs.report.check("sudoku", () => {
    gs.report.require(board.columns === 9 && board.rows === 9,
      "このマクロは9×9の数独用です。", { targets: [board] });

    const values = new Map();
    function readDigit(layer, cell) {
      const result = gs.text.integer(layer, cell);
      if (result.status === "empty") return null;
      if (result.status !== "valid" || result.value < 1 || result.value > 9) {
        gs.report.error("半角の1〜9を入力してください。", {
          targets: [layer, cell], code: "invalid-digit"
        });
        return null;
      }
      return result.value;
    }

    for (const cell of gs.grid.cells(board)) {
      gs.run.checkpoint();
      const clue = readDigit(clues, cell);
      const entered = readDigit(answer, cell);
      // ヒントのマスは答えレイヤーに重複記入しなくてもよい。
      const value = entered === null ? clue : entered;
      values.set(cell.key, value);
      if (clue !== null && entered !== null && clue !== entered) {
        gs.report.error("問題のヒントと答えが違います。", {
          targets: [cell], code: "clue-mismatch"
        });
      }
      if (complete && value === null) {
        gs.report.error("数字が未入力です。", {
          targets: [cell], code: "empty-digit"
        });
      }
    }

    function checkUnit(cells, title) {
      const entries = cells.map(cell => ({
        value: values.get(cell.key), target: cell
      }));
      for (const duplicate of gs.values.duplicates(entries)) {
        gs.report.error(title + "に「" + duplicate.value + "」が重複しています。", {
          targets: duplicate.targets, code: "duplicate-digit"
        });
      }
    }
    for (let i = 1; i <= 9; i++) {
      checkUnit(gs.grid.row(board, i), i + "行目");
      checkUnit(gs.grid.column(board, i), i + "列目");
    }
    for (let row = 1; row <= 9; row += 3) {
      for (let column = 1; column <= 9; column += 3) {
        checkUnit(gs.grid.rectangle(board, column, row, 3, 3),
          "左上が(" + column + "," + row + ")のブロック");
      }
    }
  });
}
```

integer関数は先頭0を許すため、「01」も値として1になる。表示を厳密に1文字へ限定したければ、元のtextに `/^[1-9]$/` の検査を追加する。このように、数値としての正しさと表記ルールは分けて指定する。

## 3. スリザーリンクの答え

スリザーリンクは、マスの周囲の辺に線を引き、分岐のない一つの輪を作るパズルとして扱う。マス中心を結ぶ形式とは別のトポロジー。

確認すること：ヒントが0〜3の整数／ヒント周囲の辺数／completeでは一つの輪。partialでは辺数の超過と次数3以上の分岐だけを検査する。部分的な輪や残りの到達可能性はこの例では判定しない。

メタデータ抜粋：

```json
{
  "name": "スリザーリンクの答えを確認",
  "apiVersion": 1,
  "inputs": [
    { "key": "board", "label": "盤面", "type": "grid", "required": true },
    { "key": "clues", "label": "問題の数字", "type": "textLayer", "grid": "board", "required": true },
    { "key": "answerLines", "label": "答えの線", "type": "edgeSet", "grid": "board", "required": true },
    { "key": "mode", "label": "検証方法", "type": "choice", "choices": ["partial", "complete"], "default": "complete" }
  ],
  "checks": [
    { "id": "clues", "title": "数字と周囲の辺数" },
    { "id": "path", "title": "線の接続" }
  ]
}
```

```javascript
function validate(gs) {
  const board = gs.inputs.get("board");
  const clues = gs.inputs.get("clues");
  const lines = gs.inputs.get("answerLines");
  const complete = gs.inputs.get("mode") === "complete";

  gs.report.check("clues", () => {
    for (const cell of gs.grid.cells(board)) {
      gs.run.checkpoint();
      const hint = gs.text.integer(clues, cell);
      if (hint.status === "empty") continue;
      if (hint.status !== "valid" || hint.value < 0 || hint.value > 3) {
        gs.report.error("ヒントは半角の0〜3にしてください。", {
          targets: [cell], code: "invalid-clue"
        });
        continue;
      }
      const count = gs.grid.sides(cell)
        .filter(edge => gs.sets.has(lines, edge)).length;
      if (complete ? count !== hint.value : count > hint.value) {
        gs.report.error("周囲の線は" + count + "本、ヒントは" + hint.value + "です。", {
          targets: [cell], code: "clue-edge-count"
        });
      }
    }
  });

  gs.report.check("path", () => {
    const graph = gs.graph.fromEdges(board, lines);
    if (complete) {
      if (!gs.graph.isSingleLoop(graph)) {
        gs.report.error("線を分岐のない一つの輪にしてください。", {
          targets: lines.length ? lines : [board], code: "not-single-loop"
        });
      }
    } else {
      for (const vertex of gs.graph.nodes(graph)) {
        if (gs.graph.degree(graph, vertex) > 2) {
          gs.report.error("ここで線が分岐しています。", {
            targets: [vertex], code: "branch"
          });
        }
      }
    }
  });
}
```

「答えの線」には通常罫線、または辺切り替えの「線あり」の状態を割り当てる。「×印」や装飾用の外枠・方眼罫線は含めない。線なし／未検討／×印の3値を使って可能性まで推論する場合は、それぞれを別入力として追加し、探索モデルを定義する。

## 4. マス切り替えを使うパズルへの適用

グー・チョキ・パーなどは、見本画像のピクセルを読む必要はない。入力定義で次を割り当てる。

- `pieces`：マス切り替えオブジェクト（cellSwitch）。
- `rock`：ownerがpiecesのstate入力。
- `scissors`：ownerがpiecesのstate入力。
- `paper`：ownerがpiecesのstate入力。

`gs.inputs.get("rock")`は状態IDを返す。`gs.states.get(pieces, cell)`と比較することで、同じ画像を別名にした場合や状態を並べ替えた場合も意味を保てる。

ただし、じゃんけんのパズルに共通の完成条件が自動的に決まるわけではない。「隣に勝つ駒が必要」「指定個数ずつ置く」など、実際のパズルのルールを別途書く。単にすべてのマスが埋まっているだけで完成と判定しない。

## 5. 例を実装へ移す時の確認

- 例ごとに正常盤面と、各エラーを1つずつ起こした盤面を用意する。
- クロスワード：全黒、白マスの分断、空欄、黒マスの文字、複数文字。
- 数独：ヒントとの不一致、行／列／ブロックのみの重複、不正文字、部分解の空欄。
- スリザーリンク：空の線、一つの輪、二つの輪、枝、開いた経路、数字だけ不一致。
- 全例：表示状態の変更、状態順序の変更、別グリッドの誤割り当て、割り当て削除、キャンセル。
- 未実施項目と実行エラーを「違反なし」にしない。

例はAPI設計の整合性を確認するためのもの。実装前にAPI名と型を確定し、実際の実行エンジンで構文・振る舞い・停止処理を検証してから同梱する。
