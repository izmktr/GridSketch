// Executed in a private closure; only gs is handed to user code.
(function (raw, emit) {
    "use strict";
    const data = JSON.parse(raw);
    const freeze = value => {
        if (value && typeof value === "object" && !Object.isFrozen(value)) {
            Object.values(value).forEach(freeze); Object.freeze(value);
        }
        return value;
    };
    freeze(data);
    const byId = new Map(data.objects.map(o => [o.id, o]));
    const resolve = ref => {
        const found = byId.get(typeof ref === "string" ? ref : ref?.id);
        if (!found) throw new Error("対象のレイヤーがありません。");
        return found;
    };
    const requireKind = (ref, ...kinds) => {
        const node = resolve(ref);
        if (!kinds.includes(node.kind)) throw new Error("対象レイヤーの種類が違います: " + node.kind);
        return node;
    };
    const gridOf = ref => byId.get(resolve(ref).gridId) ?? null;
    const cell = (grid, column, row) => {
        grid = requireKind(grid, "grid");
        if (!Number.isInteger(column) || !Number.isInteger(row) || column < 1 || row < 1 || column > grid.columns || row > grid.rows)
            throw new Error("マスの座標が範囲外です。");
        return freeze({ gridId: grid.id, column, row, key: grid.id + ":c:" + column + ":" + row });
    };
    const send = (kind, message, options = {}) => {
        let targets = options.targets ?? [];
        if (!Array.isArray(targets) || targets.length > 100) throw new Error("対象は100件以内の配列で指定してください。");
        emit(JSON.stringify({ kind, message: String(message).slice(0, 4000), targets }));
    };
    let checkName = null;
    const completedChecks = new Set();
    const halt = {};
    const gs = {
        apiVersion: 1,
        project: { info: () => data.project },
        pages: { current: () => data.pages.find(p => p.id === data.activePageId), all: () => data.pages },
        selection: {
            layers: () => freeze(data.selection.layerIds.map(id => byId.get(id))),
            cells: () => data.selection.cells
        },
        inputs: { get: key => {
            const definition = data.inputDefinitions.find(i => i.key === key);
            if (!definition) throw new Error("未定義の入力: " + key);
            const value = data.inputs[key] ?? null;
            return definition.isObject && value !== null ? resolve(value) : value;
        } },
        objects: {
            get: id => byId.get(id) ?? null,
            parent: ref => byId.get(resolve(ref).parentId) ?? null,
            gridOf,
            children: (ref, options = {}) => {
                const id = resolve(ref).id;
                const under = o => o.parentId === id || (options.recursive && o.parentId && under(resolve(o.parentId)));
                return freeze(data.objects.filter(under));
            },
            find: (options = {}) => {
                const root = options.under ? resolve(options.under) : null;
                const candidates = root ? gs.objects.children(root, { recursive: options.recursive ?? true }) : data.objects.filter(o => o.pageId === (options.pageId ?? data.activePageId));
                return freeze(candidates.filter(o => (!options.kind || o.kind === options.kind) && (!options.name || o.name === options.name)));
            }
        },
        cells: {
            at: cell,
            all: ref => {
                const grid = requireKind(ref, "grid"), cells = [];
                for (let r = 1; r <= grid.rows; r++) for (let c = 1; c <= grid.columns; c++) cells.push(cell(grid, c, r));
                return freeze(cells);
            },
            filled: ref => requireKind(ref, "fill", "regionFrame").cells
        },
        text: {
            get: (ref, column, row) => {
                const node = requireKind(ref, "gridText"); cell(gridOf(node), column, row);
                return node.glyphs.find(g => g.column === column && g.row === row)?.text ?? "";
            },
            entries: ref => requireKind(ref, "gridText").glyphs
        },
        states: {
            list: ref => requireKind(ref, "cellSwitch", "edgeSwitch").states,
            cells: (ref, stateId) => {
                const node = requireKind(ref, "cellSwitch");
                if (stateId !== undefined && !node.states.some(s => s.id === stateId)) throw new Error("指定の状態がありません。");
                return freeze(node.stateCells.filter(c => stateId === undefined || c.stateId === stateId));
            },
            edges: (ref, stateId) => {
                const node = requireKind(ref, "edgeSwitch");
                if (stateId !== undefined && !node.states.some(s => s.id === stateId)) throw new Error("指定の状態がありません。");
                return freeze(node.stateEdges.filter(e => stateId === undefined || e.stateId === stateId));
            }
        },
        edges: { all: ref => requireKind(ref, "border", "centerBorder").edges },
        same: (a, b) => !!a && !!b && ((a.key && a.key === b.key) || (a.id && a.id === b.id)) || false,
        log: message => send("log", message),
        report: {
            info: (message, options) => send("info", message, options),
            warning: (message, options) => send("warning", message, options),
            error: (message, options) => send("error", message, options),
            check: (name, callback) => {
                if (checkName !== null || completedChecks.has(name)) throw new Error("検証項目の重複・入れ子は使用できません。");
                checkName = name; send("log", "開始: " + name);
                try { callback(); completedChecks.add(name); send("log", "終了: " + name); }
                catch (error) { if (error !== halt) throw error; }
                finally { checkName = null; }
            },
            require: (condition, message, options) => {
                if (!condition) { send("error", message, options); if (checkName === null) throw new Error("必須条件を満たしていません。"); throw halt; }
            },
            skip: reason => { send("warning", "未検証: " + reason); if (checkName === null) throw new Error("check内で使用してください。"); throw halt; }
        },
        run: {
            checkpoint: () => {},
            progress: (completed, total, message = "") => {
                if (!Number.isFinite(completed) || !Number.isFinite(total) || total <= 0 || completed < 0 || completed > total) throw new Error("進捗が不正です。");
                send("progress", Math.round(completed / total * 100) + "% " + message);
            }
        }
    };
    return freeze(gs);
})
