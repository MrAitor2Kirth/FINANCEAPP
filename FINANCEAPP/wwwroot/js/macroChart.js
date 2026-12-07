// Gráfico de las fichas de política monetaria (SPEC-24-01, RF-6 y RF-7) con ApexCharts: líneas sobre un eje de fechas,
// uno o dos ejes Y, zoom con el ratón y tramos 1A/5A/10A/Todo que elige la página. Las cifras llegan ya calculadas
// desde C# (unidad de pantalla, base 100 de la comparación, textos de la unidad de origen): aquí solo se pintan.
// Con comparación, al hacer zoom avisa a la página del tramo visible (OnMacroRangeChanged, 250 ms) y la página
// devuelve las series recalculadas con setData, sin mover la vista.
window.macroChart = (function () {
    var charts = {};
    var COLORS = ['#3F3B9B', '#E07B00', '#177A4D', '#C23B2E'];

    function isSet(value) {
        return value !== null && value !== undefined;
    }

    function formatNumber(value, decimals) {
        if (!isSet(value) || isNaN(value)) {
            return '';
        }
        return Number(value).toLocaleString('es-ES', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    }

    function withUnit(value, axis) {
        var text = formatNumber(value, isSet(axis.decimals) ? axis.decimals : 2);
        return text && axis.unit ? text + ' ' + axis.unit : text;
    }

    function formatDate(ms) {
        var d = new Date(ms);
        return d.toLocaleDateString('es-ES', { day: '2-digit', month: '2-digit', year: 'numeric' });
    }

    function escapeHtml(text) {
        return String(text || '').replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function toSeries(data) {
        return (data.series || []).map(function (s) {
            return {
                name: s.name,
                type: 'line',
                data: (s.points || []).map(function (p) { return [p[0], p[1]]; })
            };
        });
    }

    // Un eje por cada «axis» usado (0 a la izquierda, 1 a la derecha); cada serie se asocia por nombre
    function buildYAxes(data) {
        var axes = data.axes || [{ unit: '', decimals: 2 }];
        return axes.map(function (axis, index) {
            var names = (data.series || []).filter(function (s) { return (s.axis || 0) === index; }).map(function (s) { return s.name; });
            return {
                seriesName: names.length === 1 ? names[0] : names,
                opposite: index === 1,
                forceNiceScale: true,
                labels: {
                    minWidth: 60,
                    formatter: function (value) { return withUnit(value, axis); }
                },
                tooltip: { enabled: false }
            };
        });
    }

    // Valor de una serie en una fecha: el último punto con fecha menor o igual (las series pueden tener fechas distintas)
    function valueAt(series, ms) {
        var points = series.points || [];
        var low = 0, high = points.length - 1, found = -1;
        while (low <= high) {
            var mid = (low + high) >> 1;
            if (points[mid][0] <= ms) {
                found = mid;
                low = mid + 1;
            } else {
                high = mid - 1;
            }
        }
        return found >= 0 ? points[found] : null;
    }

    function tooltip(state, ms) {
        var data = state.data;
        var axes = data.axes || [];
        var rows = (data.series || []).map(function (s, i) {
            var point = valueAt(s, ms);
            if (!point || !isSet(point[1])) {
                return '';
            }
            var axis = axes[s.axis || 0] || {};
            var extra = point.length > 2 && point[2] ? ' <span class="text-muted">(' + escapeHtml(point[2]) + ')</span>' : '';
            return '<span class="macro-chart-dot" style="background:' + COLORS[i % COLORS.length] + '"></span>' +
                escapeHtml(s.name) + ': <strong>' + escapeHtml(withUnit(point[1], axis)) + '</strong>' + extra +
                (point[0] !== ms ? ' <span class="text-muted">(' + formatDate(point[0]) + ')</span>' : '');
        }).filter(function (r) { return r; });
        return '<div class="macro-chart-tooltip"><strong>' + formatDate(ms) + '</strong><br/>' + rows.join('<br/>') + '</div>';
    }

    function reportRange(state) {
        if (!state.data.comparing || !state.dotNet) {
            return;
        }
        if (state.timer) {
            clearTimeout(state.timer);
        }
        state.timer = setTimeout(function () {
            state.timer = null;
            if (!state.chart) {
                return;
            }
            var g = state.chart.w.globals;
            var key = Math.round(g.minX) + '-' + Math.round(g.maxX);
            if (key === state.reported) {
                return;
            }
            state.reported = key;
            state.dotNet.invokeMethodAsync('OnMacroRangeChanged', Math.round(g.minX), Math.round(g.maxX))
                .catch(function (error) { console.error('macroChart', error); });
        }, 250);
    }

    // Dibuja (o vuelve a dibujar) el gráfico. data: { series: [{ name, axis, points: [[ms, valor, texto?]] }],
    // axes: [{ unit, decimals }], comparing, view: { start, end } }
    function render(elementId, json, dotNetRef) {
        destroy(elementId);
        var container = document.getElementById(elementId);
        if (!container || typeof ApexCharts === 'undefined') {
            return false;
        }

        var data = JSON.parse(json) || {};
        var state = { data: data, dotNet: dotNetRef || null, chart: null, timer: null, reported: null };
        charts[elementId] = state;

        var options = {
            chart: {
                type: 'line',
                height: 380,
                animations: { enabled: false },
                zoom: { enabled: true, type: 'x', autoScaleYaxis: true },
                toolbar: { show: true, tools: { download: false, zoom: true, zoomin: true, zoomout: true, pan: true, reset: true } },
                events: {
                    zoomed: function () { reportRange(state); },
                    scrolled: function () { reportRange(state); }
                }
            },
            series: toSeries(data),
            colors: COLORS,
            stroke: { curve: 'straight', width: 2 },
            markers: { size: 0 },
            legend: { show: (data.series || []).length > 1, position: 'top' },
            xaxis: { type: 'datetime', labels: { datetimeUTC: false } },
            yaxis: buildYAxes(data),
            tooltip: {
                shared: false,
                custom: function (ctx) {
                    var s = ctx.w.config.series[ctx.seriesIndex];
                    var point = s && s.data[ctx.dataPointIndex];
                    return point ? tooltip(state, point[0]) : '';
                }
            },
            noData: { text: 'Sin datos en este periodo' }
        };

        state.chart = new ApexCharts(container, options);
        return Promise.resolve(state.chart.render()).then(function () {
            if (data.view && isSet(data.view.start) && isSet(data.view.end)) {
                state.chart.zoomX(data.view.start, data.view.end);
            }
            state.reported = null;
            reportRange(state);
            return true;
        });
    }

    // Tramo visible (null = todo)
    function setRange(elementId, startMs, endMs) {
        var state = charts[elementId];
        if (!state || !state.chart) {
            return;
        }
        if (isSet(startMs) && isSet(endMs)) {
            state.chart.zoomX(startMs, endMs);
        } else {
            state.chart.resetSeries(true, true);
        }
        reportRange(state);
    }

    // Tramo visible actual en ms
    function getView(elementId) {
        var state = charts[elementId];
        if (!state || !state.chart) {
            return null;
        }
        var g = state.chart.w.globals;
        return { start: Math.round(g.minX), end: Math.round(g.maxX) };
    }

    // Sustituye los datos de las series (comparación recalculada) sin mover la vista
    function setData(elementId, json) {
        var state = charts[elementId];
        if (!state || !state.chart) {
            return;
        }
        var data = JSON.parse(json) || {};
        var g = state.chart.w.globals;
        var min = g.minX, max = g.maxX;
        state.data.series = data.series || state.data.series;
        return Promise.resolve(state.chart.updateSeries(toSeries(state.data), false)).then(function () {
            state.chart.zoomX(min, max);
        });
    }

    function destroy(elementId) {
        var state = charts[elementId];
        if (!state) {
            return;
        }
        if (state.timer) {
            clearTimeout(state.timer);
        }
        if (state.chart) {
            state.chart.destroy();
        }
        delete charts[elementId];
    }

    return {
        render: render,
        setRange: setRange,
        getView: getView,
        setData: setData,
        destroy: destroy
    };
})();
