// Líneas que el usuario dibuja sobre el gráfico de cotización (SPEC-05-03, RF-14 a RF-20).
// Capa SVG propia sobre la zona de trazado de ApexCharts: horizontal (precio), vertical (fecha) y tendencia (dos puntos).
// Los dibujos se guardan en fecha y precio; aquí se traducen a píxeles con los límites del gráfico (w.globals) y el eje por
// sesiones de companyChart.js (índice = sesión). Este fichero no habla con la base de datos: avisa al modal (un componente
// C#) con OnDrawingEdit, y el modal valida, guarda, lleva el historial de deshacer y devuelve el dibujo guardado.
// El portapapeles vive aquí, en memoria, y sobrevive al cierre del modal (no al de la app).
window.chartDrawings = (function () {
    var SVGNS = 'http://www.w3.org/2000/svg';
    var HIT_WIDTH = 10;
    var DAY_MS = 86400000;

    var clipboard = null;
    // Selección y estilo que se conservan al redibujar el gráfico (cambio de temporalidad o de capa, RF-20)
    var remembered = {};
    var activeState = null;
    var keyBound = false;

    function isSet(value) {
        return value !== null && value !== undefined;
    }

    function node(tag, attrs) {
        var el = document.createElementNS(SVGNS, tag);
        if (attrs) {
            Object.keys(attrs).forEach(function (key) { el.setAttribute(key, attrs[key]); });
        }
        return el;
    }

    // ---------------------------------------------------------------- Estado

    function dsOf(state) {
        return state ? state.drawings : null;
    }

    function newDrawingState(state, tools) {
        return {
            tools: tools,
            elementId: null,
            container: null,
            list: [],
            show: true,
            canEdit: true,
            tool: 'select',
            selectedId: null,
            style: { color: '#F97316', width: 2, extendRight: false },
            pending: null,
            pasting: false,
            mouse: null,
            drag: null,
            overlay: null,
            clipRect: null,
            clipId: null,
            group: null,
            hitRect: null,
            lastUi: ''
        };
    }

    function series(state) {
        return state.series || [];
    }

    // ---------------------------------------------------------------- Geometría

    function geometry(state) {
        var ds = dsOf(state);
        if (!state.chart || !state.chart.w || !ds || !ds.container) {
            return null;
        }
        var g = state.chart.w.globals;
        var svgEl = ds.container.querySelector('svg.apexcharts-svg');
        if (!svgEl || !(g.gridWidth > 0) || !(g.gridHeight > 0) || !(g.maxX > g.minX)) {
            return null;
        }
        var minY = g.minYArr && g.minYArr.length ? g.minYArr[0] : g.minY;
        var maxY = g.maxYArr && g.maxYArr.length ? g.maxYArr[0] : g.maxY;
        if (!isSet(minY) || !isSet(maxY) || !(maxY > minY)) {
            return null;
        }
        var cr = ds.container.getBoundingClientRect();
        var sr = svgEl.getBoundingClientRect();
        return {
            left: sr.left - cr.left + g.translateX,
            top: sr.top - cr.top + g.translateY,
            width: g.gridWidth,
            height: g.gridHeight,
            minX: g.minX,
            maxX: g.maxX,
            minY: minY,
            maxY: maxY,
            containerLeft: cr.left,
            containerTop: cr.top
        };
    }

    function xOf(geo, index) {
        return geo.left + (index - geo.minX) / (geo.maxX - geo.minX) * geo.width;
    }

    function yOf(geo, price) {
        return geo.top + (geo.maxY - price) / (geo.maxY - geo.minY) * geo.height;
    }

    function indexOf(geo, px) {
        return geo.minX + (px - geo.left) / geo.width * (geo.maxX - geo.minX);
    }

    function priceOf(geo, py) {
        return geo.maxY - (py - geo.top) / geo.height * (geo.maxY - geo.minY);
    }

    // Índice de sesión de la fecha (ms) del dibujo; null si es anterior al primer dato o posterior al final del eje (RF-18)
    function anchorIndex(state, ms) {
        var ds = dsOf(state);
        var s = series(state);
        if (!isSet(ms) || s.length === 0) {
            return null;
        }
        var i = ds.tools.indexAtOrBefore(s, ms);
        if (i < 0 || ms > s[s.length - 1].x) {
            return null;
        }
        return i;
    }

    function clampIndex(state, value) {
        var last = series(state).length - 1;
        return Math.max(0, Math.min(last, Math.round(value)));
    }

    // Posición en el espacio de datos de un dibujo (índices y precios); null si no se puede dibujar
    function resolve(state, d) {
        var r = { i1: null, p1: d.y1, i2: null, p2: d.y2 };
        if (d.kind === 'Horizontal') {
            return isSet(d.y1) ? r : null;
        }
        r.i1 = anchorIndex(state, d.x1);
        if (r.i1 === null) {
            return null;
        }
        if (d.kind === 'Vertical') {
            return r;
        }
        r.i2 = anchorIndex(state, d.x2);
        return r.i2 === null || !isSet(d.y1) || !isSet(d.y2) ? null : r;
    }

    // Segmento en píxeles (con la prolongación a la derecha de la tendencia)
    function segment(state, geo, d, r) {
        var right = geo.left + geo.width;
        if (d.kind === 'Horizontal') {
            var y = yOf(geo, r.p1);
            return { x1: geo.left, y1: y, x2: right, y2: y };
        }
        if (d.kind === 'Vertical') {
            var x = xOf(geo, r.i1);
            return { x1: x, y1: geo.top, x2: x, y2: geo.top + geo.height };
        }
        var seg = { x1: xOf(geo, r.i1), y1: yOf(geo, r.p1), x2: xOf(geo, r.i2), y2: yOf(geo, r.p2) };
        if (d.extendRight) {
            var limit = Math.min(right, xOf(geo, series(state).length - 1));
            if (seg.x2 > seg.x1 && seg.x2 < limit) {
                var slope = (seg.y2 - seg.y1) / (seg.x2 - seg.x1);
                seg.y2 = seg.y2 + slope * (limit - seg.x2);
                seg.x2 = limit;
            }
        }
        return seg;
    }

    // ---------------------------------------------------------------- Dibujo

    function ensureOverlay(state) {
        var ds = dsOf(state);
        if (ds.overlay && ds.overlay.isConnected) {
            return;
        }
        var container = ds.container;
        if (window.getComputedStyle(container).position === 'static') {
            container.style.position = 'relative';
        }
        ds.clipId = 'cd-clip-' + ds.elementId;
        ds.overlay = node('svg', { class: 'cd-overlay' });
        var defs = node('defs');
        var clipPath = node('clipPath', { id: ds.clipId });
        ds.clipRect = node('rect');
        clipPath.appendChild(ds.clipRect);
        defs.appendChild(clipPath);
        ds.overlay.appendChild(defs);
        ds.hitRect = node('rect', { class: 'cd-hit-rect', fill: 'transparent' });
        ds.hitRect.addEventListener('pointerdown', function (e) { onSurfaceDown(state, e); });
        ds.hitRect.addEventListener('pointermove', function (e) { onSurfaceMove(state, e); });
        ds.hitRect.addEventListener('pointerleave', function () { ds.mouse = null; redraw(state); });
        ds.overlay.appendChild(ds.hitRect);
        ds.group = node('g', { 'clip-path': 'url(#' + ds.clipId + ')' });
        ds.overlay.appendChild(ds.group);
        container.appendChild(ds.overlay);
    }

    function surfaceActive(ds) {
        return ds.show && ds.canEdit && (ds.tool === 'horizontal' || ds.tool === 'vertical' || ds.tool === 'trend' || ds.pasting);
    }

    function redraw(state) {
        var ds = dsOf(state);
        if (!ds || !ds.container) {
            return;
        }
        ensureOverlay(state);
        var geo = geometry(state);
        ds.overlay.style.display = ds.show && geo ? '' : 'none';
        while (ds.group.firstChild) {
            ds.group.removeChild(ds.group.firstChild);
        }
        if (!ds.show || !geo) {
            return;
        }

        ds.clipRect.setAttribute('x', geo.left);
        ds.clipRect.setAttribute('y', geo.top);
        ds.clipRect.setAttribute('width', geo.width);
        ds.clipRect.setAttribute('height', geo.height);

        // Con una herramienta de dibujo o el modo pegar, la superficie recibe todos los eventos (así el arrastre no hace zoom)
        var active = surfaceActive(ds);
        ds.hitRect.setAttribute('x', geo.left);
        ds.hitRect.setAttribute('y', geo.top);
        ds.hitRect.setAttribute('width', geo.width);
        ds.hitRect.setAttribute('height', geo.height);
        ds.hitRect.style.pointerEvents = active ? 'all' : 'none';
        ds.hitRect.style.cursor = ds.pasting ? 'copy' : 'crosshair';

        ds.list.forEach(function (d) { drawOne(state, geo, d); });
        drawPreview(state, geo);
    }

    function drawOne(state, geo, d) {
        var ds = dsOf(state);
        var r = resolve(state, d);
        if (!r) {
            return;
        }
        var seg = segment(state, geo, d, r);
        var selected = d.id === ds.selectedId;
        var group = node('g', { class: 'cd-drawing', 'data-id': d.id });

        var hit = node('line', { x1: seg.x1, y1: seg.y1, x2: seg.x2, y2: seg.y2, stroke: 'transparent', 'stroke-width': HIT_WIDTH, class: 'cd-hit-line' });
        hit.style.pointerEvents = surfaceActive(ds) ? 'none' : 'stroke';
        hit.style.cursor = selected && ds.canEdit ? 'move' : 'pointer';
        hit.addEventListener('pointerdown', function (e) { onLineDown(state, d, 'body', e); });
        group.appendChild(hit);

        var line = node('line', {
            x1: seg.x1, y1: seg.y1, x2: seg.x2, y2: seg.y2,
            stroke: d.color, 'stroke-width': d.width + (selected ? 1 : 0), 'stroke-linecap': 'round'
        });
        line.style.pointerEvents = 'none';
        group.appendChild(line);

        // Texto emergente nativo con el dato de la línea
        var title = node('title');
        title.textContent = describe(state, d);
        hit.appendChild(title);

        if (d.kind === 'Horizontal') {
            var label = node('text', { x: geo.left + geo.width - 4, y: seg.y1 - 3, 'text-anchor': 'end', 'font-size': 11, 'font-weight': 600, fill: d.color });
            label.textContent = ds.tools.formatMoney(d.y1, state.symbol);
            label.style.pointerEvents = 'none';
            group.appendChild(label);
        }

        if (selected && d.kind === 'Trend') {
            [['p1', xOf(geo, r.i1), yOf(geo, r.p1)], ['p2', xOf(geo, r.i2), yOf(geo, r.p2)]].forEach(function (h) {
                var handle = node('circle', { cx: h[1], cy: h[2], r: 5, fill: '#FFFFFF', stroke: d.color, 'stroke-width': 2 });
                handle.style.pointerEvents = surfaceActive(ds) ? 'none' : 'all';
                handle.style.cursor = ds.canEdit ? 'grab' : 'pointer';
                handle.addEventListener('pointerdown', function (e) { onLineDown(state, d, h[0], e); });
                group.appendChild(handle);
            });
        }

        ds.group.appendChild(group);
    }

    function describe(state, d) {
        var ds = dsOf(state);
        var fmt = function (ms) { return ds.tools.formatDate(ms, state.granularity); };
        if (d.kind === 'Horizontal') {
            return 'Línea horizontal: ' + ds.tools.formatMoney(d.y1, state.symbol);
        }
        if (d.kind === 'Vertical') {
            return 'Línea vertical: ' + fmt(d.x1);
        }
        return 'Tendencia: ' + fmt(d.x1) + ' (' + ds.tools.formatMoney(d.y1, state.symbol) + ') → ' + fmt(d.x2) + ' (' + ds.tools.formatMoney(d.y2, state.symbol) + ')';
    }

    // Vista previa de la tendencia a medias y del dibujo que se va a pegar (siguen al ratón)
    function drawPreview(state, geo) {
        var ds = dsOf(state);
        if (!ds.mouse) {
            return;
        }
        var color = ds.style.color;
        var mouseIdx = clampIndex(state, ds.mouse.index);
        var preview = null;

        if (ds.pasting && clipboard) {
            preview = pastedShape(state, mouseIdx, ds.mouse.price);
        } else if (ds.tool === 'horizontal') {
            preview = { kind: 'Horizontal', y1: ds.mouse.price, color: color, width: ds.style.width };
        } else if (ds.tool === 'vertical') {
            preview = { kind: 'Vertical', x1: series(state)[mouseIdx].x, color: color, width: ds.style.width };
        } else if (ds.tool === 'trend' && ds.pending) {
            preview = {
                kind: 'Trend', x1: ds.pending.x1, y1: ds.pending.y1,
                x2: series(state)[mouseIdx].x, y2: ds.mouse.price,
                extendRight: ds.style.extendRight, color: color, width: ds.style.width
            };
        }

        if (!preview) {
            return;
        }
        var r = resolve(state, preview);
        if (!r) {
            return;
        }
        var seg = segment(state, geo, preview, r);
        var line = node('line', {
            x1: seg.x1, y1: seg.y1, x2: seg.x2, y2: seg.y2,
            stroke: preview.color, 'stroke-width': preview.width, 'stroke-dasharray': '6 4', opacity: 0.7
        });
        line.style.pointerEvents = 'none';
        ds.group.appendChild(line);
    }

    // Forma que tendría el dibujo copiado si se pegara con su ancla en (índice, precio); solo para la vista previa
    function pastedShape(state, index, price) {
        var s = series(state);
        var shape = { kind: clipboard.kind, color: clipboard.color, width: clipboard.width, extendRight: clipboard.extendRight };
        if (clipboard.kind === 'Horizontal') {
            shape.y1 = price;
        } else if (clipboard.kind === 'Vertical') {
            shape.x1 = s[index].x;
        } else {
            shape.x1 = s[index].x;
            shape.y1 = price;
            var ds = dsOf(state);
            var target = s[index].x + clipboard.durationDays * DAY_MS;
            if (target > s[s.length - 1].x) {
                return null;
            }
            shape.x2 = s[Math.max(index, ds.tools.indexAtOrBefore(s, target))].x;
            shape.y2 = price * (1 + clipboard.variation);
        }
        return shape;
    }

    // ---------------------------------------------------------------- Aviso al modal

    function selectedDrawing(ds) {
        return ds.list.find(function (d) { return d.id === ds.selectedId; }) || null;
    }

    function notifyUi(state) {
        var ds = dsOf(state);
        if (!ds || !state.dotNet) {
            return;
        }
        var d = selectedDrawing(ds);
        var ui = {
            tool: ds.tool,
            selectedId: d ? d.id : null,
            selectedKind: d ? d.kind : null,
            color: d ? d.color : ds.style.color,
            width: d ? d.width : ds.style.width,
            extendRight: d ? !!d.extendRight : ds.style.extendRight,
            hasClip: !!clipboard,
            pending: !!ds.pending,
            pasting: ds.pasting
        };
        var json = JSON.stringify(ui);
        if (json === ds.lastUi) {
            return;
        }
        ds.lastUi = json;
        state.dotNet.invokeMethodAsync('OnDrawingUi', json).catch(function (error) { console.error('chartDrawings', error); });
    }

    // Llama al modal y devuelve su resultado {ok, error, drawing}; sin modal, falla
    function callEdit(state, action, payload) {
        if (!state.dotNet) {
            return Promise.resolve({ ok: false });
        }
        return state.dotNet.invokeMethodAsync('OnDrawingEdit', action, JSON.stringify(payload))
            .then(function (json) { return JSON.parse(json); })
            .catch(function (error) {
                console.error('chartDrawings', error);
                return { ok: false };
            });
    }

    function toPayload(d) {
        return { id: d.id, kind: d.kind, x1: d.x1, y1: d.y1, x2: d.x2, y2: d.y2, extendRight: !!d.extendRight, color: d.color, width: d.width };
    }

    function replaceDrawing(ds, saved) {
        var i = ds.list.findIndex(function (d) { return d.id === saved.id; });
        if (i >= 0) {
            ds.list[i] = saved;
        } else {
            ds.list.push(saved);
        }
    }

    // ---------------------------------------------------------------- Acciones

    function cancelPending(state) {
        var ds = dsOf(state);
        var had = !!ds.pending || ds.pasting;
        ds.pending = null;
        ds.pasting = false;
        redraw(state);
        notifyUi(state);
        return had;
    }

    function select(state, id) {
        var ds = dsOf(state);
        ds.selectedId = isSet(id) ? id : null;
        redraw(state);
        notifyUi(state);
    }

    function create(state, payload) {
        var ds = dsOf(state);
        ds.pending = null;
        return callEdit(state, 'create', payload).then(function (result) {
            if (result.ok && result.drawing) {
                replaceDrawing(ds, result.drawing);
                ds.selectedId = result.drawing.id;
                ds.tool = 'select';
            }
            redraw(state);
            notifyUi(state);
        });
    }

    function pasteAt(state, periodMs, price) {
        var ds = dsOf(state);
        ds.pasting = false;
        return callEdit(state, 'paste', { clip: clipboard, x: periodMs, y: price }).then(function (result) {
            if (result.ok && result.drawing) {
                replaceDrawing(ds, result.drawing);
                ds.selectedId = result.drawing.id;
                ds.tool = 'select';
            }
            redraw(state);
            notifyUi(state);
        });
    }

    function commitUpdate(state, d, backup) {
        var ds = dsOf(state);
        return callEdit(state, 'update', toPayload(d)).then(function (result) {
            if (result.ok && result.drawing) {
                replaceDrawing(ds, result.drawing);
            } else if (backup) {
                replaceDrawing(ds, backup);
            }
            redraw(state);
            notifyUi(state);
        });
    }

    function removeSelected(state) {
        var ds = dsOf(state);
        var d = selectedDrawing(ds);
        if (!d) {
            return Promise.resolve();
        }
        return callEdit(state, 'delete', { id: d.id }).then(function (result) {
            if (result.ok) {
                ds.list = ds.list.filter(function (x) { return x.id !== d.id; });
                ds.selectedId = null;
            }
            redraw(state);
            notifyUi(state);
        });
    }

    function copySelected(state) {
        var ds = dsOf(state);
        var d = selectedDrawing(ds);
        if (!d) {
            return;
        }
        var trend = d.kind === 'Trend';
        clipboard = {
            kind: d.kind,
            color: d.color,
            width: d.width,
            extendRight: trend && !!d.extendRight,
            durationDays: trend ? Math.round((d.d2 - d.d1) / DAY_MS) : 0,
            variation: trend && d.y1 ? d.y2 / d.y1 - 1 : 0
        };
        notifyUi(state);
    }

    function startPaste(state) {
        var ds = dsOf(state);
        if (!clipboard || !ds.canEdit || !ds.show) {
            return;
        }
        ds.tool = 'select';
        ds.pending = null;
        ds.pasting = true;
        redraw(state);
        notifyUi(state);
    }

    // ---------------------------------------------------------------- Puntero

    function pointerData(state, e) {
        var geo = geometry(state);
        if (!geo) {
            return null;
        }
        var px = e.clientX - geo.containerLeft;
        var py = e.clientY - geo.containerTop;
        return { geo: geo, index: indexOf(geo, px), price: priceOf(geo, py) };
    }

    function onSurfaceMove(state, e) {
        var ds = dsOf(state);
        var p = pointerData(state, e);
        if (!p) {
            return;
        }
        ds.mouse = { index: p.index, price: p.price };
        redraw(state);
    }

    // Clic con una herramienta de dibujo o en modo pegar
    function onSurfaceDown(state, e) {
        var ds = dsOf(state);
        var p = pointerData(state, e);
        if (!p || e.button !== 0 || series(state).length === 0) {
            return;
        }
        e.preventDefault();
        e.stopPropagation();

        var idx = clampIndex(state, p.index);
        var ms = series(state)[idx].x;

        if (ds.pasting) {
            pasteAt(state, ms, p.price);
            return;
        }

        if (ds.tool === 'horizontal') {
            create(state, { kind: 'Horizontal', y1: p.price, extendRight: false, color: ds.style.color, width: ds.style.width });
        } else if (ds.tool === 'vertical') {
            create(state, { kind: 'Vertical', x1: ms, extendRight: false, color: ds.style.color, width: ds.style.width });
        } else if (ds.tool === 'trend') {
            if (!ds.pending) {
                ds.pending = { x1: ms, y1: p.price };
                redraw(state);
                notifyUi(state);
            } else {
                create(state, {
                    kind: 'Trend', x1: ds.pending.x1, y1: ds.pending.y1, x2: ms, y2: p.price,
                    extendRight: ds.style.extendRight, color: ds.style.color, width: ds.style.width
                });
            }
        }
    }

    // Clic sobre una línea o un tirador (herramienta Seleccionar): selecciona y, si se puede, empieza el arrastre
    function onLineDown(state, d, part, e) {
        var ds = dsOf(state);
        if (e.button !== 0 || surfaceActive(ds)) {
            return;
        }
        e.preventDefault();
        e.stopPropagation();

        if (ds.selectedId !== d.id) {
            ds.selectedId = d.id;
            redraw(state);
            notifyUi(state);
        }
        if (!ds.canEdit) {
            return;
        }

        var p = pointerData(state, e);
        var r = resolve(state, d);
        if (!p || !r) {
            return;
        }
        var drag = {
            id: d.id,
            part: part,
            startIndex: p.index,
            startPrice: p.price,
            orig: { r: r, x1: d.x1, y1: d.y1, x2: d.x2, y2: d.y2 },
            backup: JSON.parse(JSON.stringify(d)),
            moved: false
        };
        ds.drag = drag;

        var move = function (ev) { onDragMove(state, ev); };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            onDragEnd(state);
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
    }

    function onDragMove(state, e) {
        var ds = dsOf(state);
        var drag = ds.drag;
        var d = drag ? ds.list.find(function (x) { return x.id === drag.id; }) : null;
        var p = drag ? pointerData(state, e) : null;
        if (!d || !p) {
            return;
        }

        var s = series(state);
        var dIndex = p.index - drag.startIndex;
        var dPrice = p.price - drag.startPrice;
        var o = drag.orig;
        drag.moved = true;

        if (d.kind === 'Horizontal') {
            d.y1 = o.y1 + dPrice;
        } else if (d.kind === 'Vertical') {
            d.x1 = s[clampIndex(state, o.r.i1 + dIndex)].x;
        } else if (drag.part === 'p1') {
            d.x1 = s[clampIndex(state, p.index)].x;
            d.y1 = p.price;
        } else if (drag.part === 'p2') {
            d.x2 = s[clampIndex(state, p.index)].x;
            d.y2 = p.price;
        } else {
            d.x1 = s[clampIndex(state, o.r.i1 + dIndex)].x;
            d.x2 = s[clampIndex(state, o.r.i2 + dIndex)].x;
            d.y1 = o.y1 + dPrice;
            d.y2 = o.y2 + dPrice;
        }
        redraw(state);
    }

    function onDragEnd(state) {
        var ds = dsOf(state);
        var drag = ds.drag;
        ds.drag = null;
        if (!drag || !drag.moved) {
            return;
        }
        var d = ds.list.find(function (x) { return x.id === drag.id; });
        if (d) {
            commitUpdate(state, d, drag.backup);
        }
    }

    // ---------------------------------------------------------------- Teclado

    function onKey(e) {
        var state = activeState;
        var ds = dsOf(state);
        if (!ds) {
            return;
        }
        var target = e.target;
        var tag = target && target.tagName ? target.tagName.toLowerCase() : '';
        if (tag === 'input' || tag === 'textarea' || tag === 'select' || (target && target.isContentEditable)) {
            return;
        }

        var key = e.key;
        var ctrl = e.ctrlKey || e.metaKey;

        // Esc: primero cancela el dibujo en curso (tendencia a medias o pegado, herramienta, selección) y, si no hay
        // nada, avisa al modal para salir de la pantalla completa (RF-21); nunca cierra el modal
        if (key === 'Escape') {
            var handled = false;
            if (ds.show) {
                handled = cancelPending(state);
                if (!handled && ds.tool !== 'select') {
                    ds.tool = 'select';
                    handled = true;
                } else if (!handled && ds.selectedId !== null) {
                    ds.selectedId = null;
                    handled = true;
                }
                if (handled) {
                    redraw(state);
                    notifyUi(state);
                }
            }
            if (!handled && state.dotNet) {
                state.dotNet.invokeMethodAsync('OnDrawingShortcut', 'escape').catch(function (error) { console.error('chartDrawings', error); });
            }
            return;
        }

        if (!ds.show) {
            return;
        }

        if (key === 'Delete') {
            if (ds.selectedId !== null) {
                e.preventDefault();
                removeSelected(state);
            }
        } else if (ctrl && (key === 'c' || key === 'C')) {
            if (ds.selectedId !== null) {
                e.preventDefault();
                copySelected(state);
            }
        } else if (ctrl && (key === 'v' || key === 'V')) {
            if (clipboard) {
                e.preventDefault();
                startPaste(state);
            }
        } else if (ctrl && (key === 'z' || key === 'Z' || key === 'y' || key === 'Y')) {
            e.preventDefault();
            // Con una tendencia a medias, Ctrl+Z descarta ese primer punto (RF-20)
            if ((key === 'z' || key === 'Z') && !e.shiftKey && ds.pending) {
                cancelPending(state);
                return;
            }
            var redo = key === 'y' || key === 'Y' || e.shiftKey;
            if (state.dotNet) {
                state.dotNet.invokeMethodAsync('OnDrawingShortcut', redo ? 'redo' : 'undo').catch(function (error) { console.error('chartDrawings', error); });
            }
        }
    }

    function bindKeys() {
        if (!keyBound) {
            document.addEventListener('keydown', onKey, true);
            keyBound = true;
        }
    }

    // ---------------------------------------------------------------- Ciclo de vida

    // data: { show, canEdit, items: [dibujos] }
    function applyData(ds, data) {
        data = data || {};
        ds.show = data.show !== false;
        ds.canEdit = !!data.canEdit;
        ds.list = (data.items || []).slice();
        if (ds.selectedId !== null && !ds.list.some(function (d) { return d.id === ds.selectedId; })) {
            ds.selectedId = null;
        }
        if (!ds.canEdit || !ds.show) {
            ds.pending = null;
            ds.pasting = false;
            if (ds.tool !== 'select') {
                ds.tool = 'select';
            }
        }
    }

    // tools: { indexAtOrBefore, formatMoney, formatDate } de companyChart.js
    function attach(state, tools, data, elementId) {
        detach(state);
        var ds = newDrawingState(state, tools);
        ds.elementId = elementId;
        ds.container = document.getElementById(elementId);
        state.drawings = ds;
        var previous = remembered[elementId];
        if (previous) {
            ds.style = previous.style;
            ds.selectedId = previous.selectedId;
        }
        applyData(ds, data);
        activeState = state;
        bindKeys();
        redraw(state);
        notifyUi(state);

        // Un clic fuera de las líneas quita la selección (el resto del gráfico sigue funcionando como siempre)
        ds.onContainerDown = function (e) {
            if (ds.tool === 'select' && !ds.pasting && ds.selectedId !== null && !(e.target && e.target.closest && e.target.closest('.cd-drawing'))) {
                ds.selectedId = null;
                redraw(state);
                notifyUi(state);
            }
        };
        if (ds.container) {
            ds.container.addEventListener('pointerdown', ds.onContainerDown, true);
        }
    }

    function detach(state) {
        var ds = dsOf(state);
        if (!ds) {
            return;
        }
        remembered[ds.elementId] = { selectedId: ds.selectedId, style: ds.style };
        if (ds.container && ds.onContainerDown) {
            ds.container.removeEventListener('pointerdown', ds.onContainerDown, true);
        }
        if (ds.overlay && ds.overlay.parentNode) {
            ds.overlay.parentNode.removeChild(ds.overlay);
        }
        if (activeState === state) {
            activeState = null;
        }
        state.drawings = null;
    }

    // ---------------------------------------------------------------- API para el modal (por id del gráfico)

    function stateFor(elementId) {
        var state = window.companyChart && window.companyChart.getState ? window.companyChart.getState(elementId) : null;
        return state && state.drawings ? state : null;
    }

    function setTool(elementId, tool) {
        var state = stateFor(elementId);
        if (!state) {
            return;
        }
        var ds = state.drawings;
        // Al elegir una herramienta de dibujo se deja de seleccionar: el estilo elegido es el de los dibujos nuevos
        if (tool !== 'select') {
            ds.selectedId = null;
        }
        var allowed = tool === 'select' || (ds.canEdit && ds.show && (tool === 'horizontal' || tool === 'vertical' || tool === 'trend'));
        ds.tool = allowed ? tool : 'select';
        ds.pending = null;
        ds.pasting = false;
        redraw(state);
        notifyUi(state);
    }

    // style: { color?, width?, extendRight? }: valen para los dibujos nuevos y para el seleccionado
    function setStyle(elementId, styleJson) {
        var state = stateFor(elementId);
        if (!state) {
            return;
        }
        var ds = state.drawings;
        var style = JSON.parse(styleJson) || {};
        if (isSet(style.color)) { ds.style.color = style.color; }
        if (isSet(style.width)) { ds.style.width = style.width; }
        if (isSet(style.extendRight)) { ds.style.extendRight = !!style.extendRight; }

        var d = selectedDrawing(ds);
        if (d) {
            var backup = JSON.parse(JSON.stringify(d));
            if (isSet(style.color)) { d.color = style.color; }
            if (isSet(style.width)) { d.width = style.width; }
            if (isSet(style.extendRight) && d.kind === 'Trend') { d.extendRight = !!style.extendRight; }
            redraw(state);
            commitUpdate(state, d, backup);
        } else {
            notifyUi(state);
        }
    }

    function copy(elementId) {
        var state = stateFor(elementId);
        if (state) { copySelected(state); }
    }

    function paste(elementId) {
        var state = stateFor(elementId);
        if (state) { startPaste(state); }
    }

    function removeSelectedById(elementId) {
        var state = stateFor(elementId);
        return state ? removeSelected(state) : Promise.resolve();
    }

    // Sustituye todos los dibujos (deshacer, rehacer, bloque de histórico nuevo); conserva la selección si sigue existiendo
    function setDrawings(elementId, dataJson, selectId) {
        var state = stateFor(elementId);
        if (!state) {
            return;
        }
        var ds = state.drawings;
        applyData(ds, JSON.parse(dataJson));
        if (isSet(selectId)) {
            ds.selectedId = selectId;
        }
        redraw(state);
        notifyUi(state);
    }

    return {
        attach: attach,
        detach: detach,
        redraw: redraw,
        setTool: setTool,
        setStyle: setStyle,
        copy: copy,
        paste: paste,
        removeSelected: removeSelectedById,
        setDrawings: setDrawings,
        update: function (state, data) {
            var ds = dsOf(state);
            if (!ds) { return; }
            applyData(ds, data);
            redraw(state);
            notifyUi(state);
        }
    };
})();
