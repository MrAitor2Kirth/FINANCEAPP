# SPEC-24 · Política monetaria: bancos centrales, M2 y prima de riesgo

| | |
|---|---|
| **Categoría** | 6. Dashboard y análisis |
| **Identificador** | SPEC-24 |
| **Documento** | `spec24-monetary-policy/spec24.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Contexto macroeconómico monetario dentro de la app: el balance (QE/QT) y el tipo oficial de la Fed, el BCE y el Banco de Japón, la masa monetaria M2 y la prima de riesgo de España, con fichas, gráficos, comparación con tus valores y avisos en Inicio.

## 1. Estado

[SPEC-24-01](spec24-01-monetary-policy-dashboard/spec24-01.md) implementada el 03/12/2026 (falta probar la descarga real con una clave de FRED). Lo que hay:

- **Módulo «Política monetaria»** (`AppModule.MonetaryPolicy`, ruta `/macro`): hub con una tarjeta por zona (EE. UU., zona euro, Japón y España), fase del balance e historial de avisos; ficha por zona `/macro/{zona}` (`MacroZonePage.razor`) con pestañas por indicador, gráfico (`wwwroot/js/macroChart.js`), tramos 1A/5A/10A/Todo, «Mostrar tipo», prima con los dos bonos y comparación con empresas e índices.
- **Fuentes**: FRED (clave gratuita en `SecureStorage`, `IFredApiKeyStore`) para balances, tipos, M2 de EE. UU. y bonos; **BCE** y **Banco de Japón** (sin clave) para el M2 de la zona euro y de Japón, porque en FRED están parados. Catálogo fijo en `MacroIndicatorCatalog`; la serie de cada indicador se puede sustituir en `/settings`.
- **Datos**: tablas `MacroSeriesPoints` (indicador + fecha, único) y `MacroAlerts` (regla + indicador + fecha de la observación, único), con `SystemId` y sin FK. La prima no se guarda: se calcula al leer por mes. Descarga secuencial fuera de la BD, una vez al día desde Inicio o con el botón; cada vez se vuelve a pedir el tramo reciente (13 semanas o 3 meses) para recoger revisiones.
- **Cálculos y avisos** en `MacroRules`: fase con banda de «Estable» (±0,5 % en 13 semanas o 3 meses, configurable), movimiento fuerte (2 %), cambio de tipos (no Japón), cruce de la prima (150 pb) y cambio de signo del M2 interanual. En la primera descarga solo avisa de los últimos 30 días.
- **Comparación**: balances y M2 en base 100; tipos, bonos y prima en un segundo eje con su valor real (`ChartComparison.ComputeLevel`). También en «Comparar con…» del gráfico de cotización, de Diario a Anual (no en Horas).
- **Inicio**: bloque con hasta 5 avisos sin ver y «Visto», o la línea de fases. Comparte el `DbContext` con Inicio y con las listas de seguimiento: los dos pasan por la puerta `DbAccessGate` (Scoped).

## 2. Idea de partida

Idea ID-2 de `FINANCEAPP/Doc/IDEAS.md`: «Tener información sobre los QE (expansión cuantitativa) y las inyecciones monetarias que se hacen a nivel de EE. UU., Europa, Asia y España».

## 3. Reglas permanentes

- Son **datos publicados** por organismos oficiales (a través de FRED, el BCE y el Banco de Japón), con su retraso habitual: no son tiempo real ni noticias.
- Los avisos son **hechos**, nunca recomendaciones de inversión.
- Los indicadores no cuentan en el patrimonio ni en las capturas.
- La clave de FRED se guarda solo en `SecureStorage`: nunca en la base de datos, copias ni registros.

## 4. Features relacionadas

| Feature | Estado | Documento |
|---|---|---|
| SPEC-24-01 · Panel de política monetaria con fichas, comparación y avisos | Implementada (03/12/2026); falta probar la descarga con clave de FRED | [spec24-01-monetary-policy-dashboard/spec24-01.md](spec24-01-monetary-policy-dashboard/spec24-01.md) · [plan](spec24-01-monetary-policy-dashboard/plan24-01.md) · [tareas](spec24-01-monetary-policy-dashboard/task24-01.md) |
