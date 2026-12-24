# SPEC-25 · Sección Análisis

| | |
|---|---|
| **Categoría** | 8. Análisis |
| **Identificador** | SPEC-25 |
| **Documento** | `spec25-analysis/spec25.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Funciones nuevas de la sección «Análisis» del menú, que ya agrupa Histórico (SPEC-17) y Política monetaria (SPEC-24). Cada función es su propio módulo activable dentro de la sección. La primera: «Capturas de datos» (`/datasets`), para sacar datos de cotización por empresa y fechas o recortados desde el gráfico. Más adelante, los patrones del gráfico (idea ID-18). Las capturas se guardan en la carpeta de análisis del entorno (`Analisis`), común a las funciones de la sección.

## 1. Estado

**Capturas de datos** ([SPEC-25-01](spec25-01-price-dataset-export/spec25-01.md), 08/12/2026; compilada, pendiente de probar a mano):

- Módulo activable `AppModule.Datasets`, página `/datasets` (`Components/Pages/Datasets/DatasetsHub.razor`) en la sección «Análisis» del menú.
- `IPriceDatasetService` exporta por fechas o desde el recorte del gráfico (botón de tijeras; herramienta `capture` en `chartDrawings.js`, imagen con `companyChart.captureRange`), lista y borra capturas. No hay tablas: cada captura es una carpeta `<raíz>\<TICKER>\<aaaaMMdd-HHmmss>_<granularity>_<desde>_<hasta>` con `data.csv`, `metadata.json`, `README.md` y `chart.png` (recorte).
- Raíz: `AnalysisSettings` (clave `Analysis.Folder`; vacía = `AppEnvironment.AnalysisFolder`, `Analisis` en cada entorno). Se vacía en la copia inicial de Producción.
- Fórmulas de volatilidad en `PriceStatsCalculator` (las mismas que `get_price_stats` de SPEC-23-01), con 20 periodos de calentamiento. Solo se lee el histórico guardado; Horas, solo desde el gráfico (memoria).

**Patrones** ([SPEC-25-02](spec25-02-chart-patterns/spec25-02.md), 24/12/2026; compilada, pendiente de probar a mano):

- Módulo activable `AppModule.Patterns`, página `/patterns` (`Components/Pages/Patterns/`), bloque «Señales de patrones» en Inicio. Disponible también en Android (sin crear ni calibrar).
- Una captura de `/datasets` o del recorte (Diario o Semanal, 10 velas o más) se marca como patrón: sus velas se copian a `ChartPatternPoints` y la imagen se queda en su carpeta.
- Nota de parecido, filtros (volumen relativo, volatilidad, % verde por tramo), calibración y simulación en `PatternMatcher`; datos en `ChartPatternService`, por `DbAccessGate`.
- Valores vigilados: empresas y símbolos de las listas, que guardan su histórico en `SymbolPricePoints` (`ChartSeriesKind.Symbol`).
- Las señales son simulaciones: no crean operaciones ni movimientos y no cuentan en el patrimonio.

## 2. Idea de partida

Petición del 08/12/2026: descargar los datos de las acciones de una empresa entre dos fechas (precio, volumen y volatilidad de cada momento) para entrenar o consultar a otra IA, por fechas o recortando un tramo del gráfico con su imagen, todo guardado en una carpeta por empresa y captura.

## 3. Funcionalidades candidatas para el módulo

Propuesta del asistente para valorar más adelante; ninguna se mueve ni se renombra sin una feature aprobada (las rutas existentes no cambian):

| Candidata | Origen | Por qué encaja |
|---|---|---|
| Capturas de datos de cotización | SPEC-25-01 | Primera función nueva de la sección (`/datasets`) |
| Patrones del gráfico con señales simuladas | Idea ID-18 | Usa las capturas (imagen y tramo de datos) como materia prima |
| Valoración de empresas y estados contables | Idea ID-16 | Análisis fundamental, distinto del día a día de la cartera |
| Estadísticas de un día o de un tramo (volatilidad, rango, volumen) | SPEC-23-01 (`get_price_stats`) | Las mismas fórmulas, vistas en pantalla |
| Noticias del tramo en cada captura | SPEC-26-01 (RF-8, fase final) | Un recorte guardará `news.csv` con las noticias de la empresa en sus fechas |
| Comparación con índices y listado de marcas | SPEC-05-04 y SPEC-05-05 | Hoy viven en Empresas; podrían tener acceso también desde aquí |
- **Android (11/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md)):** el módulo «Capturas de datos» no está disponible en el móvil (escribiría en una carpeta interna que el usuario no puede abrir).

## 4. Features relacionadas

| Feature | Estado | Documento |
|---|---|---|
| SPEC-25-02 · Patrones del gráfico con señales simuladas | Implementada y compilada (24/12/2026), pendiente de probar a mano | [spec25-02-chart-patterns/spec25-02.md](spec25-02-chart-patterns/spec25-02.md) |
| SPEC-25-01 · Capturas de datos de cotización | Compilada, pendiente de probar a mano; cambio del 24/12/2026 (volumen por tramos, RF-10) implementado y probado en Desarrollo | [spec25-01-price-dataset-export/spec25-01.md](spec25-01-price-dataset-export/spec25-01.md) |
