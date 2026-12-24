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
        if (i < 0) {
            return null;
        }
        // Más allá de la última sesión: índice estimado con el paso medio (el eje se alarga al guardar, RF-24), para
        // que un dibujo no desaparezca ni se deforme mientras se mueve o hasta que llega el eje alargado
        var lastX = s[s.length - 1].x;
        if (ms > lastX) {
            return s.length - 1 + (ms - lastX) / averageStepMs(s);
        }
        return i;
    }

    // Fecha (ms) de un índice del eje; más allá de la última sesión, estimada con el paso medio (RF-24)
    function msAtIndex(state, index) {
        var s = series(state);
        var last = s.length - 1;
        if (index <= last) {
            return s[Math.max(0, Math.round(index))].x;
        }
        return Math.round(s[last].x + (index - last) * averageStepMs(s));
    }

    // Desplazamiento entero de sesiones al mover el cuerpo de un dibujo: los dos extremos se mueven igual (forma intacta);
    // por la izquierda se para en la primera sesión, por la derecha puede pasar del final del eje
    function bodyShift(dIndex, indices) {
        var shift = Math.round(dIndex);
        var minIndex = Math.min.apply(null, indices);
        return Math.max(shift, -minIndex);
    }

    function clampIndex(state, value) {
        var last = series(state).length - 1;
        return Math.max(0, Math.min(last, Math.round(value)));
    }

    // Tipos con dos puntos (fecha y precio en cada uno): tendencia y rango (RF-25)
    function isTwoPoint(kind) {
        return kind === 'Trend' || kind === 'Range';
    }

    // Paso medio entre sesiones al final de la serie, para colocar puntos más allá de la última sesión (RF-24)
    function averageStepMs(s) {
        var n = Math.min(60, s.length - 1);
        if (n < 1) {
            return DAY_MS;
        }
        return (s[s.length - 1].x - s[s.length - 1 - n].x) / n;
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
        ds.axisZone = node('rect', { class: 'cd-axis-zone', fill: 'transparent' });
        var axisTitle = node('title');
        axisTitle.textContent = 'Arrastra arriba para ver más rango de precios y abajo para ampliar · doble clic: escala automática';
        ds.axisZone.appendChild(axisTitle);
        ds.axisZone.addEventListener('pointerdown', function (e) { onAxisDown(state, e); });
        ds.axisZone.addEventListener('dblclick', function (e) {
            e.preventDefault();
            window.companyChart.setManualY(ds.elementId, null);
        });
        ds.overlay.appendChild(ds.axisZone);
        ds.group = node('g', { 'clip-path': 'url(#' + ds.clipId + ')' });
        ds.overlay.appendChild(ds.group);
        container.appendChild(ds.overlay);
    }

    // Modo dibujo (RF-15, cambio 15/11/2026): barra de dibujo abierta, herramienta de dibujo, pegado o arrastre en
    // curso. En ese modo no se enseña el tooltip del periodo (apertura, cierre…), que tapa lo que se dibuja
    function blocksTooltip(state) {
        var ds = dsOf(state);
        return !!ds && ds.show && (ds.drawingMode || ds.tool !== 'select' || ds.pasting || !!ds.pending || !!ds.drag);
    }

    // La caja del tooltip la pinta ApexCharts aunque su contenido esté vacío: se oculta con una clase en los contenedores
    function applyTooltipMode(state) {
        var ds = dsOf(state);
        var off = blocksTooltip(state);
        [ds && ds.container, state.volumeChart && state.volumeChart.el].forEach(function (el) {
            if (el && el.classList) {
                el.classList.toggle('cd-tooltip-off', off);
            }
        });
    }

    function surfaceActive(ds) {
        // Medir (RF-23) no guarda nada: vale también sin edición (Horas)
        return ds.show && ((ds.canEdit && (ds.tool === 'horizontal' || ds.tool === 'vertical' || ds.tool === 'trend' || ds.tool === 'range' || ds.pasting)) || ds.tool === 'measure' || ds.tool === 'capture');
    }

    // ---------------------------------------------------------------- Recortar tramo (SPEC-25-01, RF-4)
    // Solo elige un tramo de periodos con precio y lo sombrea; la captura la guarda el modal con PriceDatasetService.

    var CAPTURE_COLOR = '#3B4CCA';

    // Último índice con precio (sin el tramo futuro del eje)
    function lastPricedIndex(state) {
        var s = series(state);
        var last = isSet(state.lastPriceIndex) ? state.lastPriceIndex : s.length - 1;
        return Math.max(0, Math.min(s.length - 1, last));
    }

    function captureIndex(state, value) {
        return Math.max(0, Math.min(lastPricedIndex(state), Math.round(value)));
    }

    function captureRange(ds) {
        var c = ds.capture;
        return c ? { from: Math.min(c.i1, c.i2), to: Math.max(c.i1, c.i2) } : null;
    }

    function drawCapture(state, geo) {
        var ds = dsOf(state);
        var r = captureRange(ds);
        if (!r) {
            return;
        }
        var x1 = xOf(geo, r.from - 0.5), x2 = xOf(geo, r.to + 0.5);
        var left = Math.max(geo.left, Math.min(x1, x2));
        var right = Math.min(geo.left + geo.width, Math.max(x1, x2));
        var box = node('rect', {
            x: left, y: geo.top, width: Math.max(1, right - left), height: geo.height,
            fill: CAPTURE_COLOR, 'fill-opacity': 0.12, stroke: CAPTURE_COLOR, 'stroke-width': 1, 'stroke-dasharray': '5 3', class: 'cd-capture'
        });
        box.style.pointerEvents = 'none';
        ds.group.appendChild(box);

        var count = r.to - r.from + 1;
        var label = node('text', {
            x: (left + right) / 2, y: geo.top + 16, 'text-anchor': 'middle', 'font-size': 12, 'font-weight': 700, fill: CAPTURE_COLOR
        });
        label.textContent = count + (count === 1 ? ' periodo' : ' periodos');
        label.style.pointerEvents = 'none';
        ds.group.appendChild(label);

        // Cortes de tramo (RF-10, cambio 24/12/2026): línea entre dos velas y número de cada tramo
        var cuts = ds.capture.cuts || [];
        var bounds = [r.from].concat(cuts).concat([r.to + 1]);
        cuts.forEach(function (c) {
            var x = xOf(geo, c - 0.5);
            if (x < geo.left || x > geo.left + geo.width) {
                return;
            }
            var line = node('line', {
                x1: x, y1: geo.top, x2: x, y2: geo.top + geo.height,
                stroke: CAPTURE_COLOR, 'stroke-width': 2, class: 'cd-capture-cut'
            });
            line.style.pointerEvents = 'none';
            ds.group.appendChild(line);
        });
        if (bounds.length > 2) {
            for (var k = 0; k < bounds.length - 1; k++) {
                var sx1 = Math.max(left, xOf(geo, bounds[k] - 0.5));
                var sx2 = Math.min(right, xOf(geo, bounds[k + 1] - 0.5));
                if (sx2 <= sx1) {
                    continue;
                }
                var num = node('text', {
                    x: (sx1 + sx2) / 2, y: geo.top + 32, 'text-anchor': 'middle', 'font-size': 12, 'font-weight': 700, fill: CAPTURE_COLOR
                });
                num.textContent = String(k + 1);
                num.style.pointerEvents = 'none';
                ds.group.appendChild(num);
            }
        }
    }

    // Las líneas de corte también se ven en el volumen, como anotaciones de su gráfico (solo cuando cambian)
    function syncVolumeCuts(state) {
        var ds = dsOf(state);
        var chart = state.volumeChart;
        if (!ds || !chart || !chart.w) {
            return;
        }
        var cuts = ds.capture && !ds.capture.dragging ? (ds.capture.cuts || []) : [];
        var key = cuts.join(',');
        if (ds.volumeCutsKey === key) {
            return;
        }
        (ds.volumeCutIds || []).forEach(function (id) { chart.removeAnnotation(id); });
        ds.volumeCutIds = cuts.map(function (c, i) {
            var id = 'capture-cut-' + i;
            chart.addXaxisAnnotation({ id: id, x: c - 0.5, borderColor: CAPTURE_COLOR, borderWidth: 2, strokeDashArray: 0, label: { text: '' } }, false);
            return id;
        });
        ds.volumeCutsKey = key;
    }

    // Pulsación sobre un recorte ya soltado: arrastra el corte más cercano (6 px) o añade uno entre dos velas.
    // El modal valida los cortes y calcula las cifras (C#); aquí solo se colocan.
    function editCaptureCut(state, p, e) {
        var ds = dsOf(state);
        var r = captureRange(ds);
        if (!r || ds.capture.dragging || p.index < r.from - 0.5 || p.index > r.to + 0.5) {
            return false;
        }
        var geo = p.geo;
        var px = e.clientX - geo.containerLeft;
        var cuts = ds.capture.cuts || (ds.capture.cuts = []);
        var boundaryAt = function (q) {
            return Math.max(r.from + 1, Math.min(r.to, Math.round(q.index + 0.5)));
        };
        var hit = -1;
        cuts.forEach(function (c, i) {
            if (Math.abs(xOf(geo, c - 0.5) - px) <= 6) {
                hit = i;
            }
        });
        if (hit < 0) {
            if (r.to - r.from < 1) {
                return true;
            }
            var b = boundaryAt(p);
            if (cuts.indexOf(b) < 0) {
                cuts.push(b);
                cuts.sort(function (a, c) { return a - c; });
            }
            redraw(state);
            notifyUi(state);
            return true;
        }

        var dragged = cuts[hit];
        var move = function (ev) {
            var q = pointerData(state, ev);
            if (!q || !ds.capture) {
                return;
            }
            var b = boundaryAt(q);
            if (b !== cuts[hit] && cuts.indexOf(b) < 0) {
                cuts[hit] = b;
                redraw(state);
            }
        };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            if (ds.capture) {
                cuts.sort(function (a, c) { return a - c; });
                redraw(state);
                if (dragged !== cuts[hit]) {
                    notifyUi(state);
                }
            }
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
        return true;
    }

    function startCapture(state, p) {
        var ds = dsOf(state);
        var idx = captureIndex(state, p.index);
        ds.capture = { i1: idx, i2: idx, dragging: true, cuts: [] };
        redraw(state);
        notifyUi(state);

        var move = function (ev) {
            var q = pointerData(state, ev);
            if (!q || !ds.capture) {
                return;
            }
            ds.capture.i2 = captureIndex(state, q.index);
            redraw(state);
        };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            if (ds.capture) {
                ds.capture.dragging = false;
            }
            redraw(state);
            // Al soltar, el modal recibe el tramo y abre su panel de confirmación
            notifyUi(state);
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
    }

    // ---------------------------------------------------------------- Medir (RF-23)
    // Temporal: no se guarda ni entra en el historial. La variación se calcula aquí, en cada movimiento del ratón, como
    // excepción documentada al principio 3 (D38): es solo presentación y pedirla a C# en cada movimiento sería lento.

    var MEASURE_UP = '#177A4D';
    var MEASURE_DOWN = '#C23B2E';

    function signed(text, value) {
        return (value > 0 ? '+' : value < 0 ? '−' : '') + text;
    }

    // «+12,40 % · +8,20 $»; con un precio inicial ≤ 0 la variación no tiene sentido y sale «—»
    function measureLabel(state, m) {
        var ds = dsOf(state);
        var diff = m.p2 - m.p1;
        var pct = m.p1 > 0 ? diff / m.p1 * 100 : null;
        var pctText = pct === null
            ? '— %'
            : signed(Math.abs(pct).toLocaleString('es-ES', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' %', pct);
        return pctText + ' · ' + signed(ds.tools.formatMoney(Math.abs(diff), state.symbol), diff);
    }

    function drawMeasure(state, geo) {
        var ds = dsOf(state);
        var m = ds.measure;
        if (!m) {
            return;
        }
        var x1 = xOf(geo, m.i1), x2 = xOf(geo, m.i2);
        var y1 = yOf(geo, m.p1), y2 = yOf(geo, m.p2);
        var color = m.p2 >= m.p1 ? MEASURE_UP : MEASURE_DOWN;
        var left = Math.min(x1, x2), top = Math.min(y1, y2);
        var box = node('rect', {
            x: left, y: top, width: Math.max(1, Math.abs(x2 - x1)), height: Math.max(1, Math.abs(y2 - y1)),
            fill: color, 'fill-opacity': 0.15, stroke: color, 'stroke-width': 1, class: 'cd-measure'
        });
        box.style.pointerEvents = 'none';
        ds.group.appendChild(box);

        // Flecha de A a B
        var arrow = node('line', { x1: x1, y1: y1, x2: x2, y2: y2, stroke: color, 'stroke-width': 1.5, 'stroke-dasharray': '4 3' });
        arrow.style.pointerEvents = 'none';
        ds.group.appendChild(arrow);

        // Etiqueta sobre el rectángulo (o debajo si no cabe arriba)
        var text = measureLabel(state, m);
        var labelY = top - 8 > geo.top + 14 ? top - 8 : Math.max(y1, y2) + 18;
        var label = node('text', {
            x: (x1 + x2) / 2, y: labelY, 'text-anchor': 'middle', 'font-size': 12, 'font-weight': 700, fill: '#FFFFFF'
        });
        label.textContent = text;
        label.style.pointerEvents = 'none';
        ds.group.appendChild(label);
        // Fondo de la etiqueta, del ancho del texto
        try {
            var bb = label.getBBox();
            var bg = node('rect', { x: bb.x - 6, y: bb.y - 3, width: bb.width + 12, height: bb.height + 6, rx: 4, fill: color });
            bg.style.pointerEvents = 'none';
            ds.group.insertBefore(bg, label);
        } catch (e) {
            // getBBox no está disponible si la capa está oculta: la etiqueta se ve sin fondo
            label.setAttribute('fill', color);
        }
    }

    function startMeasure(state, e, p) {
        var ds = dsOf(state);
        var idx = clampIndex(state, p.index);
        ds.measure = { i1: idx, p1: p.price, i2: idx, p2: p.price, dragging: true };
        redraw(state);
        notifyUi(state);

        var move = function (ev) {
            var q = pointerData(state, ev);
            if (!q || !ds.measure) {
                return;
            }
            ds.measure.i2 = clampIndex(state, q.index);
            ds.measure.p2 = q.price;
            redraw(state);
        };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            if (ds.measure) {
                ds.measure.dragging = false;
            }
            redraw(state);
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
    }

    function redraw(state) {
        var ds = dsOf(state);
        if (!ds || !ds.container) {
            return;
        }
        syncVolumeCuts(state);
        ensureOverlay(state);
        applyTooltipMode(state);
        var geo = geometry(state);
        ds.overlay.style.display = geo ? '' : 'none';
        while (ds.group.firstChild) {
            ds.group.removeChild(ds.group.firstChild);
        }
        if (!geo) {
            return;
        }

        // Zona de las cifras del eje de precios (RF-27): a la izquierda de la zona de trazado
        ds.axisZone.setAttribute('x', 0);
        ds.axisZone.setAttribute('y', geo.top);
        ds.axisZone.setAttribute('width', Math.max(0, geo.left - 2));
        ds.axisZone.setAttribute('height', geo.height);
        ds.axisZone.style.pointerEvents = 'all';
        ds.axisZone.style.cursor = 'ns-resize';

        if (!ds.show) {
            ds.hitRect.style.pointerEvents = 'none';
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
        drawDraft(state, geo);
        drawMeasure(state, geo);
        drawCapture(state, geo);
    }

    // ---------------------------------------------------------------- Rango (RF-25)

    // Caja del rango en píxeles; con prolongar, hasta el final del eje (o de la zona de trazado)
    function rangeBox(state, geo, d, r) {
        var x1 = xOf(geo, Math.min(r.i1, r.i2));
        var x2 = xOf(geo, Math.max(r.i1, r.i2));
        if (d.extendRight) {
            x2 = Math.max(x2, Math.min(geo.left + geo.width, xOf(geo, series(state).length - 1)));
        }
        var top = yOf(geo, Math.max(r.p1, r.p2));
        var bottom = yOf(geo, Math.min(r.p1, r.p2));
        return { x: x1, y: top, w: Math.max(1, x2 - x1), h: Math.max(1, bottom - top) };
    }

    // Altura del rango («Altura: +12,40 % · 8,20 $»): llega calculada desde C# (heightPct, heightDiff)
    function rangeLabel(state, d) {
        var ds = dsOf(state);
        var pct = isSet(d.heightPct)
            ? '+' + Number(d.heightPct).toLocaleString('es-ES', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' %'
            : '— %';
        return 'Altura: ' + pct + ' · ' + ds.tools.formatMoney(d.heightDiff, state.symbol);
    }

    function drawRange(state, geo, d, r, selected, group) {
        var ds = dsOf(state);
        var b = rangeBox(state, geo, d, r);
        var area = node('rect', {
            x: b.x, y: b.y, width: b.w, height: b.h, fill: d.color, 'fill-opacity': 0.15,
            stroke: d.color, 'stroke-width': d.width + (selected ? 1 : 0), class: 'cd-hit-line'
        });
        // Todo el área sirve para seleccionarlo y moverlo
        area.style.pointerEvents = surfaceActive(ds) ? 'none' : 'all';
        area.style.cursor = selected && ds.canEdit ? 'move' : 'pointer';
        area.addEventListener('pointerdown', function (e) { onLineDown(state, d, 'body', e); });
        var title = node('title');
        title.textContent = describe(state, d);
        area.appendChild(title);
        group.appendChild(area);

        if (!selected) {
            return;
        }

        // Tiradores en las 4 esquinas reales (sin la prolongación): cXY = fecha X y precio Y
        var xs = { 1: xOf(geo, r.i1), 2: xOf(geo, r.i2) };
        var ys = { 1: yOf(geo, r.p1), 2: yOf(geo, r.p2) };
        ['c11', 'c12', 'c21', 'c22'].forEach(function (part) {
            var handle = node('circle', { cx: xs[part[1]], cy: ys[part[2]], r: 5, fill: '#FFFFFF', stroke: d.color, 'stroke-width': 2 });
            handle.style.pointerEvents = surfaceActive(ds) ? 'none' : 'all';
            handle.style.cursor = ds.canEdit ? 'grab' : 'pointer';
            handle.addEventListener('pointerdown', function (e) { onLineDown(state, d, part, e); });
            group.appendChild(handle);
        });

        if (isSet(d.heightDiff)) {
            var labelY = b.y - 8 > geo.top + 14 ? b.y - 8 : b.y + b.h + 18;
            var label = node('text', { x: b.x + b.w / 2, y: labelY, 'text-anchor': 'middle', 'font-size': 12, 'font-weight': 700, fill: d.color });
            label.textContent = rangeLabel(state, d);
            label.style.pointerEvents = 'none';
            group.appendChild(label);
        }
    }

    // Rango que se está dibujando (arrastre con la herramienta Rango)
    function drawDraft(state, geo) {
        var ds = dsOf(state);
        var g = ds.draft;
        if (!g) {
            return;
        }
        var b = rangeBox(state, geo, { extendRight: false }, g);
        var rect = node('rect', {
            x: b.x, y: b.y, width: b.w, height: b.h, fill: ds.style.color, 'fill-opacity': 0.12,
            stroke: ds.style.color, 'stroke-width': ds.style.width, 'stroke-dasharray': '6 4'
        });
        rect.style.pointerEvents = 'none';
        ds.group.appendChild(rect);
    }

    function startRangeDraft(state, p) {
        var ds = dsOf(state);
        var idx = clampIndex(state, p.index);
        ds.draft = { i1: idx, p1: p.price, i2: idx, p2: p.price };
        redraw(state);
        notifyUi(state);

        var move = function (ev) {
            var q = pointerData(state, ev);
            if (!q || !ds.draft) {
                return;
            }
            ds.draft.i2 = clampIndex(state, q.index);
            ds.draft.p2 = q.price;
            redraw(state);
        };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            var g = ds.draft;
            ds.draft = null;
            // Sin anchura o sin altura no hay rango: se descarta sin avisar (fue un clic, no un arrastre)
            if (!g || g.i1 === g.i2 || g.p1 === g.p2) {
                redraw(state);
                notifyUi(state);
                return;
            }
            var s = series(state);
            create(state, {
                kind: 'Range', x1: s[g.i1].x, y1: g.p1, x2: s[g.i2].x, y2: g.p2,
                extendRight: ds.style.extendRight, color: ds.style.color, width: ds.style.width
            });
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
    }

    // ---------------------------------------------------------------- Rango con paralela (RF-26)

    function hasChannel(d) {
        return isSet(d.channelOffset) && Number(d.channelOffset) !== 0 && d.kind !== 'Range';
    }

    // Posición de la paralela: la misma geometría desplazada en precio (horizontal y tendencia) o en días (vertical)
    function parallelData(state, d, r) {
        var off = Number(d.channelOffset);
        if (d.kind === 'Vertical') {
            var i = anchorIndex(state, d.x1 + off * DAY_MS);
            return i === null ? null : { i1: i, p1: r.p1, i2: r.i2, p2: r.p2 };
        }
        return { i1: r.i1, p1: r.p1 + off, i2: r.i2, p2: isSet(r.p2) ? r.p2 + off : r.p2 };
    }

    // Distancia por defecto de la paralela (D46): 10 % de lo visible; en la vertical, en días
    function defaultChannelOffset(state, kind) {
        var geo = geometry(state);
        if (!geo) {
            return null;
        }
        if (kind === 'Vertical') {
            var sessions = (geo.maxX - geo.minX) * 0.1;
            return Math.max(1, Math.round(sessions * averageStepMs(series(state)) / DAY_MS));
        }
        return Math.round((geo.maxY - geo.minY) * 0.1 * 10000) / 10000;
    }

    // Línea discontinua (vistas previas), con su paralela si la lleva
    function drawDashed(state, geo, shape, r) {
        var ds = dsOf(state);
        var parts = [segment(state, geo, shape, r)];
        if (hasChannel(shape)) {
            var pr = parallelData(state, shape, r);
            if (pr) {
                parts.push(segment(state, geo, shape, pr));
            }
        }
        parts.forEach(function (sg) {
            var line = node('line', {
                x1: sg.x1, y1: sg.y1, x2: sg.x2, y2: sg.y2,
                stroke: shape.color, 'stroke-width': shape.width, 'stroke-dasharray': '6 4', opacity: 0.7
            });
            line.style.pointerEvents = 'none';
            ds.group.appendChild(line);
        });
    }

    function drawOne(state, geo, d) {
        var ds = dsOf(state);
        var r = resolve(state, d);
        if (!r) {
            return;
        }
        var selected = d.id === ds.selectedId;
        var group = node('g', { class: 'cd-drawing', 'data-id': d.id });

        if (d.kind === 'Range') {
            drawRange(state, geo, d, r, selected, group);
            ds.group.appendChild(group);
            return;
        }

        var seg = segment(state, geo, d, r);

        // Rango (RF-26): sombreado entre las dos líneas y la paralela, que también sirven para seleccionarlo y moverlo
        var pseg = null;
        if (hasChannel(d)) {
            var pr = parallelData(state, d, r);
            if (pr) {
                pseg = segment(state, geo, d, pr);
                var band = node('polygon', {
                    points: [seg.x1, seg.y1, seg.x2, seg.y2, pseg.x2, pseg.y2, pseg.x1, pseg.y1].join(' '),
                    fill: d.color, 'fill-opacity': 0.08, stroke: 'none', class: 'cd-hit-line'
                });
                band.style.pointerEvents = surfaceActive(ds) ? 'none' : 'all';
                band.style.cursor = selected && ds.canEdit ? 'move' : 'pointer';
                band.addEventListener('pointerdown', function (e) { onLineDown(state, d, 'body', e); });
                group.appendChild(band);

                var phit = node('line', { x1: pseg.x1, y1: pseg.y1, x2: pseg.x2, y2: pseg.y2, stroke: 'transparent', 'stroke-width': HIT_WIDTH, class: 'cd-hit-line' });
                phit.style.pointerEvents = surfaceActive(ds) ? 'none' : 'stroke';
                phit.style.cursor = selected && ds.canEdit ? 'move' : 'pointer';
                phit.addEventListener('pointerdown', function (e) { onLineDown(state, d, 'body', e); });
                group.appendChild(phit);

                var pline = node('line', {
                    x1: pseg.x1, y1: pseg.y1, x2: pseg.x2, y2: pseg.y2,
                    stroke: d.color, 'stroke-width': d.width + (selected ? 1 : 0), 'stroke-linecap': 'round'
                });
                pline.style.pointerEvents = 'none';
                group.appendChild(pline);
            }
        }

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

        // Tirador cuadrado en el centro de la paralela: cambia la anchura del rango sin girarlo (RF-26)
        if (selected && pseg) {
            var hx = (pseg.x1 + pseg.x2) / 2;
            var hy = (pseg.y1 + pseg.y2) / 2;
            if (d.kind === 'Horizontal') {
                hx = geo.left + geo.width / 2;
            } else if (d.kind === 'Vertical') {
                hy = geo.top + geo.height / 2;
            }
            var wh = node('rect', { x: hx - 5, y: hy - 5, width: 10, height: 10, fill: '#FFFFFF', stroke: d.color, 'stroke-width': 2 });
            wh.style.pointerEvents = surfaceActive(ds) ? 'none' : 'all';
            wh.style.cursor = ds.canEdit ? (d.kind === 'Vertical' ? 'ew-resize' : 'ns-resize') : 'pointer';
            wh.addEventListener('pointerdown', function (e) { onLineDown(state, d, 'width', e); });
            group.appendChild(wh);
        }

        ds.group.appendChild(group);
    }

    function describe(state, d) {
        var ds = dsOf(state);
        if (hasChannel(d)) {
            var off = Number(d.channelOffset);
            var width = d.kind === 'Vertical' ? Math.abs(off) + ' días' : ds.tools.formatMoney(Math.abs(off), state.symbol);
            return 'Rango de ' + width + ' · ' + describeLine(state, d);
        }
        return describeLine(state, d);
    }

    function describeLine(state, d) {
        var ds = dsOf(state);
        var fmt = function (ms) { return ds.tools.formatDate(ms, state.granularity); };
        if (d.kind === 'Horizontal') {
            return 'Línea horizontal: ' + ds.tools.formatMoney(d.y1, state.symbol);
        }
        if (d.kind === 'Vertical') {
            return 'Línea vertical: ' + fmt(d.x1);
        }
        if (d.kind === 'Range') {
            return 'Rango: ' + fmt(d.x1) + ' → ' + fmt(d.x2) + ', de ' + ds.tools.formatMoney(Math.min(d.y1, d.y2), state.symbol) + ' a ' + ds.tools.formatMoney(Math.max(d.y1, d.y2), state.symbol);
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

        // Pegado de una tendencia o un rango: forma completa aunque su punto 2 pase del final del eje (RF-24)
        if (ds.pasting && clipboard && isTwoPoint(clipboard.kind)) {
            var shape = { kind: clipboard.kind, color: clipboard.color, width: clipboard.width, extendRight: clipboard.extendRight, channelOffset: clipboard.channelOffset };
            var vr = { i1: mouseIdx, p1: ds.mouse.price, i2: pastedEndIndex(state, mouseIdx), p2: ds.mouse.price + clipboard.priceDelta };
            if (shape.kind === 'Range') {
                var b = rangeBox(state, geo, shape, vr);
                var box = node('rect', {
                    x: b.x, y: b.y, width: b.w, height: b.h, fill: shape.color, 'fill-opacity': 0.12,
                    stroke: shape.color, 'stroke-width': shape.width, 'stroke-dasharray': '6 4', opacity: 0.8
                });
                box.style.pointerEvents = 'none';
                ds.group.appendChild(box);
            } else {
                drawDashed(state, geo, shape, vr);
            }
            return;
        }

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
        // Con el modo Rango, la vista previa ya enseña la paralela (RF-26)
        if (preview && !ds.pasting && ds.channelMode) {
            preview.channelOffset = defaultChannelOffset(state, preview.kind);
        }

        if (!preview) {
            return;
        }
        var r = resolve(state, preview);
        if (!r) {
            return;
        }
        drawDashed(state, geo, preview, r);
    }

    // Fecha (ms) del punto 2 de una tendencia pegada con su punto 1 en el índice: mismas sesiones si se pega en la
    // temporalidad en que se copió; si no, la misma duración en días. null si se sale del eje
    function pastedEnd(state, index) {
        var s = series(state);
        var i2 = pastedEndIndex(state, index);
        // Más allá de la última sesión no hay fecha en el eje: el modal suma los días y alarga el eje (RF-24)
        return i2 > s.length - 1 || i2 !== Math.round(i2) ? null : s[i2].x;
    }

    // Índice del punto 2 de una tendencia o un rango pegado con su punto 1 en el índice: mismas sesiones en la misma
    // temporalidad; si no, la misma duración en días. Puede pasar de la última sesión (índice virtual, RF-24)
    function pastedEndIndex(state, index) {
        var s = series(state);
        var last = s.length - 1;
        if (isSet(clipboard.sessions) && clipboard.granularity === state.granularity) {
            return index + clipboard.sessions;
        }
        var target = s[index].x + clipboard.durationDays * DAY_MS;
        if (target <= s[last].x) {
            return Math.max(index, dsOf(state).tools.indexAtOrBefore(s, target));
        }
        return last + (target - s[last].x) / averageStepMs(s);
    }

    // Forma que tendría el dibujo copiado si se pegara con su ancla en (índice, precio); solo para la vista previa
    function pastedShape(state, index, price) {
        var s = series(state);
        var shape = { kind: clipboard.kind, color: clipboard.color, width: clipboard.width, extendRight: clipboard.extendRight, channelOffset: clipboard.channelOffset };
        if (clipboard.kind === 'Horizontal') {
            shape.y1 = price;
        } else if (clipboard.kind === 'Vertical') {
            shape.x1 = s[index].x;
        } else {
            shape.x1 = s[index].x;
            shape.y1 = price;
            var x2 = pastedEnd(state, index);
            if (x2 === null) {
                return null;
            }
            shape.x2 = x2;
            shape.y2 = price + clipboard.priceDelta;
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
            pasting: ds.pasting,
            channelMode: !!ds.channelMode,
            // Tramo recortado y ya soltado (SPEC-25-01): índices de los periodos inicial y final
            captureFrom: null,
            captureTo: null,
            // Cortes de tramo (RF-10): índice de la primera vela de cada tramo nuevo
            captureCuts: []
        };
        var cr = ds.capture && !ds.capture.dragging ? captureRange(ds) : null;
        if (cr) {
            ui.captureFrom = cr.from;
            ui.captureTo = cr.to;
            ui.captureCuts = (ds.capture.cuts || []).slice();
        }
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
        return {
            id: d.id, kind: d.kind, x1: d.x1, y1: d.y1, x2: d.x2, y2: d.y2, extendRight: !!d.extendRight,
            channelOffset: isSet(d.channelOffset) ? Number(d.channelOffset) : null, color: d.color, width: d.width
        };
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
        var had = !!ds.pending || ds.pasting || !!ds.measure || !!ds.draft || !!ds.capture;
        ds.draft = null;
        ds.pending = null;
        ds.pasting = false;
        ds.measure = null;
        ds.capture = null;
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

    function pasteAt(state, index, price) {
        var ds = dsOf(state);
        ds.pasting = false;
        // El punto 2 de la tendencia se calcula aquí, con las sesiones del eje (forma exacta); el modal valida
        var payload = { clip: clipboard, x: series(state)[index].x, y: price };
        if (isTwoPoint(clipboard.kind)) {
            payload.x2 = pastedEnd(state, index);
        }
        return callEdit(state, 'paste', payload).then(function (result) {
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
        var trend = isTwoPoint(d.kind);
        var r = trend ? resolve(state, d) : null;
        clipboard = {
            kind: d.kind,
            color: d.color,
            width: d.width,
            extendRight: trend && !!d.extendRight,
            durationDays: trend ? Math.round((d.d2 - d.d1) / DAY_MS) : 0,
            // Diferencia de precio absoluta: con la misma duración la línea pegada conserva su forma (cambio 15/11/2026)
            priceDelta: trend ? d.y2 - d.y1 : 0,
            // Rango (RF-26): la paralela se pega con la misma anchura
            channelOffset: hasChannel(d) ? Number(d.channelOffset) : null,
            // Sesiones entre los dos puntos en la temporalidad en que se copió: al pegar en la misma temporalidad se usan
            // en lugar de los días, para que la anchura sea exacta (los fines de semana caen distinto según dónde se pegue)
            sessions: trend && r ? r.i2 - r.i1 : null,
            granularity: state.granularity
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

        // Medir: cada pulsación empieza otra medición (y un clic sin arrastrar quita la anterior)
        if (ds.tool === 'measure') {
            startMeasure(state, e, p);
            return;
        }

        // Recortar tramo (SPEC-25-01): dentro del recorte soltado se ponen o mueven cortes (RF-10); fuera, otro tramo
        if (ds.tool === 'capture') {
            if (!editCaptureCut(state, p, e)) {
                startCapture(state, p);
            }
            return;
        }

        // Rango (RF-25): se dibuja arrastrando de una esquina a la opuesta
        if (ds.tool === 'range' && !ds.pasting) {
            startRangeDraft(state, p);
            return;
        }

        var idx = clampIndex(state, p.index);
        var ms = series(state)[idx].x;

        if (ds.pasting) {
            pasteAt(state, idx, p.price);
            return;
        }

        // Con el modo Rango (RF-26) la línea nueva sale con su paralela a la distancia por defecto
        var channel = function (kind) { return ds.channelMode ? defaultChannelOffset(state, kind) : null; };
        if (ds.tool === 'horizontal') {
            create(state, { kind: 'Horizontal', y1: p.price, extendRight: false, channelOffset: channel('Horizontal'), color: ds.style.color, width: ds.style.width });
        } else if (ds.tool === 'vertical') {
            create(state, { kind: 'Vertical', x1: ms, extendRight: false, channelOffset: channel('Vertical'), color: ds.style.color, width: ds.style.width });
        } else if (ds.tool === 'trend') {
            if (!ds.pending) {
                ds.pending = { x1: ms, y1: p.price };
                redraw(state);
                notifyUi(state);
            } else {
                create(state, {
                    kind: 'Trend', x1: ds.pending.x1, y1: ds.pending.y1, x2: ms, y2: p.price,
                    extendRight: ds.style.extendRight, channelOffset: channel('Trend'), color: ds.style.color, width: ds.style.width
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

        // Antes los extremos se topaban por separado con el final del eje y la línea se deformaba al moverla (corrección
        // del 29/11/2026): ahora el cuerpo se desplaza entero y los tiradores pueden pasar del final del eje
        var pointerIndex = Math.max(0, Math.round(p.index));
        // Tirador de anchura del rango (RF-26): solo cambia la distancia de la paralela, nunca a 0
        if (drag.part === 'width') {
            var pricePerPixel = (p.geo.maxY - p.geo.minY) / p.geo.height;
            if (d.kind === 'Vertical') {
                var days = Math.round((msAtIndex(state, pointerIndex) - d.x1) / DAY_MS);
                if (days !== 0) {
                    d.channelOffset = days;
                }
            } else {
                var base = d.y1;
                if (d.kind === 'Trend' && o.r.i2 !== o.r.i1) {
                    base = o.r.p1 + (o.r.p2 - o.r.p1) * (p.index - o.r.i1) / (o.r.i2 - o.r.i1);
                }
                var off = p.price - base;
                if (Math.abs(off) >= pricePerPixel) {
                    d.channelOffset = off;
                }
            }
            redraw(state);
            return;
        }
        if (d.kind === 'Horizontal') {
            d.y1 = o.y1 + dPrice;
        } else if (d.kind === 'Vertical') {
            d.x1 = msAtIndex(state, o.r.i1 + bodyShift(dIndex, [o.r.i1]));
        } else if (d.kind === 'Range') {
            if (drag.part === 'body') {
                var rs = bodyShift(dIndex, [o.r.i1, o.r.i2]);
                d.x1 = msAtIndex(state, o.r.i1 + rs);
                d.x2 = msAtIndex(state, o.r.i2 + rs);
                d.y1 = o.y1 + dPrice;
                d.y2 = o.y2 + dPrice;
            } else {
                // Esquina cXY: su fecha (X = 1 o 2) y su precio (Y = 1 o 2) siguen al puntero
                var cornerX = msAtIndex(state, pointerIndex);
                if (drag.part[1] === '1') { d.x1 = cornerX; } else { d.x2 = cornerX; }
                if (drag.part[2] === '1') { d.y1 = p.price; } else { d.y2 = p.price; }
            }
        } else if (drag.part === 'p1') {
            d.x1 = msAtIndex(state, pointerIndex);
            d.y1 = p.price;
        } else if (drag.part === 'p2') {
            d.x2 = msAtIndex(state, pointerIndex);
            d.y2 = p.price;
        } else {
            var ts = bodyShift(dIndex, [o.r.i1, o.r.i2]);
            d.x1 = msAtIndex(state, o.r.i1 + ts);
            d.x2 = msAtIndex(state, o.r.i2 + ts);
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

    // ---------------------------------------------------------------- Escala de precios (RF-27)

    // Arrastrar las cifras del eje: hacia arriba se ve más rango (encoge), hacia abajo menos (estira), alrededor del centro
    function onAxisDown(state, e) {
        if (e.button !== 0 || !window.companyChart || !window.companyChart.getScale) {
            return;
        }
        var ds = dsOf(state);
        var start = window.companyChart.getScale(ds.elementId);
        if (!start) {
            return;
        }
        e.preventDefault();
        e.stopPropagation();
        var startY = e.clientY;
        var center = (start.min + start.max) / 2;
        var range = start.max - start.min;
        var pending = null;
        var frame = null;
        var apply = function () {
            frame = null;
            if (pending) {
                window.companyChart.setManualY(ds.elementId, pending);
            }
        };
        var move = function (ev) {
            var factor = Math.exp(-(ev.clientY - startY) * 0.005);
            var half = range * factor / 2;
            pending = { min: center - half, max: center + half };
            // Un redibujo por fotograma como mucho
            if (!frame) {
                frame = window.requestAnimationFrame(apply);
            }
        };
        var up = function () {
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            if (frame) {
                window.cancelAnimationFrame(frame);
                apply();
            }
        };
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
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
        ds.drawingMode = !!data.drawingMode;
        ds.channelMode = !!data.channelMode;
        ds.list = (data.items || []).slice();
        if (ds.selectedId !== null && !ds.list.some(function (d) { return d.id === ds.selectedId; })) {
            ds.selectedId = null;
        }
        if (!ds.show) {
            ds.measure = null;
            ds.capture = null;
        }
        if (!ds.canEdit || !ds.show) {
            ds.pending = null;
            ds.pasting = false;
            // Medir y Recortar no guardan dibujos: siguen disponibles sin edición (Horas), no con la capa oculta o al comparar
            if (ds.tool !== 'select' && !((ds.tool === 'measure' || ds.tool === 'capture') && ds.show)) {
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
        if (ds.container && ds.container.classList) {
            ds.container.classList.remove('cd-tooltip-off');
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
        var allowed = tool === 'select'
            || (ds.canEdit && ds.show && (tool === 'horizontal' || tool === 'vertical' || tool === 'trend' || tool === 'range'))
            || (ds.show && (tool === 'measure' || tool === 'capture'));
        ds.tool = allowed ? tool : 'select';
        ds.pending = null;
        ds.pasting = false;
        ds.measure = null;
        ds.capture = null;
        ds.draft = null;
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
            if (isSet(style.extendRight) && isTwoPoint(d.kind)) { d.extendRight = !!style.extendRight; }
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

    // Interruptor Rango (RF-26): las líneas nuevas salen con su paralela
    function setChannelMode(elementId, on) {
        var state = stateFor(elementId);
        if (!state) {
            return;
        }
        state.drawings.channelMode = !!on;
        redraw(state);
        notifyUi(state);
    }

    // Barra de dibujo abierta o cerrada (el modal avisa al abrirla y cerrarla)
    function setDrawingMode(elementId, on) {
        var state = stateFor(elementId);
        if (!state) {
            return;
        }
        state.drawings.drawingMode = !!on;
        redraw(state);
    }

    return {
        attach: attach,
        blocksTooltip: blocksTooltip,
        setChannelMode: setChannelMode,
        setDrawingMode: setDrawingMode,
        detach: detach,
        redraw: redraw,
        setTool: setTool,
        // Quita el tramo sombreado del recorte (SPEC-25-01) tras guardarlo o cancelarlo; la herramienta sigue activa
        // Cortes de tramo que fija el modal (RF-10): el propuesto al soltar o los últimos válidos
        setCaptureCuts: function (elementId, cuts) {
            var state = stateFor(elementId);
            if (!state || !state.drawings.capture) {
                return;
            }
            state.drawings.capture.cuts = (cuts || []).slice().sort(function (a, b) { return a - b; });
            redraw(state);
            notifyUi(state);
        },
        clearCapture: function (elementId) {
            var state = stateFor(elementId);
            if (!state || !state.drawings.capture) {
                return;
            }
            state.drawings.capture = null;
            redraw(state);
            notifyUi(state);
        },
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
