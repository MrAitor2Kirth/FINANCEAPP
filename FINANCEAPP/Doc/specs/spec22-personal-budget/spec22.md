# SPEC-22 · Presupuesto de ingresos y gastos personales

| | |
|---|---|
| **Categoría** | 3. Banco |
| **Identificador** | SPEC-22 |
| **Documento** | `spec22-personal-budget/spec22.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Presupuestos anuales de ingresos y gastos personales que pueden generar movimientos bancarios. Módulo activable «Presupuestos» con la ruta `/budgets`.

## 1. Datos

Tres tablas sin claves foráneas, creadas por `DatabaseSchemaUpgrader.EnsureBudgetTables`:

- `Budgets`: descripción, año y vigente. Varios por año, uno solo vigente.
- `BudgetLines`: las columnas de la Excel (descripción, precio, periodicidad, generar movimientos, fecha de generación, cuenta, estatus, tipo, categoría, notas), más naturaleza, día, mes, Desde, Hasta y `OriginLineId`.
- `BudgetGeneratedMovements`: registro de los periodos ya generados. Índice único (`SeriesKey`, `PeriodStart`), con `SeriesKey` = `OriginLineId ?? Id` de la línea.

Los literales (naturaleza, periodicidad, fecha de generación, estatus, tipo y categoría) están en `BudgetRules`. Los ajustes están en `AppSettings` (`Budgets.Automatic`, `Budgets.DateFrom`, `Budgets.DateTo`, `Budgets.DefaultAccountName`, `Budgets.LastRun`) y el módulo en `Modules.Budgets.Enabled`.

## 2. Pantallas

- `/budgets` (`Budgets/BudgetsList.razor`): listado con año, vigente y totales en equivalente mensual y anual, líneas y gastos por categoría en un desplegable, última generación y vista previa de «Generar pendientes». Los botones son solo de icono, con su nombre al situarse encima.
- `/budgets/new`, `/budgets/edit/{id}` y `/budgets/copy/{id}` (`Budgets/BudgetForm.razor`): cabecera y líneas sobre copias; cada línea se edita bajo su fila y todo se guarda junto. La copia nace no vigente y solo se crea al guardar.
- `/settings`: tarjeta «Presupuestos de ingresos y gastos» con el módulo, Automático, Fecha desde, Fecha hasta y Cuenta por defecto. Con pendientes, activar Automático pide confirmación; cancelar lo deja apagado y no crea nada.

## 3. Reglas de negocio

- **Vencimientos** (`BudgetSchedule`): Mensual cada mes; Anual una vez en su Mes; Semanal cada lunes del año. Principio = día 1, Final = último día y Fecha concreta = el Día o, si el mes no lo tiene, su último día.
- **Resumen** (`BudgetSummary`): equivalente mensual Mensual = precio, Anual = precio ÷ 12, Semanal = precio × 52 ÷ 12; anual = mensual × 12. Se calcula al leer.
- **Generación** (`BudgetService.GetPendingAsync` y `GenerateAsync`): solo las líneas marcadas del presupuesto vigente de cada año, con vencimiento hasta hoy y dentro de los rangos de Configuración y de la línea. Todos los atrasados se generan, en una única transacción. La cuenta es la de la línea o la de Configuración; si falta, la línea se salta con aviso y sigue pendiente. El concepto es `{Descripción} (presupuesto {Año})`.
- **Sin duplicados**: un periodo cuenta como generado si tiene fila en el registro o si un movimiento anterior de la serie cae dentro de él (la línea cambió de periodicidad). El registro se conserva aunque se edite la línea, se borre el presupuesto o se borre el movimiento.
- **Automático**: corre al abrir la app, antes de las capturas diarias; un fallo no impide arrancar.
- **Movimientos generados**: son movimientos normales, editables y borrables en `/banco`. Sin conversión de divisa.
- **Módulos**: con Presupuestos o Banco desactivados no se genera nada ni se borra ningún dato.
- **Excel** (SPEC-22-02): un fichero de dos hojas (RF-9, 15/11/2026): «presupuestos» con una fila por presupuesto (Id, Año, Descripción) y «lineas» con una fila por línea, enlazada por su columna Presupuesto (Id). Importar solo añade: crea los presupuestos que faltan, no vigentes, y añade a los existentes las líneas que no tienen. Un fichero de una hoja, del formato anterior, pide exportar de nuevo. Una línea se reconoce por Id de ese presupuesto o, si no, por naturaleza, descripción, precio y periodicidad. Un Id de otro presupuesto enlaza la línea nueva como una copia. Importar no crea movimientos; si una línea que genera entra en un presupuesto vigente, la vista previa lo avisa. **En el formulario** de un presupuesto (RF-8, 15/11/2026) hay los mismos botones junto a «Líneas +»: exportan las líneas que se ven (también las no guardadas) y la importación ignora Año y Presupuesto, omite las líneas que ya están en el formulario y añade las nuevas sin guardar, hasta «Guardar».

## 4. Limitaciones

- La generación corre al abrir la app o con el botón: no se dispara si la app sigue abierta al cambiar de día.
- El Excel solo se importa con el formato que exporta la app (dos hojas): para usar otro fichero hay que pasar sus datos a ese formato. Un presupuesto nuevo escrito a mano lleva un número libre en el Id de la hoja «presupuestos», que repiten sus líneas en Presupuesto (Id).
- **Android (11/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md)):** en el móvil los presupuestos con «Automático» no generan al arrancar (cambiarían la copia del PC nada más importarla); solo con el botón «Generar pendientes».

## 5. Features relacionadas

| Feature | Estado | Documentos |
|---|---|---|
| [SPEC-22-02 · Exportar e importar presupuestos en Excel](spec22-02-budget-excel-exchange/spec22-02.md) | Implementada y compilada, servicios probados sobre una copia; cambio RF-8 (Excel en «Editar presupuesto», 15/11/2026) implementado; pendiente de probar a mano en la app | [spec](spec22-02-budget-excel-exchange/spec22-02.md) · [plan](spec22-02-budget-excel-exchange/plan22-02.md) · [tareas](spec22-02-budget-excel-exchange/task22-02.md) |
| [SPEC-22-01 · Presupuesto de ingresos y gastos personales](spec22-01-personal-budget/spec22-01.md) | Implementada y compilada, servicios probados sobre una copia; pendiente de probar a mano en la app | [spec](spec22-01-personal-budget/spec22-01.md) · [plan](spec22-01-personal-budget/plan22-01.md) · [tareas](spec22-01-personal-budget/task22-01.md) |
