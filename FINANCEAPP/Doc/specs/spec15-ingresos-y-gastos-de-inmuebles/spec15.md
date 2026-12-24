# SPEC-15 · Ingresos y gastos de inmuebles

| | |
|---|---|
| **Categoría** | 5. Inmobiliario |
| **Identificador** | SPEC-15 |
| **Documento** | `spec15-ingresos-y-gastos-de-inmuebles/spec15.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Operaciones de alquiler, impuestos, reformas y otros con resultado neto.

## 1. Descripción funcional

Permite registrar los ingresos y gastos de cada inmueble y calcula automáticamente el total invertido, los ingresos acumulados y el resultado neto.

## 2. Pantallas y rutas

- Detalle desplegable de cada inmueble en `/inmuebles` (componente `PropertyOperationsList`).

## 3. Reglas de negocio

- **Categorías**: Ingreso y Gasto.
- **Tipos**: Alquiler, Venta, Comunidad, IBI, Hipoteca, Reforma, Seguro y Servicios (agua, luz, gas).
- **Total ingresos** = suma de operaciones de categoría Ingreso; **total gastos** = suma de categoría Gasto.
- **Total invertido** = precio de compra + valor absoluto de los gastos.
- **Resultado neto** = ingresos − gastos.
- Tras cada alta, edición o baja se recalculan los totales del inmueble.
- El **ingreso por alquiler** global suma las operaciones de tipo Alquiler y categoría Ingreso.
- Se pueden filtrar operaciones por categoría, por tipo y por rango de fechas.

## 4. Datos implicados

- `PropertyOperation`: Id, PropertyName, Category, Type, Amount, Date, Description, CreatedAt.
- `Property.TotalInvested`, `TotalIncome`.

## 5. Flujo principal

1. El usuario despliega un inmueble y registra una operación.
2. El servicio guarda la operación dentro de una transacción y recalcula los totales.
3. La tabla y el listado se refrescan.

## 6. Componentes técnicos

- `Properties/PropertyOperationsList.razor`.
- `IPropertyService`: `CreateOperationAsync`, `UpdateOperationAsync`, `DeleteOperationAsync`, `RecalculatePropertyTotalsAsync`, `GetTotalIncomeAsync`, `GetTotalExpensesAsync`, `GetPropertyNetResultAsync`, `GetTotalRentalIncomeAsync`, `GetOperationsByCategoryAsync`, `GetOperationsByTypeAsync`, `GetOperationsByDateRangeAsync`.

## 7. Criterios de aceptación

- [ ] Un gasto incrementa el total invertido y un ingreso incrementa los ingresos.
- [ ] El resultado neto = ingresos − gastos.
- [ ] Borrar una operación recalcula los totales.
- [ ] El ingreso de alquiler global suma solo alquileres.

## 8. Observaciones y limitaciones detectadas

- El recálculo se invoca dentro de transacciones abiertas; el código advierte de que SQLite no admite transacciones anidadas, por lo que no debe abrirse otra dentro.
- Las hipotecas se tratan como gasto completo y no se separa capital de intereses.
# SPEC-15 · Ingresos y gastos de inmuebles

| | |
|---|---|
| **Categoría** | 5. Inmobiliario |
| **Identificador** | SPEC-15 |
| **Documento** | `spec15-ingresos-y-gastos-de-inmuebles/spec15.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Operaciones de alquiler, impuestos, reformas y otros con resultado neto.

## 1. Descripción funcional

Permite registrar los ingresos y gastos de cada inmueble y calcula automáticamente el total invertido, los ingresos acumulados y el resultado neto.

## 2. Pantallas y rutas

- Detalle desplegable de cada inmueble en `/inmuebles` (componente `PropertyOperationsList`).

## 3. Reglas de negocio

- **Categorías**: Ingreso y Gasto.
- **Tipos**: Alquiler, Venta, Comunidad, IBI, Hipoteca, Reforma, Seguro y Servicios (agua, luz, gas).
- **Total ingresos** = suma de operaciones de categoría Ingreso; **total gastos** = suma de categoría Gasto.
- **Total invertido** = precio de compra + valor absoluto de los gastos.
- **Resultado neto** = ingresos − gastos.
- Tras cada alta, edición o baja se recalculan los totales del inmueble.
- El **ingreso por alquiler** global suma las operaciones de tipo Alquiler y categoría Ingreso.
- Se pueden filtrar operaciones por categoría, por tipo y por rango de fechas.

## 4. Datos implicados

- `PropertyOperation`: Id, PropertyName, Category, Type, Amount, Date, Description, CreatedAt.
- `Property.TotalInvested`, `TotalIncome`.

## 5. Flujo principal

1. El usuario despliega un inmueble y registra una operación.
2. El servicio guarda la operación dentro de una transacción y recalcula los totales.
3. La tabla y el listado se refrescan.

## 6. Componentes técnicos

- `Properties/PropertyOperationsList.razor`.
- `IPropertyService`: `CreateOperationAsync`, `UpdateOperationAsync`, `DeleteOperationAsync`, `RecalculatePropertyTotalsAsync`, `GetTotalIncomeAsync`, `GetTotalExpensesAsync`, `GetPropertyNetResultAsync`, `GetTotalRentalIncomeAsync`, `GetOperationsByCategoryAsync`, `GetOperationsByTypeAsync`, `GetOperationsByDateRangeAsync`.

## 7. Criterios de aceptación

- [ ] Un gasto incrementa el total invertido y un ingreso incrementa los ingresos.
- [ ] El resultado neto = ingresos − gastos.
- [ ] Borrar una operación recalcula los totales.
- [ ] El ingreso de alquiler global suma solo alquileres.

## 8. Observaciones y limitaciones detectadas

- El recálculo se invoca dentro de transacciones abiertas; el código advierte de que SQLite no admite transacciones anidadas, por lo que no debe abrirse otra dentro.
- Las hipotecas se tratan como gasto completo y no se separa capital de intereses.
- **Filtros de los movimientos (24/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md), RF-23):** embudo con categoría (Ingreso, Gasto), tipo, Desde/Hasta y texto (sin distinguir mayúsculas ni tildes), con etiquetas × y «N de M movimientos», en el PC y en el móvil (`MovementFilterPanel` + `MovementFilter`). Solo oculta filas: los totales no cambian. Se recuerda por lista mientras la app está abierta (RF-21).

## 9. Features relacionadas

- [SPEC-14-01 · Documentos adjuntos de inmuebles y lectura con IA](../spec14-gestion-de-inmuebles/spec14-01-property-documents/spec14-01.md): botón «Crear gasto» desde un documento adjunto, con el enlace documento-gasto que se limpia al borrar el gasto (estado: implementada, pendiente de compilar y probar a mano).
- [SPEC-17-02 · Informe fiscal anual para la Renta](../spec17-patrimonio-global-y-distribucion/spec17-02-tax-report/spec17-02.md): el informe fiscal clasifica los gastos del año en deducibles (IBI, Comunidad, Seguro, Servicios) y a revisar (Hipoteca, Reforma) y da un rendimiento orientativo del alquiler (estado: plan aprobado, pendiente de implementar después de SPEC-17-01).

> **SPEC-20-03 (08/11/2026):** esta lista tiene botones con símbolo para exportar a `.xlsx` e importar filas nuevas desde Excel. Reglas en [spec20-03.md](../spec20-navegacion-y-patron-de-interfaz/spec20-03-list-excel-exchange/spec20-03.md).
