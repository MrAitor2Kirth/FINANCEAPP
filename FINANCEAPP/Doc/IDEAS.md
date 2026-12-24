# Ideas de FINANCEAPP

Documento vivo con las ideas para la aplicación, de la primera ocurrencia a su implementación. Se gestiona con la skill `/idea-app financeapp`. Cuando una idea se implementa, su detalle pasa a una spec en `Doc/specs/` y aquí queda el enlace.

## Índice
| # | Idea | Estado | Fase | Actualizada |
|---|------|--------|------|-------------|
| 1 | [Activar o desactivar módulos desde configuración](#id-1--activar-o-desactivar-módulos-desde-configuración) | finalizada | terminada | 2026-12-24 |
| 2 | [Información de QE e inyecciones monetarias](#id-2--información-de-qe-e-inyecciones-monetarias) | finalizada | terminada | 2026-12-24 |
| 3 | [Exportar listados a Excel](#id-3--exportar-listados-a-excel) | finalizada | terminada | 2026-12-24 |
| 4 | [Nuevas entidades: ETF y fondos no indexados](#id-4--nuevas-entidades-etf-y-fondos-no-indexados) | nueva | idea | 2026-10-25 |
| 5 | [Movimientos diarios de patrimonio con movimientos detalle](#id-5--movimientos-diarios-de-patrimonio-con-movimientos-detalle) | nueva | idea | 2026-10-25 |
| 6 | [Listas de seguimiento en la vista de inicio](#id-6--listas-de-seguimiento-en-la-vista-de-inicio) | finalizada | terminada | 2026-12-24 |
| 7 | [Dibujar líneas y copiar/pegar sobre los gráficos](#id-7--dibujar-líneas-y-copiarpegar-sobre-los-gráficos) | finalizada | terminada | 2026-12-24 |
| 8 | [Requisitos para comercializar la app](#id-8--requisitos-para-comercializar-la-app) | nueva | idea | 2026-12-07 |
| 9 | [App móvil (Android e iOS) y sincronización de datos](#id-9--app-móvil-android-e-ios-y-sincronización-de-datos) | en desarrollo | implementación | 2026-12-24 |
| 10 | [Informe fiscal anual para la Renta](#id-10--informe-fiscal-anual-para-la-renta) | nueva | planificada | 2026-10-25 |
| 11 | [Importación de CSV de brokers](#id-11--importación-de-csv-de-brokers) | nueva | idea | 2026-10-25 |
| 12 | [Mapa interactivo de ayuda dentro de la app](#id-12--mapa-interactivo-de-ayuda-dentro-de-la-app) | nueva | idea | 2026-10-25 |
| 13 | [Gastos recurrentes en el banco](#id-13--gastos-recurrentes-en-el-banco) | finalizada | terminada | 2026-12-24 |
| 14 | [MCP de solo lectura para la IA local](#id-14--mcp-de-solo-lectura-para-la-ia-local) | en desarrollo | diseño | 2026-11-15 |
| 15 | [Idioma y traducciones de la app](#id-15--idioma-y-traducciones-de-la-app) | nueva | idea | 2026-11-15 |
| 16 | [Valoración de empresas y análisis de estados contables](#id-16--valoración-de-empresas-y-análisis-de-estados-contables) | nueva | idea | 2026-11-15 |
| 17 | [Alertas de precio con aviso en Inicio y por correo](#id-17--alertas-de-precio-con-aviso-en-inicio-y-por-correo) | nueva | idea | 2026-12-01 |
| 18 | [Cartera con señales a partir de patrones del gráfico](#id-18--cartera-con-señales-a-partir-de-patrones-del-gráfico) | nueva | diseño | 2026-12-24 |
| 19 | [Ofuscar el código antes de distribuir la app](#id-19--ofuscar-el-código-antes-de-distribuir-la-app) | nueva | idea | 2026-12-11 |

---

## ID-1 · Activar o desactivar módulos desde configuración
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | — | — | 2026-12-24 |

### Descripción
Tener en la configuración (`/settings`) un botón para activar o desactivar módulos de la aplicación.

### Objetivo
Que el usuario pueda ocultar los módulos que no usa y ver solo los que le interesan. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: un control en Configuración para activar o desactivar cada módulo (funcional).
- RQ-2: pendiente de definir qué módulos se pueden desactivar y qué efecto tiene (menú, Inicio, Dashboard, totales).

### Estado actual
Implementada en [SPEC-20-02](specs/spec20-navegacion-y-patron-de-interfaz/spec20-02-module-toggles/spec20-02.md) y probada por el usuario el 24/12/2026: módulos que se activan y desactivan en Configuración, sin borrar datos y fuera del patrimonio al desactivarlos. Finalizada.

### Planificación
- [ ] Definir la lista de módulos y el efecto de desactivarlos

### Preguntas abiertas
- ¿Qué se considera un módulo? ¿Acciones, Fondos, Banco, Activos refugio, Inmuebles, Histórico, Dividendos, Índices…?
- ¿Desactivar un módulo oculta solo el menú, o también lo excluye del Dashboard y del patrimonio total?
- ¿Se conservan los datos del módulo desactivado? (se supone que sí, sin borrar nada)

### Bitácora
- 2026-10-25: idea creada.
- 2026-11-01: pasa a feature SPEC-20-02 (`FINANCEAPP/Doc/specs/spec20-navegacion-y-patron-de-interfaz/spec20-02-module-toggles/`): spec, plan y tareas aprobados, implementada y compilada; pendiente de probar a mano.
- 2026-12-24: probada por el usuario en la app: funciona. Idea finalizada.

---

## ID-2 · Información de QE e inyecciones monetarias
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | 2026-12-02 | — | 2026-12-24 |

### Descripción
Tener información sobre los QE (expansión cuantitativa) y las inyecciones monetarias que se hacen a nivel de EE. UU., Europa, Asia y España, que son los mercados que más afectan al usuario por ahora.

### Objetivo
Contar con contexto macroeconómico monetario dentro de la app para interpretar la evolución de los mercados en los que se invierte. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: cubrir al menos EE. UU., Europa, Asia y España (funcional).
- RQ-2: pendiente de definir qué datos se muestran, de dónde salen y con qué frecuencia se actualizan.

### Estado actual
Implementada en [SPEC-24-01](specs/spec24-monetary-policy/spec24-01-monetary-policy-dashboard/spec24-01.md) y probada por el usuario el 24/12/2026, también la descarga con clave de FRED. China queda fuera. Finalizada.

### Planificación
- [x] Decidir el tipo de información y las fuentes disponibles (SPEC-24-01)
- [x] Implementar SPEC-24-01
- [ ] Probar SPEC-24-01 con una clave de FRED (fase 5 de `task24-01.md`)

### Preguntas abiertas
- ¿Series numéricas (balance de bancos centrales, M2, tipos de interés), gráficos, o resumen/noticias?
- ¿Fuente de datos? Hay que comprobar que sea gratuita y accesible desde la app.
- ¿Dónde se ve: página propia, Dashboard o junto al gráfico de cotización?
- ¿Se superpone con el gráfico de los activos para comparar?
- ¿«Asia» qué incluye? (Japón, China, otros)

### Bitácora
- 2026-10-25: idea creada.
- 2026-12-02: análisis del enfoque; se añaden Japón, M2 y la prima de riesgo de España.
- 2026-12-03: preguntas abiertas resueltas en SPEC-24-01 (spec, revisión QA y plan aprobado).
- 2026-12-03: SPEC-24-01 implementada; el M2 de la zona euro y de Japón sale del BCE y del Banco de Japón porque en FRED está parado.
- 2026-12-24: probada por el usuario con su clave de FRED: la descarga funciona. Idea finalizada.

---

## ID-3 · Exportar listados a Excel
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | — | — | 2026-12-24 |

### Descripción
Tener la posibilidad de exportar a Excel ciertos listados.

### Objetivo
Poder sacar datos de la app a una hoja de cálculo para analizarlos o archivarlos fuera. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: exportar a Excel (funcional).
- RQ-2: pendiente de definir qué listados («ciertos listados») y qué columnas.

### Estado actual
Implementada en [SPEC-20-03](specs/spec20-navegacion-y-patron-de-interfaz/spec20-03-list-excel-exchange/spec20-03.md) (exportar e importar listas en `.xlsx` propio, sin paquetes) y probada por el usuario el 24/12/2026. Finalizada.

### Planificación
- [ ] Elegir los listados a exportar

### Preguntas abiertas
- ¿Qué listados? (empresas, operaciones, histórico de ventas, movimientos bancarios, dividendos, capturas…)
- ¿Exporta lo que se ve con los filtros aplicados, o todo?
- ¿Formato `.xlsx` real o basta CSV? `.xlsx` obliga a añadir una librería NuGet (el proyecto pide confirmar antes de añadir paquetes).
- ¿Dónde se guarda el fichero en escritorio y, a futuro, en móvil?

### Bitácora
- 2026-10-25: idea creada.
- 2026-12-24: probada por el usuario en la app: funciona. Idea finalizada.

---

## ID-4 · Nuevas entidades: ETF y fondos no indexados
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-10-25 | — | — | — |

### Descripción
Crear una nueva entidad de ETF y otra de fondos que no sean indexados.

### Objetivo
Representar por separado los ETF y los fondos no indexados, en lugar de mezclarlos con las acciones y con los fondos actuales. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: entidad y gestión propia para ETF (funcional).
- RQ-2: entidad y gestión propia para fondos no indexados (funcional).
- RQ-3: pendiente de definir su efecto en el Dashboard y en el patrimonio total.

### Estado actual
Solo está la idea enunciada. Falta aclarar cómo encaja con lo que ya existe (empresas con precio en vivo y fondos con historial de valores).

### Planificación
- [ ] Aclarar el modelo y qué se reutiliza de Acciones y de Fondos

### Preguntas abiertas
- ¿Los ETF cotizan en bolsa con precio en vivo y gráfico, como las acciones? Si es así, ¿se reutiliza el flujo de empresas?
- ¿Los fondos no indexados son lo que hoy se registra como «Fondos», y los indexados pasarían a la entidad nueva de ETF/indexados, o se mantienen los dos tipos?
- ¿Qué operaciones tienen cada una (compra, venta, dividendos, aportación, reembolso)?
- Requerirá tablas nuevas: esquema vía `DatabaseSchemaUpgrader`, nombres en inglés, y preguntar antes de cambiar el esquema.

### Bitácora
- 2026-10-25: idea creada.

---

## ID-5 · Movimientos diarios de patrimonio con movimientos detalle
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-10-25 | — | — | — |

### Descripción
Revisar la forma en la que se hacen las capturas de patrimonio y ver si sería posible crear **movimientos diarios** con esos mismos campos. Cada uno de estos movimientos tendría **movimientos detalle** que alteran los campos según filtros que el usuario ya tiene en las listas: compras del periodo, compras al cierre (cartera al cierre), incluir ventas y cartera actual.

### Objetivo
Pasar de capturas mensuales a una serie diaria del patrimonio, explicable mediante movimientos de detalle que muestren qué ha cambiado cada día y por qué. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: movimientos diarios con los mismos campos que las capturas actuales (funcional).
- RQ-2: cada movimiento diario tiene movimientos detalle que alteran esos campos (funcional).
- RQ-3: los detalles se basan en los filtros existentes de las listas: compras del periodo, cartera al cierre, incluir ventas, cartera actual (funcional).
- RQ-4: pendiente de definir si esto sustituye o complementa a las capturas actuales.

### Estado actual
Solo está la idea enunciada, y el propio usuario la plantea como «ver si sería posible». Hay que analizar la viabilidad antes de definir requisitos.

### Planificación
- [ ] Analizar cómo funcionan hoy las capturas y los filtros por periodo, y si pueden reutilizarse
- [ ] Decidir si se pueden reconstruir los días pasados o solo se registra desde ahora

### Diseño
Contexto actual relevante: las capturas (`WealthSnapshots`, SPEC-17-01) son una por año y mes, una foto que no se recalcula nunca, y solo permiten el mes en curso o el anterior. Los filtros por periodo (SPEC-01-09) ya calculan «Compras del periodo» y «Cartera al cierre» con operaciones, precios de cierre y tipos de cambio históricos. Habrá que decidir cómo se combina con el principio de que las capturas son fotos.

### Preguntas abiertas
- ¿«Movimiento diario» = una captura por día, o el cambio de patrimonio de un día a otro?
- ¿Los movimientos detalle son por operación (cada compra, venta, dividendo) o por filtro (periodo, cierre, ventas, cartera actual)?
- ¿Se pueden reconstruir días pasados a partir de las operaciones y los precios históricos, o solo hacia delante?
- ¿Se calcula al leer, a diferencia de las capturas actuales que son foto fija, o se guarda cada día?
- ¿Cuánto crece la BD con un registro diario?
- ¿Qué pasa con el banco, fondos, refugio e inmuebles (valores sin cotización diaria)?

### Bitácora
- 2026-10-25: idea creada.

---

## ID-6 · Listas de seguimiento en la vista de inicio
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | 2026-12-01 | — | 2026-12-24 |

### Descripción
Poder crear listas de seguimiento de ciertos valores y que se mostraran en la vista de inicio.

### Objetivo
Seguir de un vistazo los valores que interesan al usuario, aunque no los tenga en cartera. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: crear listas de seguimiento con valores (funcional).
- RQ-2: mostrarlas en la vista de inicio (funcional).
- RQ-3: pendiente de definir qué datos se muestran de cada valor.

### Estado actual
Implementada en [SPEC-01-13](specs/spec01-gestion-de-empresas/spec01-13-watchlists/spec01-13.md) y probada por el usuario el 24/12/2026. Finalizada.

### Planificación
- [x] Definir el modelo de lista y qué se muestra en Inicio (SPEC-01-13)
- [x] Implementar SPEC-01-13
- [ ] Probarla a mano (fase 5 de `task01-13.md`)

### Preguntas abiertas
- ¿Un valor seguido es una empresa del catálogo de mercado, un ticker libre, un índice o un fondo?
- ¿Cuántas listas, con nombre propio? ¿Un valor puede estar en varias?
- ¿Qué se muestra: precio en vivo, variación del día, mini gráfico, alertas de precio?
- ¿Se relaciona con las empresas que ya existen sin inversión?

### Bitácora
- 2026-10-25: idea creada.
- 2026-12-01: preguntas abiertas resueltas en SPEC-01-13 (spec, revisión QA y plan aprobado).
- 2026-12-01: implementada y probada en la app de Desarrollo.
- 2026-12-24: probada por el usuario en la app: funciona. Idea finalizada.

---

## ID-7 · Dibujar líneas y copiar/pegar sobre los gráficos
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | 2026-11-15 | — | 2026-12-24 |

### Descripción
Poder dibujar líneas y hacer copiar y pegar de esas líneas sobre los gráficos de la app.

### Objetivo
Que el usuario pueda trazar líneas propias (p. ej. soportes, resistencias, tendencias) sobre los gráficos y reutilizarlas copiándolas y pegándolas, sin tener que dibujarlas de nuevo. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: dibujar líneas sobre los gráficos (funcional).
- RQ-2: copiar y pegar esas líneas (funcional).
- RQ-3: pendiente de definir en qué gráficos (cotización, evolución del patrimonio, otros) y si las líneas se guardan.

### Estado actual
Implementada como cambio de [SPEC-05-03](specs/spec05-grafico-de-cotizacion/spec05-03-chart-volume-and-marks/spec05-03.md) y probada por el usuario en el PC el 24/12/2026. En el móvil no se dibuja (SPEC-27-01). Los indicadores calculados (medias móviles, RSI, Bollinger) quedan para otra idea. Finalizada.

### Planificación
- [x] Definir gráficos afectados, tipos de línea y si se guardan (15/11/2026)
- [x] Spec, plan y tareas en SPEC-05-03 (15/11/2026)
- [x] Implementar y compilar (15/11/2026)
- [ ] Probar en la app (fase C5 de `task05-03.md`)

### Preguntas abiertas
- ¿En qué gráficos? Cotización (`companyChart.js`), evolución del patrimonio (`wealthChart.js`), comparación con índices…
- ¿Qué tipos de línea: libre, horizontal, vertical, tendencia entre dos puntos?
- ¿Copiar y pegar entre empresas/gráficos distintos, o dentro del mismo gráfico? ¿Se pega en la misma posición (fecha y precio) o desplazada?
- ¿Las líneas se guardan en la BD (como las marcas, `ChartMarks`) o solo viven mientras el gráfico está abierto?
- ¿Se pueden editar, mover, borrar, cambiar color y grosor?
- Con el eje por sesiones (SPEC-05-03), las líneas deberán traducirse entre fechas e índices.
- ¿Se solapa con las marcas existentes del gráfico?

### Bitácora
- 2026-10-25: idea creada.
- 2026-11-15: cerradas las preguntas abiertas con el usuario (D15 a D28 de SPEC-05-03), implementada y compilada como cambio de SPEC-05-03.
- 2026-12-24: probada por el usuario en el PC: funciona. Idea finalizada.

---
## ID-8 · Requisitos para comercializar la app
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-07 | — | — | — |

### Descripción
Si la app se transformase en una app de venta al público, lo que haría falta construir o cambiar, según el usuario: informe fiscal, importación de CSV, copias de seguridad y exportar/importar la BD, fuente de datos con licencia, móvil, pruebas automáticas y claves reales.

### Objetivo
Tener la lista de requisitos técnicos y de producto para que FINANCEAPP pudiera venderse a otros inversores, y poder priorizarlos. Cómo se sabrá que está logrado: pendiente de definir (primero habría que validar que hay quien pague).

### Requerimientos
- RQ-1: **informe fiscal** para inversores españoles (funcional). Detalle en la idea ID-10 (feature SPEC-17-02 ya diseñada, sin implementar).
- RQ-2: **importación de CSV** de brokers habituales para no teclear operaciones a mano (funcional). Detalle en la idea ID-11.
- RQ-3: **copias de seguridad y exportar/importar la BD**, fáciles para el usuario final (funcional).
- RQ-4: **fuente de datos de mercado con licencia**, en lugar del endpoint no oficial de Yahoo Finance (restricción).
- RQ-5: **versión móvil** (funcional); hoy el destino principal es Windows. Detalle y opciones de sincronización en la idea ID-9.
- RQ-6: **pruebas automáticas** de los cálculos de dinero (no funcional); hoy no hay proyecto de pruebas.
- RQ-7: **claves reales** entre entidades y operaciones, hoy enlazadas por nombre (no funcional; ver Preguntas abiertas).

### Estado actual
Solo está la lista de requisitos. Falta decidir si se quiere comercializar y validarlo antes de construir nada. Lo único con feature ya diseñada es el informe fiscal.

### Planificación
- [ ] Validar el interés antes de construir: página sencilla que explique informe fiscal y privacidad local, y hablar con 10–20 inversores particulares
- [ ] Decidir público, precio y modelo (licencia única o suscripción)
- [ ] Ordenar los requisitos por prioridad y por dependencia

### Diseño
Análisis de viabilidad (25/10/2026, opinión del asistente, sin datos de mercado):
- **Valor diferencial**: patrimonio global (acciones, fondos, banco, refugio e inmuebles), datos solo en el equipo del usuario, ventas FIFO con histórico, multidivisa con tipo guardado, calendario de dividendos y, cuando exista, el informe fiscal.
- **Competencia**: Portfolio Performance es gratuito y completo; Finary, Getquin, Sharesight y Delta cubren el resto. Eso limita el precio.
- **Público posible**: inversores particulares hispanohablantes que quieren privacidad y control del cálculo fiscal. Nicho pequeño pero con disposición a pagar.
- **Precio orientativo**: licencia única de 30–60 € o suscripción de 3–8 € al mes.
- **Funciones ya en la lista de ideas** (Excel, ETF, listas de seguimiento) son habituales en la competencia: no diferencian.
- **Aspectos legales**: aviso de que no es asesoramiento financiero y, si hubiera nube, RGPD.

Valoración del 07/12/2026 sobre si los patrones del gráfico (ID-18) dan valor para vender (opinión del asistente, sin datos de mercado):
- **Hoy no es un argumento potente:** es una promesa sin demostrar. Solo lo sería si las señales funcionan de forma comprobable, tras meses de simulación; además es lo que más problemas legales y costes trae.
- **Variante mejor para vender:** ofrecer la herramienta, no las señales propias. Cada usuario guarda sus patrones, la app los detecta y enseña cómo habrían ido. No se recomienda qué comprar y no depende de que el criterio del autor acierte. En principio, mucho menos expuesta a la regulación (por confirmar con un abogado); sigue haciendo falta un proveedor de datos con licencia.
- **Competencia en gráficos:** plataformas asentadas como TradingView ya tienen alertas y reconocimiento de patrones: no conviene venderla como app de señales.
- **Punto fuerte:** todo el patrimonio en un sitio y los datos en el equipo del usuario, sin servidor (ya hecho).
- **Por dónde empezar para vender:** importación del bróker (ID-11) e informe fiscal (ID-10), que ahorran trabajo real y se explican en una frase. Los patrones, primero para uso propio y, si funcionan, como extra.
- **Antes de invertir meses:** enseñar la app a 5–10 inversores y preguntarles por qué pagarían.

### Preguntas abiertas
- ¿«Claves reales» significa claves foráneas en lugar de enlazar por nombre (`CompanyName`, `FundName`…)? Se supone que sí. Cambiarlo exige preguntar antes y migrar con `DatabaseSchemaUpgrader`.
- ¿Qué brokers importar primero (DEGIRO, Interactive Brokers, MyInvestor, Trade Republic…)?
- ¿Qué proveedor de datos con licencia y a qué coste por usuario?
- ¿Solo Windows y Android, o también iOS/Mac (obliga a compilar en macOS)?
- ¿Sincronización entre dispositivos o solo exportar/importar?
- ¿Cuántos clientes se necesitan para que compense el coste de datos y de soporte?
- ¿Se quiere realmente vender, o es solo un ejercicio para decidir qué mejorar?

### Bitácora
- 2026-10-25: idea creada a partir de una valoración de viabilidad comercial de la app.
- 2026-10-25: el móvil y la sincronización pasan a su propia idea (ID-9), porque son útiles aunque no se comercialice.
- 2026-10-25: el informe fiscal (ID-10) y la importación de CSV (ID-11) pasan a ideas propias; aquí quedan como requisitos que apuntan a ellas.
- 2026-12-07: añadida la valoración sobre el valor comercial de los patrones del gráfico (ID-18) y el orden recomendado para vender.

---

## ID-9 · App móvil (Android e iOS) y sincronización de datos
**Estado:** en desarrollo · **Fase:** implementación

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-12-24 | 2026-12-11 | — | — |

### Descripción
Llevar la app a Android e iOS, además de escritorio. Es un plan que ya figuraba en el proyecto (los destinos están configurados en el `.csproj`). Al comentar la viabilidad comercial (ID-8) surgió el problema de cómo comparten datos el PC y el móvil sin perder la privacidad de tener los datos solo en el equipo del usuario.

### Objetivo
Poder consultar y gestionar el patrimonio desde el móvil con los mismos datos que en el PC, sin subirlos a un servidor ajeno. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: la app compila y funciona en Android (funcional).
- RQ-2: la app compila y funciona en iOS (funcional; solo se puede compilar desde un Mac).
- RQ-3: los datos del móvil y del PC coinciden, con un método de sincronización o de traspaso (funcional; ver Diseño).
- RQ-4: gráficos e iconos funcionan sin conexión, en local y con versión fija (funcional; hoy van por CDN).
- RQ-5: tablas y pantallas adaptadas a pantalla pequeña (funcional).
- RQ-6: mantener la privacidad: los datos no pasan por un servidor del proyecto (restricción).

### Estado actual
**En implementación:** la primera fase, [SPEC-27-01](specs/spec27-mobile-app/spec27-01-android-consultation/spec27-01.md), está probada por el usuario en el móvil el 24/12/2026: copia cifrada en los dos sentidos (el PC también importa desde el 13/12/2026, RF-16), vistas compactas y navegación del móvil. **Pendiente:** los gráficos se ven peor en el móvil que en el PC (por concretar con capturas). Quedan para fases siguientes la sincronización automática y iOS (RQ-2).

### Planificación
- [ ] Elegir el método de sincronización entre dispositivos
- [ ] Preparar la app para móvil: ApexCharts e iconos en local, tablas para pantalla pequeña, fuentes `.woff2` en `wwwroot/fonts` (ya anotado en `MEMORY.md`)
- [ ] Compilar y probar primero en Android (no necesita Mac)
- [ ] Preparar el entorno para iOS (Mac y cuenta de desarrollador de Apple)

### Diseño
Opciones de sincronización, de menos a más esfuerzo (25/10/2026, opinión del asistente):
1. **Exportar/importar la BD a mano:** se copia un fichero entre dispositivos. Es lo más simple y mantiene la privacidad, pero obliga a recordar traspasar y a no editar en los dos sitios a la vez. Encaja con la idea de copias y exportar/importar de ID-8.
2. **Fichero en la nube del propio usuario** (OneDrive, iCloud, Google Drive), cifrado: cómodo y sigue sin pasar por un servidor del proyecto. Hay que resolver conflictos si se edita en los dos lados.
3. **Servidor propio con sincronización:** es lo más cómodo, pero rompe la ventaja de privacidad y añade coste y obligaciones (RGPD, seguridad, soporte). No recomendado salvo que se comercialice con ese modelo.
4. **Móvil de solo lectura:** el PC es la fuente de datos y el móvil muestra una copia exportada. Reduce el problema de conflictos y puede ser un primer paso útil.

Limitaciones de las plataformas: iOS exige un Mac para compilar y cuenta de desarrollador de Apple de pago anual; Android tiene una tarifa única de publicación en Google Play.

### Preguntas abiertas
- ¿Android e iOS a la vez o primero Android?
- ¿Se necesita editar desde el móvil o basta con consultar?
- ¿Qué método de sincronización se prefiere (1 a 4)?
- ¿Se dispone de un Mac para iOS?
- ¿Se publicará en las tiendas o solo se instalará para uso propio?
- ¿Cómo se guarda la clave de API de IA en móvil (`SecureStorage`)?

### Bitácora
- 2026-10-25: idea creada a raíz de la valoración comercial (ID-8).
- 2026-12-24: APK nuevo probado por el usuario en el móvil: todo bien salvo los gráficos, que pierden calidad. Pendiente de revisar.

---

## ID-10 · Informe fiscal anual para la Renta
**Estado:** nueva · **Fase:** planificada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-10-25 | — | — | — |

### Descripción
Informe por año natural con lo que hay que llevar a la declaración de la Renta en España: ganancias y pérdidas por ventas, dividendos e intereses con sus retenciones, rendimientos de alquiler y avisos fiscales. Salió como el mejor diferencial para una versión comercial (ver ID-8): las apps grandes no resuelven bien el caso español.

### Objetivo
Que el usuario pueda copiar sus cifras en Renta Web sin reunirlas a mano. Es orientativo: no calcula la cuota ni sustituye los datos fiscales de la AEAT ni los certificados de bancos y brókers.

### Requerimientos
- RQ-1: los requisitos funcionales completos están en la feature ya diseñada `specs/spec17-patrimonio-global-y-distribucion/spec17-02-tax-report/` (spec, plan y tareas). No se duplican aquí.
- RQ-2: pendiente de decidir cómo se amplía para otros usuarios (otros brokers, otras divisas, otras situaciones) si se comercializa.

### Estado actual
La feature SPEC-17-02 tiene el plan aprobado y está pendiente de implementar, después de SPEC-17-01. Las tareas están sin marcar.

### Planificación
- [ ] Implementar SPEC-17-02 según su `task17-02.md`
- [ ] Revisar con casos reales de otras personas antes de ofrecerlo a terceros
- [ ] Decidir si se añade el cálculo de la cuota o se mantiene orientativo

### Implementación
Feature en `FINANCEAPP/Doc/specs/spec17-patrimonio-global-y-distribucion/spec17-02-tax-report/` (spec17-02.md, plan17-02.md, task17-02.md). Ruta prevista `/history/tax-report`.

### Preguntas abiertas
- ¿Hay que validar las reglas fiscales con un asesor antes de ofrecerlo a otros usuarios?
- ¿Cómo se mantendrá al día con los cambios de la normativa cada ejercicio?
- ¿Qué pasa con ventas anteriores a SPEC-02-01, que no tienen histórico?
- ¿Cubrirá más casos (criptomonedas, ETF, modelo 720 por activos en el extranjero)?

### Bitácora
- 2026-10-25: idea creada al separarla de ID-8; la feature ya estaba diseñada.

---

## ID-11 · Importación de CSV de brokers
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-10-25 | — | — | — |

### Descripción
Poder importar a la app las operaciones desde los ficheros CSV de los brokers habituales, para no teclearlas a mano. Salió como requisito necesario para una versión comercial (ver ID-8): casi nadie teclea cientos de operaciones.

### Objetivo
Que un usuario nuevo pueda cargar su historial de operaciones desde su broker en pocos pasos y con control sobre lo que se importa. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: importar operaciones desde CSV de brokers (funcional).
- RQ-2: pendiente de definir qué brokers y qué tipos de operación (Compra, Venta, Dividendo, Traspaso).
- RQ-3: las importaciones deben respetar las reglas de la app: ventas con `RegisterSaleAsync` (FIFO), recálculo de totales, tipo de cambio, movimientos bancarios (restricción).

### Estado actual
Solo está la idea enunciada. Falta decidir los brokers, el flujo de importación y cómo evitar duplicados.

### Planificación
- [ ] Elegir los primeros brokers con ficheros de ejemplo reales
- [ ] Definir el flujo: elegir fichero, ver una vista previa, confirmar, importar

### Preguntas abiertas
- ¿Qué brokers primero (DEGIRO, Interactive Brokers, MyInvestor, Trade Republic…)?
- ¿Cómo se evitan duplicados si se importa dos veces el mismo fichero?
- ¿Cómo se asocia cada fila a una empresa existente (hoy se enlaza por nombre) y qué pasa si no existe?
- ¿Se crean los movimientos bancarios al importar compras y dividendos (SPEC-02-06)?
- ¿Cómo se importan las ventas respetando FIFO y las compras abiertas?
- ¿Cada broker lleva su propio formato (columnas, idioma, decimales, divisas)? ¿Un lector por broker?
- ¿Se necesita ejemplo real de cada broker? El usuario tendría que aportar ficheros sin datos sensibles.
- ¿Relación con la exportación a Excel (ID-3)?

### Bitácora
- 2026-10-25: idea creada al separarla de ID-8.

---

## ID-12 · Mapa interactivo de ayuda dentro de la app
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-10-25 | 2026-10-25 | — | — | — |

### Descripción
Un mapa interactivo dentro de la app para que el usuario sepa cómo hacer las cosas. Se generaría con un aspecto parecido al de la skill `/app-map`, pero se quedaría dentro de la app: no habría que volver a generarlo y funcionaría como una guía interactiva moderna.

### Objetivo
Que un usuario, sobre todo uno nuevo, descubra por sí mismo qué puede hacer la app y cómo hacerlo (dar de alta una empresa, registrar una venta, ver el informe fiscal…), sin leer la documentación. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: un mapa o guía interactiva accesible desde la app (funcional).
- RQ-2: forma parte de la app, no se regenera cada vez que se usa (restricción).
- RQ-3: pendiente de definir su contenido, su navegación y cómo se mantiene al día cuando cambia la app.

### Estado actual
Decididos el enfoque (tareas y módulos, cada nodo lleva a la pantalla real) y el ciclo de vida (un mapa definitivo que se amplía en cada versión). Falta elegir cómo se alimenta su contenido y cómo se evita que quede desactualizado cuando cambia una pantalla ya existente.

### Planificación
- [ ] Elegir cómo se alimenta su contenido (fichero de datos a mano o generado en la compilación)
- [ ] Definir cómo se detecta que un nodo apunta a una pantalla que ya no existe
- [ ] Incluir en el flujo de cada feature un paso «actualizar el mapa»
- [ ] Nodo «Ver el histórico del patrimonio» (`/history/wealth`): el desplegable de cada captura enseña también los datos del día en que se tomó (lo vendido, dividendos y rentabilidades; SPEC-17-01, RF-13)
- [ ] Nodos «Exportar los datos de una empresa para una IA» (`/datasets`) y «Recortar un tramo del gráfico» (tijeras de la barra de dibujo del gráfico de cotización) (SPEC-25-01)
- [ ] Nodos «Guardar un patrón del gráfico» (`/datasets` o el aviso de «Recorte guardado» → «Usar como patrón»), «Calibrar un patrón» y «Ver las señales y cómo habrían ido» (`/patterns`) (SPEC-25-02)
- [ ] Nodo «Llevar mis datos al móvil» (`/settings`, «Copia para el móvil»; SPEC-27-01): exportar en el PC con contraseña, pasar el fichero e importarlo en el móvil
- [ ] Nodos «Filtrar los movimientos de una cuenta» (`/banco`, y lo mismo en `/fondos`, `/activos-refugio` e `/inmuebles`: embudo al desplegar la fila) y «Volver a la pantalla anterior» (flecha arriba a la izquierda o Alt+←) (SPEC-27-01, RF-18 y RF-23)
- [ ] Nodo «Saber en qué entorno estoy» (SPEC-19-02): en Visual Studio, franja naranja «DESARROLLO · datos de prueba» con la ruta de la base; el acceso directo es Producción (`/settings`)

### Diseño
Observaciones (25/10/2026, opinión del asistente): la skill `/app-map` dibuja el código para un desarrollador (ficheros, dependencias, reglas internas). Un usuario final no necesita eso: necesita saber «cómo hago X». Por eso convendría que el mapa se organizara por **tareas y módulos de la app** y no por ficheros, y que cada nodo llevara a la pantalla real. Opciones de contenido, de menos a más esfuerzo de mantenimiento:
1. Contenido escrito a mano en un fichero de datos (lista de tareas, textos, rutas): sencillo y controlable, pero se desactualiza si no se revisa.
2. Contenido generado en la compilación a partir de las specs y las rutas: se mantiene mejor, pero exige una herramienta de generación.
3. Guía paso a paso sobre la pantalla real (recorridos con resaltado de botones) además del mapa.

### Preguntas abiertas
- ¿Cómo se mantiene al día cuando cambia una pantalla que ya estaba en el mapa? Ampliarlo con funciones nuevas no basta: un cambio en lo existente también obliga a revisarlo.
- ¿Debe funcionar sin conexión (hoy los gráficos y los iconos van por CDN)?
- ¿Se enlaza cada nodo con la pantalla real, o con un recorrido guiado?
- ¿Con buscador tipo «¿cómo hago…?»?
- ¿Encaja con el activador de módulos (ID-1): oculta lo que está desactivado?
- ¿Es útil solo para usuarios nuevos o también para ti?

### Decisiones tomadas
- El mapa se organiza por tareas y módulos, y cada nodo lleva a la pantalla real — es lo natural para un usuario final, que busca «cómo hago X» y no la estructura del código.
- Se crea un mapa definitivo y se amplía en cada versión nueva, sin regenerarlo — así el esfuerzo se reparte con cada función en vez de rehacerlo entero. Condición: cuando una versión cambie una pantalla que ya estaba en el mapa, también hay que corregir su nodo.
- No se implementa ahora, solo se prepara: cada pantalla nueva debe poder describirse como una tarea del usuario con su ruta, y cada feature nueva lleva un paso «Mapa de ayuda» en su `taskNN-MM.md` — así, cuando llegue el momento, el mapa sale casi de las propias specs. Mientras no exista, el paso es anotar la tarea y su ruta aquí.

#### Tareas anotadas para el mapa
- Ver el informe fiscal — `/history/tax-report` (SPEC-17-02).
- Ver de dónde sale la rentabilidad de una empresa — `/companies`, flecha de la fila (SPEC-01-12).
- Seguir valores en listas y ver su precio en Inicio — `/watchlists` y bloque «Listas de seguimiento» de `/` (SPEC-01-13).
- Ver la política monetaria de los bancos centrales y sus avisos — `/macro`, `/macro/{zona}` y bloque «Política monetaria» de `/` (SPEC-24-01).
- Configurar la clave de FRED — `/settings`, tarjeta «Política monetaria» (SPEC-24-01).
- Ver las operaciones de una empresa — `/operations?company=<nombre>` (SPEC-01-12).
- Exportar la cartera para la IA local — `/history`, «Exportar para IA» (SPEC-17-03).
- Exportar una lista a Excel — botón con símbolo en cada lista (SPEC-20-03).
- Importar filas nuevas desde Excel — botón con símbolo junto al de exportar (SPEC-20-03).
- Configurar los botones y la carpeta de Excel — `/settings`, «Excel» (SPEC-20-04).
- Ajustar la IA local y las alertas — `/settings`, «IA local» (SPEC-17-03).
- Ver todas las marcas del gráfico — `/marks` (SPEC-05-05).
- Dibujar una línea de soporte, resistencia o tendencia sobre el gráfico — `/companies` → «Ver gráfico de cotización» → icono de lápiz (SPEC-05-03, cambio 15/11/2026).
- Vigilar valores, ver dividendos, marcas e índices — menú «Seguimiento» (en el móvil, `/tracking` con pestañas) (SPEC-27-01, cambio 12/12/2026).
- Ver las empresas vendidas del todo — `/companies` → «Históricas» (SPEC-01, cambio 12/12/2026).
- Ver cuánto he ganado en un periodo — `/operations` → Resumen → embudo → periodo (SPEC-27-01, cambio 12/12/2026).
- Traer al PC los cambios hechos en el móvil — `/settings` → pestaña Móvil → «Importar una copia» (SPEC-27-01, cambio 13/12/2026).
- Ver el volumen comprador y vendedor de un tramo — gráfico de cotización → tijeras → recortar y mover los cortes (SPEC-25-01, cambio 24/12/2026).
- Revisar cómo se verá la app en el móvil — app de Desarrollo → franja naranja → «Ver como móvil» (herramienta de Desarrollo, no es tarea del usuario final).
- Copiar una línea a otra empresa — barra de dibujo, iconos Copiar y Pegar o Ctrl+C / Ctrl+V (SPEC-05-03).
- Deshacer un cambio en los dibujos — Ctrl+Z o icono Deshacer de la barra de dibujo (SPEC-05-03).
- Ver el gráfico a pantalla completa — icono de expandir del gráfico de cotización, o al abrir la barra de dibujo (SPEC-05-03, RF-21).
- Borrar todos los dibujos de una empresa — icono de papelera de la barra de dibujo (SPEC-05-03, RF-22).
- Medir la rentabilidad entre dos puntos del gráfico — icono de regla de la barra de dibujo, arrastrar de un punto a otro (SPEC-05-03, RF-23).
- Dibujar un rango de dos líneas paralelas y ensancharlo — interruptor «Rango» de la barra de dibujo y luego la línea; tirador cuadrado de la paralela; copiar y pegar para duplicarlo (SPEC-05-03, RF-26).
- Estirar la escala de precios para ver las líneas — arrastrar las cifras del eje de precios; doble clic para volver a la automática (SPEC-05-03, RF-27).
- Dar más espacio al volumen o al precio — arrastrar el separador entre los dos gráficos (SPEC-05-03, RF-28).
- Preparar el presupuesto del año — `/budgets` (SPEC-22-01).
- Generar movimientos del presupuesto — `/budgets`, botón del rayo (SPEC-22-01).
- Exportar o importar presupuestos en Excel — `/budgets`, botones con símbolo (SPEC-22-02).
- Exportar o importar las líneas de un presupuesto — `/budgets/{id}`, botones junto a «Líneas +» (SPEC-22-02, RF-8).
- Reasignar registros sin enlazar — `/settings`, «Registros sin enlazar» (SPEC-19-01).
- Ver las noticias del día — `/news` (SPEC-26-01).
- Ver las noticias de una empresa — `/news?company=<id>`, botón «Noticias» de la fila de `/companies` o de una lista de seguimiento (SPEC-26-01).
- Seguir una empresa desde las noticias — `/news`, botón del ojo en «Fuera de tu cartera» o en «Nombres que se repiten» (SPEC-26-01).
- Puntuar las noticias con IA — `/news`, botón de estrellas, tras activar «Puntuar noticias con IA» en `/settings` (SPEC-26-01).

### Bitácora
- 2026-10-25: idea creada.
- 2026-10-25: decidido el enfoque por tareas y que el mapa sea definitivo y se amplíe por versiones.
- 2026-10-25: decidido no implementarla todavía (las pantallas aún cambian; antes, probar a mano, informe fiscal, importación y móvil) y mantener un criterio de diseño y un paso «Mapa de ayuda» en las tareas de las features nuevas (regla en `AGENTS.md`, paso T4.6 en `task17-02.md`).
- 2026-11-01: tarea para el mapa: «Activar o desactivar módulos» (ruta `/settings`, tarjeta «Módulos»; SPEC-20-02).

---

## ID-13 · Gastos recurrentes en el banco
**Estado:** finalizada · **Fase:** terminada

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-11-08 | 2026-12-24 | — | — | 2026-12-24 |

### Descripción
Palabras del usuario: «tenía algo referente a gastos recurrentes, yo tengo una lista de gastos para los que quiero que anualmente o mensualmente se me crean las líneas de gasto bancarios».

Es decir: el usuario mantiene una lista de gastos fijos y quiere que la app cree por sí misma, cada mes o cada año según el gasto, la línea de «Gasto» correspondiente en el banco, sin tener que escribirla a mano cada vez. (Al buscarla no se encontró ninguna idea ni spec previa sobre gastos recurrentes: es una idea nueva.)

### Objetivo
Que los gastos fijos (mensuales o anuales) aparezcan en las cuentas bancarias en su fecha sin trabajo manual. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: una lista de gastos recurrentes que el usuario puede dar de alta, editar y borrar (funcional).
- RQ-2: cada gasto tiene una periodicidad mensual o anual (funcional).
- RQ-3: la app crea las líneas de gasto bancario («Gasto» en `BankOperations`) en la cuenta del gasto en cada vencimiento (funcional).
- RQ-4: pendiente de definir: campos de cada gasto, si se crean solas o se confirman, y qué hacer con vencimientos pasados.
- Restricción: depende del módulo Banco (SPEC-20-02); con Banco desactivado no se generan líneas.

### Estado actual
Se desarrolló dentro de [SPEC-22-01](specs/spec22-personal-budget/spec22-01-personal-budget/spec22-01.md) (presupuestos con movimientos generados en el banco) y [SPEC-22-02](specs/spec22-personal-budget/spec22-02-budget-excel-exchange/spec22-02.md) (Excel de dos hojas). Probadas por el usuario el 24/12/2026. Finalizada.

### Planificación
- [ ] Resolver las preguntas abiertas
- [ ] Abrir la feature (spec, plan y tareas) con `/feature-sdd`

### Preguntas abiertas
- ¿Qué datos lleva cada gasto? (nombre, importe, cuenta bancaria, día del mes o fecha del año, descripción, categoría, fecha de inicio y de fin).
- ¿Importe fijo siempre, o a veces variable (luz, agua) que haya que confirmar al generarse?
- ¿Las líneas se crean solas al abrir la app o se proponen y el usuario confirma? (En los dividendos, SPEC-21-01, la app nunca genera operaciones sola.)
- Si la app no se abre durante varios vencimientos, ¿se crean todos los atrasados, solo el último o ninguno?
- ¿Cómo se evitan duplicados si el usuario ya apuntó la línea a mano?
- Al editar o borrar un gasto recurrente, ¿cambian las líneas ya creadas? (se supone que no, solo las futuras)
- ¿Solo gastos, o también ingresos recurrentes (nómina, alquiler cobrado)?
- ¿Otras periodicidades además de mensual y anual (trimestral, semestral)?
- ¿Las líneas generadas se pueden editar o borrar desde `/banco` como las demás?

### Implementación
Feature [SPEC-22-01](specs/spec22-personal-budget/spec22-01-personal-budget/spec22-01.md).

### Decisiones tomadas
- Se guarda como idea nueva (ID-13), separada del resto — no existía nada previo.

### Bitácora
- 2026-11-08: idea creada.
- 2026-11-08: pasa a la feature SPEC-22-01, con cabecera anual, líneas y generación de movimientos.
- 2026-11-08: SPEC-22-01 implementada y compilada, pendiente de probar a mano en la app.
- 2026-12-24: presupuestos y su Excel de dos hojas probados por el usuario: funcionan. Idea finalizada.

---

## ID-14 · MCP de solo lectura para la IA local
**Estado:** en desarrollo · **Fase:** diseño

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-11-08 | 2026-11-14 | 2026-11-14 | — | — |

### Descripción
Pregunta del usuario: «crees que seria una buena opción crear un MCP interno para la app para que pudisese conectarse una ia local?». Valoración: sí, si es de solo lectura y va como un programa aparte, como segundo paso después del JSON para IA (SPEC-17-03).

Hoy `cartera-ia.json` entrega a la IA local (Qwen3 4B, contexto de 16.384) unos 9.000 tokens de una vez. Con un servidor MCP, el modelo pediría solo lo que necesita para cada pregunta, como la posición de una empresa o los dividendos de un año.

### Objetivo
Que la IA local consulte la cartera bajo demanda, con más detalle y sin llenar su contexto. Cómo se sabrá que está logrado: responde bien a las preguntas reales del usuario llamando a las herramientas, sin cargar el JSON entero.

### Requerimientos
- RQ-1: solo lectura: ninguna herramienta escribe datos (restricción). Un modelo pequeño puede equivocarse, y escribir se saltaría `RegisterSaleAsync` y los recálculos.
- RQ-2: programa aparte por stdio, no dentro de la app y sin abrir puertos, para que los datos no salgan del PC (restricción).
- RQ-3: conexión propia de solo lectura a la BD (restricción): el `DbContext` de la app es compartido y no admite consultas simultáneas.
- RQ-4: partir de cifras ya calculadas, como las capturas diarias y lo que genera `cartera-ia.json`, no de las tablas a pelo (restricción): las rentabilidades guardadas se quedan viejas y el tipo de cambio se aplica al leer.
- RQ-5: pocas herramientas y muy concretas: resumen de cartera, una empresa, operaciones con filtro y alertas (funcional).

### Estado actual
Feature abierta: [SPEC-23-01](specs/spec23-local-ai-mcp/spec23-01-readonly-mcp-server/spec23-01.md) (plan aprobado el 02/12/2026; pendiente de implementar). SDK oficial de MCP aprobado (paquete nuevo, versión fija, solo en `FINANCEAPP.Mcp`). No hay nada construido. Siguiente paso: implementar SPEC-23-01 empezando por la Fase 0 (copia de Desarrollo, confirmar el SDK y comprobar las tablas).

### Planificación
- [x] Comprobar que el cliente de IA del usuario admite MCP — LM Studio (14/11/2026); falta confirmar la versión instalada y que activa las herramientas con Qwen3 4B
- [ ] Probar con 2 o 3 herramientas si Qwen las llama bien en preguntas reales
- [ ] Decidir cómo se implementa el protocolo (SDK oficial o a mano; paquete y proyecto nuevos: requieren aprobación)
- [ ] Abrir la feature de la versión 1 (spec, plan y tareas) con `/feature-sdd` — en curso (14/11/2026)
- [ ] Probar la versión 1 con Qwen3 4B y apuntar las preguntas que no se pueden responder
- [ ] Versión 1.5: herramientas de fondos, banco, refugio e inmuebles (tablas de cada módulo)
- [ ] Versión 2: operaciones y dividendos como tabla derivada de lectura

### Preguntas abiertas
- ¿SDK oficial de MCP para C# (paquete nuevo, necesita aprobación expresa) o protocolo escrito a mano?
- ¿Cómo se convierten las divisas en la versión 1.5 (fondos, cuentas): con `ExchangeRates` en el servidor o devolviendo el importe con su divisa?
- ¿Qué preguntas concretas no resuelve la versión 1? Se sabrá probando con Qwen.
- ¿Dónde vive el proyecto del servidor? Un proyecto nuevo queda fuera de `doc/`, `Components/Pages/` y `Services/`: requiere aprobación.

### Diseño
- Programa aparte por stdio (LM Studio lo lanza desde su `mcp.json`), sin puertos, que lee la base de datos **en solo lectura** (`Mode=ReadOnly` y `PRAGMA query_only`), abriendo y cerrando en cada llamada. La ruta de la base se pasa por parámetro: Desarrollo para probar y Producción cuando esté estable.
- Dos capas: la **capa MCP** (publica las herramientas con su nombre, descripción y parámetros, y habla el protocolo con el cliente) y el **gateway** `IPortfolioSource` (sabe de dónde salen los datos; devuelve objetos planos; no calcula ni escribe). Cambiar de fuente o de cliente toca una sola capa.
- Reparto de trabajo: el servidor hace lo que exige exactitud (filtrar, contar, ordenar, sumar, convertir) y la IA lo que exige lenguaje (explicar, comparar). Cada herramienta devuelve `{ count, total, items }` y la fecha de cálculo (`CalculatedAt`, `IsApproximate`).
- Descripciones de herramientas cortas y claras (qué devuelve, cuándo usarla y cuándo no, ejemplo); opcionalmente una herramienta `help`. Pocas herramientas sin solapes: un 4B elige peor con muchas.
- Alternativa descartada por ahora: registro de cambios con réplica (toca todas las rutas de escritura de la app, hay escrituras que no pasan por `SaveChanges` y duplica la lógica de cálculo). Otra descartada: API HTTP/OData tipo Business Central (la app no es un servidor, abriría un puerto y sólo existiría con la app abierta); se valorará como idea aparte cuando llegue lo del móvil (ID-9).

### Decisiones tomadas
- Cliente: LM Studio (admite MCP) con Qwen3 4B y, más adelante, modelos mayores — por eso se separa la fuente de datos con `IPortfolioSource`.
- Fuente de la versión 1: las capturas diarias (`DailyPortfolioSnapshots`, `DailyCompanySnapshots`) en solo lectura — son cifras ya calculadas por la app, no hay que repetir su lógica ni tocar la base real. No se crean más capturas por ahora.
- Alcance de la versión 1 (elegido por el usuario el 14/11/2026): resumen, historial, posiciones con filtros (`min_return_pct`, `sort_by`, `limit`), empresa, `get_price_stats` (variación, hueco, rango, TR/ATR(14), puntuación z, volumen relativo; desde `PriceHistoryPoint`) y `get_marks` (cada marca con su precio y su evolución a +1, +5 y +20 sesiones; cruza `ChartMarks` con `PriceHistoryPoint`).
- Versión 1.5: un `get_` por módulo (fondos, cuentas, refugio, inmuebles) desde sus tablas, que guardan totales. Versión 2: operaciones y dividendos como tabla derivada que la app reconstruye con la marca de «recalcular desde» de las capturas. Se construyen según las preguntas que la versión 1 no pueda responder.
- Solo lectura siempre (RQ-1): ninguna herramienta escribe.

### Bitácora
- 2026-11-08: idea creada a partir de una valoración en conversación.
- 2026-11-14: el usuario confirma que usa LM Studio como cliente; se apunta cómo encaja (programa aparte por stdio, herramientas de solo lectura).
- 2026-11-15: el usuario aprueba el SDK oficial de MCP, la carpeta `FINANCEAPP.Mcp/` y que `get_price_stats` y `get_marks` sirvan para cualquier empresa del catálogo. Se abre SPEC-23-01 y se resuelve la revisión QA (claves en español o inglés con `--lang`, marca de fin de semana a la siguiente sesión, aviso de captura con más de 3 días). La ruta de la base se pasa en `mcp.json`; una tarjeta en `/settings` para copiarla queda como mejora posterior.
- 2026-11-14: se decide la fuente (capturas diarias en solo lectura), la separación en capa MCP y gateway, y el alcance de la versión 1 (incluye `get_price_stats` y `get_marks`). Pasa a en desarrollo / diseño; se abre la feature con `/feature-sdd`.

---

## ID-15 · Idioma y traducciones de la app
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-11-15 | 2026-11-15 | — | — | — |

### Descripción
Surgió al decidir el idioma de las respuestas del servidor MCP (SPEC-23-01). Palabras del usuario: «se podría español e inglés? igual me interesa tener un control de idioma y traducciones a futuro, tener en cuenta y añadir a ideas-app».

Hoy la interfaz, los mensajes, los comentarios y la documentación están en español, y el código, las carpetas y las tablas nuevas en inglés (constitución, principio 6). No hay ningún mecanismo de traducción: los textos visibles están escritos directamente en las páginas y los servicios.

### Objetivo
Poder cambiar el idioma de la app (español e inglés al principio) y añadir otros idiomas sin tocar la lógica. Cómo se sabrá que está logrado: un ajuste de idioma en `/settings` cambia los textos visibles, los mensajes de error y los formatos, y una cadena nueva en un idioma nuevo no exige editar páginas ni servicios.

### Requerimientos
- RQ-1: español e inglés como mínimo, con el español por defecto (funcional).
- RQ-2: todos los textos viven en un único sitio por idioma (diccionarios o recursos), no repartidos por las páginas (restricción de diseño).
- RQ-3: pendiente de definir el alcance: pantallas, mensajes de validación de los modelos, textos de los servicios, formatos de fecha y número, y la documentación (funcional).
- RQ-4: debe convivir con `CurrencyFormatter` y con las cadenas literales de tipos, estados y categorías, que se guardan en la base de datos en español y no deben traducirse al guardar (restricción).
- RQ-5: el servidor MCP (SPEC-23-01) ya trae un diccionario de claves y mensajes por idioma con `--lang`; las descripciones de sus herramientas siguen solo en español (funcional).

### Estado actual
Solo apuntada. Hay una primera pieza en el servidor MCP (diccionario por idioma de claves y mensajes), pero nada en la app. Siguiente paso: valorar el alcance y la forma (recursos `.resx`, diccionarios propios o el sistema de localización de .NET).

### Planificación
- [ ] Inventariar dónde están hoy los textos visibles (páginas, servicios, validaciones)
- [ ] Elegir la forma de traducir: `.resx`, diccionarios propios o la localización de .NET (un paquete o cambio de stack necesita aprobación)
- [ ] Decidir qué pasa con las cadenas guardadas en la base (tipos, estados, categorías)
- [ ] Abrir la feature con `/feature-sdd` cuando el alcance esté claro

### Preguntas abiertas
- ¿Se traduce también la documentación y los comentarios, o solo la interfaz?
- ¿Cómo se muestran en inglés los literales guardados en español («Compra», «Vendida»…) sin cambiar los datos?
- ¿Se aplica también a los formatos de número, fecha y divisa?

### Bitácora
- 2026-11-15: idea creada a partir de una petición durante SPEC-23-01.

---

## ID-16 · Valoración de empresas y análisis de estados contables
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-11-15 | 2026-11-15 | — | — | — |

### Descripción
Surgió de una conversación sobre qué es el análisis de estados contables y qué técnicas hay para estimar el precio de una empresa a partir de sus datos. Palabras del usuario: «añádelo por ahora» como idea de la app.

Hoy la app muestra precio, rentabilidad, dividendos y peso en cartera, pero **no guarda cuentas de resultados ni balances** ni calcula ratios fundamentales. La idea es añadir a la ficha de empresa:
- **Ratios fundamentales:** PER, P/B, ROE, márgenes, deuda/EBITDA y liquidez.
- **Métodos de valoración** para estimar el precio justo de la acción:
  - **Múltiplos** (PER, P/B, P/S, EV/EBITDA, PEG): horizonte de 0 a 2 años, con beneficio del último año (trailing) o del siguiente (forward).
  - **DDM / Gordon-Shapiro** para empresas con dividendo estable (KO, JNJ, PG…): precio = dividendo esperado ÷ (rentabilidad exigida − crecimiento); versión de dos o tres etapas, de 5 a 10 años de crecimiento y después crecimiento estable.
  - **DCF simple** a 5-10 años con valor terminal (pesa entre el 60 y el 80 % del valor), con crecimiento y tasa de descuento editables por el usuario.
  - **Valor patrimonial / contable** y **fórmula de Graham**.
  - **Precio futuro** = BPA proyectado a 3-5 años × PER de salida, descontado a hoy con la rentabilidad exigida.
- **Comparación con el precio de mercado:** infravalorada, justa o sobrevalorada, con margen de seguridad y escenarios pesimista, base y optimista.

Aclaraciones de la conversación: casi ningún método da «el precio dentro de X años»; la mayoría calcula el valor de hoy a partir de flujos futuros. Los analistas dan precios objetivo a 12 meses, que fallan con frecuencia. Cuanto más lejos se proyecta, más incierta es la cifra.

### Objetivo
Que el usuario vea en la ficha de una empresa un rango de valor estimado, con los supuestos a la vista y editables, para contrastarlo con el precio de mercado. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: ratios fundamentales por empresa (PER, P/B, ROE, márgenes, deuda/EBITDA, liquidez) (funcional).
- RQ-2: al menos un método de valoración (primero múltiplos y DDM, después DCF) con resultado comparado con el precio de mercado (funcional).
- RQ-3: los supuestos (crecimiento, tasa de descuento, PER de salida, margen de seguridad) los fija el usuario y se ven en pantalla (funcional).
- RQ-4: escenarios pesimista, base y optimista, mostrando un rango y no una sola cifra (funcional).
- RQ-5: aviso visible de que son estimaciones y no asesoramiento de inversión (restricción).
- RQ-6: pendiente de definir de dónde salen los datos fundamentales (restricción de datos).

### Estado actual
Solo está la idea enunciada y el repaso de los métodos. Falta decidir la fuente de los datos fundamentales, porque la app no guarda cuentas de resultados ni balances. Siguiente paso: elegir la fuente y empezar por múltiplos y DDM, que necesitan pocos datos.

### Planificación
- [ ] Decidir la fuente de los datos fundamentales
- [ ] Definir qué campos se guardan por empresa y por ejercicio
- [ ] Empezar por múltiplos y DDM; después DCF
- [ ] Abrir la feature con `/feature-sdd` cuando el alcance esté claro

### Preguntas abiertas
- ¿De dónde salen los datos fundamentales? Opciones: el endpoint no oficial de Yahoo (puede cambiar o fallar), entrada manual por empresa o importación desde Excel (SPEC-20-03).
- ¿Se guarda un histórico por ejercicio o solo el último dato?
- ¿Dónde se ve: ficha de la empresa, `/companies` o página propia?
- ¿Qué hacer con empresas de sectores donde los múltiplos no valen (bancos, inmobiliarias)?
- ¿Qué métodos van en la primera versión?
- ¿Cómo se trata la divisa de los datos fundamentales frente a la del precio?
- Se tocarán cálculos y esquema de BD (tablas nuevas vía `DatabaseSchemaUpgrader`): hay que preguntar antes de implementar.

### Bitácora
- 2026-11-15: idea creada a partir de una conversación sobre análisis de estados contables y técnicas de valoración.

---

## ID-17 · Alertas de precio con aviso en Inicio y por correo
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-12-01 | 2026-12-01 | — | — | — |

### Descripción
Palabras del usuario: «añade una idea nueva de alertas, […] puedo informar de un precio al que quiero que me salga una notificación en la pantalla de inicio o incluso configurar que se me envíe un email a un correo».

El usuario indica un precio objetivo. Cuando se alcanza, la app le avisa con una notificación en la pantalla de Inicio y, si lo configura, también con un correo a la dirección que indique.

### Objetivo
Enterarse de que un valor ha llegado al precio que interesa sin tener que revisarlo a mano. Cómo se sabrá que está logrado: pendiente de definir.

### Requerimientos
- RQ-1: definir alertas con un precio objetivo; se pueden crear, editar y borrar (funcional).
- RQ-2: cuando se cumple una alerta, aparece una notificación en la pantalla de Inicio (funcional).
- RQ-3: opcionalmente, el aviso se envía por correo a una dirección configurable (funcional).
- RQ-4: las credenciales que necesite el envío no se guardan en la base de datos, ni en sus copias, ni en registros; en este proyecto los secretos van en `SecureStorage` (restricción).

### Estado actual
Solo está la idea enunciada. Falta decidir cuándo se comprueban las alertas, porque la app no tiene servidor y hoy los precios se actualizan a mano con la app abierta, y cómo se envía el correo. Las opciones están en «Diseño». Siguiente paso: elegir una de comprobación y un canal de aviso.

### Planificación
- [ ] Decidir cuándo se comprueban los precios
- [ ] Definir los datos y el ciclo de una alerta (activa, cumplida, descartada)
- [ ] Hacer primero el aviso en Inicio y después el correo
- [ ] Abrir la feature con `/feature-sdd` cuando el alcance esté claro

### Diseño
Opciones valoradas el 2026-12-01, ninguna elegida todavía. Los detalles de servicios externos (autenticación, planes gratuitos) hay que verificarlos antes de implementar.

**Cuándo se comprueban los precios**
- A) Al abrir la app y al «Actualizar precios en vivo»: lo más simple, sin nada nuevo; solo avisa cuando se usa la app.
- B) A, más una comprobación cada cierto tiempo con la app abierta: solo de las empresas con alerta (límites de Yahoo) y respetando el `DbContext` compartido.
- C) Tarea programada de Windows con un programa pequeño: funciona con la app cerrada, pero con el PC encendido; proyecto nuevo (hay que aprobarlo) y segundo proceso sobre la BD de Producción.
- D) Servicio en la nube: funciona con el PC apagado, pero rompe el «sin servidor», saca de casa los tickers y precios objetivo y Yahoo podría fallar desde allí (sin comprobar).
- E) Sin desarrollo: las alertas del bróker o de un servicio de cotizaciones, que ya avisan por correo o móvil.

**Cómo se avisa fuera de la app**
- SMTP con una cuenta de correo (p. ej. una cuenta aparte con contraseña de aplicación): sin intermediarios; `SmtpClient` de .NET no necesita paquete (Microsoft recomienda MailKit, que sí lo es). Algunos proveedores ya no admiten contraseña por SMTP.
- Servicio de envío por API: se llama con `HttpClient`, sin paquete; clave de API, registro, límites del plan y un tercero ve el contenido.
- Bot de Telegram: llega al móvil, se llama con `HttpClient`; requiere Telegram y guardar el token.
- Notificación de Windows: sin cuentas ni claves; solo en el PC y puede requerir tocar `Platforms/`.

**Propuesta (sin decidir):** primera versión con A (o B) y aviso en Inicio; después, un canal externo; C solo si hace falta avisar con la app cerrada. Desarrollo no debe enviar avisos reales sin confirmarlo.

### Preguntas abiertas
- ¿Sobre qué se pueden poner alertas: solo empresas, o también índices, fondos y activos refugio?
- ¿Solo empresas ya dadas de alta, o cualquier ticker que se quiera seguir (relación con ID-6)?
- ¿La alerta salta al subir hasta el precio, al bajar hasta él o se elige? ¿También por porcentaje de variación?
- ¿Cuándo se comprueba: al «Actualizar precios en vivo», al abrir la app, cada cierto tiempo con la app abierta? Con la app cerrada no se comprueba nada: ¿es aceptable, o hace falta algo en segundo plano o un servidor?
- Tras saltar, ¿se desactiva, vuelve a avisar o espera a que el precio salga del objetivo y regrese? ¿Cómo se evitan correos repetidos?
- ¿Cómo se envía el correo: con la cuenta del usuario por SMTP (contraseña de aplicación) o con un servicio de envío? Puede requerir un paquete nuevo, que hay que aprobar antes.
- ¿La notificación es solo dentro de Inicio, o también una notificación de Windows (y del móvil, ID-9)?
- ¿El precio objetivo va en la divisa de la empresa? (se supone que sí)
- Requiere tabla nueva (esquema vía `DatabaseSchemaUpgrader`) y decidir a qué módulo pertenece (SPEC-20-02).

### Bitácora
- 2026-12-01: idea creada.
- 2026-12-01: valoradas las opciones de comprobación y de envío; pendiente de elegir.

---

## ID-18 · Cartera con señales a partir de patrones del gráfico
**Estado:** en desarrollo · **Fase:** implementación

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-12-07 | 2026-12-24 | — | — | — |

### Descripción
Idea original del usuario: una sección de «cartera propia» para los usuarios de la app que contraten el servicio. Se instalaría otra app, conectada a internet pero no a los datos de la original, que genera sugerencias de inversión según lo que el usuario autor monte en ella: una carpeta con imágenes de las formas de gráfico a las que hace seguimiento, y propiedades como volumen y volatilidad. El sistema propone compra o venta, el usuario indica el importe que quiere aportar, simula la rentabilidad y, si quiere, invierte por su cuenta.

Aclaraciones del usuario tras valorar la viabilidad:
- La simulación no es una rentabilidad prevista, sino la que se habría ido obteniendo si la operación se hubiera hecho de verdad.
- Las imágenes van vinculadas a los datos de esos momentos, y se quieren guardar las dos cosas: imagen y tramo de datos.
- Por ahora sería para uso personal, sin venderlo.

### Objetivo
Detectar en las cotizaciones formas parecidas a las que el usuario sigue y comprobar, con el tiempo, cómo habría ido cada señal. Cómo se sabrá que está logrado: pendiente de definir (primer indicio: detecta lo que el usuario reconocería a ojo).

### Requerimientos
- RQ-1: capturar un tramo desde el gráfico de la app y guardar la imagen junto con empresa, temporalidad, fechas, precios y volumen (funcional).
- RQ-2: detectar formas parecidas comparando datos (no imágenes), con volumen y volatilidad como propiedades (funcional). Decidido el 24/12/2026: forma a escala con nota 0–100, volumen y volatilidad como filtros con margen y umbral propio de cada patrón fijado calibrando (ver «Diseño»).
- RQ-3: ante una detección, proponer la señal (funcional).
- RQ-4: el usuario indica un importe y la app sigue con precios reales qué habría obtenido, contando comisiones (funcional).
- RQ-5: cada señal se anota en el momento de salir, también las que salgan mal (funcional).
- RQ-6: la app nunca ejecuta operaciones; invertir lo hace el usuario por su cuenta (restricción).
- No incluido en la primera versión: venta del servicio, otros usuarios, servidor y segunda app.

### Estado actual
Valorada la viabilidad (07/12/2026): viable como herramienta personal, y el usuario está de acuerdo con empezar así. RQ-1 cubierto en parte por [SPEC-25-01](specs/spec25-analysis/spec25-01-price-dataset-export/spec25-01.md) (08/12/2026): el recorte del gráfico guarda imagen y tramo de datos con volumen y volatilidad, en una carpeta por empresa y captura (sin marcar todavía «es un patrón»). Decidido el 24/12/2026 cuándo se parecen dos tramos (ver «Diseño» y «Decisiones tomadas»). El mismo día quedaron decididos los valores vigilados, las temporalidades, cuándo se busca y cómo se cierra la señal simulada: el alcance de la fase 1 está claro. La fase 1 está implementada y compilada en [SPEC-25-02](specs/spec25-analysis/spec25-02-chart-patterns/spec25-02.md) (24/12/2026): falta probarla a mano en la app y en el móvil.

### Planificación
- [ ] Fase 1 (para uso propio): capturar patrones, detectarlos y simular cada señal (implementada en SPEC-25-02; pendiente de probar)
- [ ] Fase 2 (solo si funciona): decidir si se vende, con consulta legal, autorización si hace falta y datos con licencia
- [x] Abrir la feature con `/feature-sdd` (alcance de la fase 1 cerrado el 24/12/2026): [SPEC-25-02](specs/spec25-analysis/spec25-02-chart-patterns/spec25-02.md), especificada y revisada el 24/12/2026

### Diseño
Cuándo se parecen dos tramos (decidido el 24/12/2026):
1. **Patrón:** una captura del gráfico (SPEC-25-01) marcada como patrón; ya guarda imagen y tramo de datos con volumen y volatilidad.
2. **Filtro previo:** el volumen y la volatilidad de las últimas sesiones deben estar dentro de un margen respecto a los del patrón; si no, el tramo se descarta sin comparar la forma.
3. **Nota de parecido 0–100:** las mismas sesiones que dura el patrón, los dos tramos a la misma escala (da igual el nivel de precio) y a la misma longitud; se mide cuánto coinciden las curvas. El cálculo va en un servicio en C#, no en el JS del gráfico.
4. **Calibración antes de avisar:** al marcar un patrón, la app enseña los 5 tramos del histórico guardado que más se le parecen, con nota y gráfico, y el usuario fija el umbral de ese patrón. Cada patrón tiene su umbral.
5. **Uso normal:** solo se mira el tramo más reciente de cada valor vigilado; si pasa el filtro y supera el umbral, es una señal. El histórico completo solo se recorre al calibrar.
6. **Más adelante, si se queda corto:** forma estirada (acepta que el patrón dure más o menos sesiones).
7. **Volumen por tramos (decidido el 24/12/2026):** la captura se parte en tramos (corte propuesto en el giro, movible) con volumen verde, rojo y neutro, % verde y volumen relativo por tramo; se añade antes a SPEC-25-01 como RF-10. En la detección, el reparto verde/rojo de cada tramo es un filtro con margen respecto al patrón.

Alcance de la fase 1 (decidido el 24/12/2026):
- **Valores vigilados:** las empresas de `/companies` y los valores de las listas de seguimiento. El catálogo de mercado, más adelante.
- **Temporalidades:** diario y semanal; cada patrón se busca solo en la temporalidad en que se capturó. El semanal sale de las velas diarias guardadas. Horas, no (solo viven en memoria).
- **Cuándo se busca:** después de «Actualizar precios en vivo» y de refrescar las listas de seguimiento, y con un botón «Buscar ahora»; las señales salen en Inicio.
- **Señal:** al marcar el patrón se indica si es de compra o de venta. La simulación, con el importe que indica el usuario y precios reales, se cierra con lo primero que ocurra: objetivo de ganancia %, pérdida máxima % o plazo en sesiones (los tres por patrón), con comisiones.

Valoración para una posible venta (07/12/2026; no es asesoramiento legal):
- Un título de asesor no basta: asesorar profesionalmente exige autorización y registro en la CNMV (p. ej. empresa de asesoramiento financiero) o actuar a través de una entidad autorizada.
- Una recomendación genérica, igual para todos, no se considera asesoramiento personalizado, pero las señales por suscripción están en el punto de mira y se aplican reglas sobre recomendaciones de inversión. Las obligaciones exactas están sin confirmar.
- Los avisos del tipo «esto no es asesoramiento» no protegen.
- Yahoo es un acceso no oficial: un servicio comercial necesitaría un proveedor de datos con licencia.
- Si llegara a venderse, en vez de dos apps: un módulo opcional y un servidor que calcule las señales una vez para todos; los datos del usuario no salen de su equipo.
- Fuentes: [ficha CNMV sobre empresas de asesoramiento](https://cnmv.es/DocPortal/Publicaciones/Fichas/GR04_EAFI.PDF), [guía CNMV para finfluencers](https://internet.cnmv.es/DocPortal/Publicaciones/Guias/FinfluencersActuaConResponsabilidad2.pdf), [Real Decreto 813/2023](https://www.boe.es/eli/es/rd/2023/11/08/813).

Relación con otras ideas: ID-7 (dibujo en el gráfico), ID-6 (listas de seguimiento, posibles valores a vigilar), ID-17 (alertas), ID-8 (comercializar).

### Preguntas abiertas
- ¿Las imágenes se guardan en la BD o como ficheros (afecta a copias y tamaño)?
- Requiere tablas nuevas y cálculos de dinero: planificar y preguntar antes de implementar.

### Decisiones tomadas
- Empezar solo para uso personal — evita la regulación de asesoramiento y no exige servidor.
- Guardar imagen y datos de cada patrón — la imagen es para verla y la detección usa los datos.
- La simulación sigue el resultado real desde la señal, no promete rentabilidades — es verificable y más defendible.
- Parecido por forma a escala con nota 0–100 — sencillo, explicable e independiente del nivel de precio; la forma estirada queda para después.
- Volumen y volatilidad como filtros con margen — descartan parecidos sin respaldo en lugar de solo bajar la nota.
- Umbral por patrón fijado calibrando con los 5 tramos más parecidos del histórico — un mismo número no vale para todas las formas.
- Señales solo en el tramo más reciente; el histórico completo, solo al calibrar — da señales de «ahora» sin recorrer años cada vez.
- Vigilar empresas y listas de seguimiento, en diario y semanal — tienen cotización guardada y el semanal sale del diario; el catálogo y las horas quedan fuera por descarga y memoria.
- Buscar tras actualizar precios y con un botón — hay velas nuevas justo entonces, sin depender de acordarse.
- Compra o venta por patrón y cierre por objetivo, pérdida máxima o plazo — cada señal se mide igual y se pueden comparar.

### Bitácora
- 2026-12-07: idea creada tras valorar su viabilidad en la conversación.
- 2026-12-24: decidido cuándo se parecen dos tramos (forma a escala, filtros de volumen y volatilidad, umbral por calibración, solo el tramo reciente).
- 2026-12-24: decidido el alcance de la fase 1 (empresas y listas, diario y semanal, búsqueda tras actualizar precios, compra o venta con objetivo, pérdida máxima y plazo). Lista para abrir la feature.
- 2026-12-24: el volumen por tramos de la captura se especifica como cambio de SPEC-25-01 (RF-10), paso previo a abrir SPEC-25-02.
- 2026-12-24: abierta SPEC-25-02 (patrones y señales simuladas): histórico de las listas, patrón copiado a la base, importe por patrón, búsqueda también en el móvil, venta en corto, entrada al cierre de velas cerradas; plan pendiente de aprobación.
- 2026-12-24: plan aprobado e implementada la fase 1 (SPEC-25-02): compilada en Windows y Android, cálculos contrastados con Python y servicio probado en consola sobre una copia; pendiente de probar en la app.

---

## ID-19 · Ofuscar el código antes de distribuir la app
**Estado:** nueva · **Fase:** idea

| Creada | Actualizada | Inicio | Fecha objetivo | Finalizada |
|--------|-------------|--------|----------------|------------|
| 2026-12-11 | 2026-12-11 | — | — | — |

### Descripción
Proteger el código de la app antes de pasarla a otras personas (por ejemplo, el `.apk` a un amigo). Hoy el `.apk` de Android, y también la versión de Windows del acceso directo, llevan las DLL de .NET: se pueden extraer (el `.apk` es un ZIP) y descompilar con herramientas gratuitas como ILSpy casi al C# original, páginas Razor incluidas. El JavaScript y el CSS van tal cual, como texto. La firma del `.apk` no protege el código: solo identifica al autor e impide que otra clave lo actualice.

Lo que no va dentro: los datos (la base nace con los datos de ejemplo; los del usuario solo viajan en un `.fabk` cifrado) ni las claves de Claude y FRED (en `SecureStorage` de cada dispositivo).

### Objetivo
Que quien reciba la app no pueda leer ni reutilizar fácilmente el código. Ninguna opción lo hace imposible: solo más costoso. Cómo se sabrá que está logrado: pendiente de definir (por ejemplo, que ILSpy muestre nombres sin sentido en servicios y cálculos y la app siga funcionando igual).

### Requerimientos
- RQ-1: ofuscar las DLL propias en la compilación de Release (Windows y Android) (funcional).
- RQ-2: la app ofuscada debe funcionar igual: EF Core, Blazor e inyección de dependencias dependen de nombres de clases y propiedades, así que hay que excluirlos o probarlo todo (restricción).
- RQ-3: no cambiar la versión de desarrollo (Debug) ni el flujo de trabajo diario (restricción).
- RQ-4: añadir una herramienta de compilación es una dependencia nueva: necesita aprobación expresa (restricción de AGENTS.md).

### Estado actual
Solo es una idea. Mientras tanto, la protección es no distribuir el `.apk` (decisión del 11/12/2026). Tiene sentido retomarla si la app se pasa a un amigo o a más personas.

### Planificación
- [ ] Decidir si se va a distribuir la app a otras personas
- [ ] Probar una herramienta de ofuscación sobre una compilación de Release y comprobar qué se rompe
- [ ] Si encaja, abrir la feature con `/feature-sdd`

### Diseño
Opciones vistas el 11/12/2026:
- **No distribuir el `.apk`** (lo actual): lo más eficaz. Pasarlo solo por cable o en mano, nunca en enlaces públicos, y borrarlo del móvil tras instalar.
- **Ofuscar con una herramienta** (por ejemplo Obfuscar, gratuita) en la compilación: renombra clases y métodos. El código sigue siendo extraíble pero cuesta mucho más entenderlo. Riesgo: romper EF Core y Blazor, que dependen de nombres.
- **Compilación nativa (AOT)**: falla en este equipo (SPEC-27-01) y .NET suele seguir incluyendo las DLL, así que no es una protección real.

Relacionada con la app en el móvil (ID-9, SPEC-27-01) y con comercializar la app (ID-8).

### Preguntas abiertas
- ¿A quién se distribuiría la app y en qué plataformas?
- ¿Qué herramienta de ofuscación funciona bien con .NET 10 MAUI Blazor (Windows y Android)?
- ¿El JS del gráfico (`companyChart.js`, `chartDrawings.js`) también debería minificarse u ofuscarse?

### Decisiones tomadas
- De momento no se distribuye el `.apk` — es la forma más eficaz de proteger el código sin añadir herramientas (11/12/2026).

### Bitácora
- 2026-12-11: idea creada al hablar de pasar el `.apk` a un amigo.

---
