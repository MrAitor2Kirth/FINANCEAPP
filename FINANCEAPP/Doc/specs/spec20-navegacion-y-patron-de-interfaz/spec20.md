# SPEC-20 · Navegación y patrón de interfaz común

| | |
|---|---|
| **Categoría** | 7. Plataforma y datos |
| **Identificador** | SPEC-20 |
| **Documento** | `spec20-navegacion-y-patron-de-interfaz/spec20.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Menú lateral, página de inicio y patrón unificado de listado, formulario y operaciones.

## 1. Descripción funcional

Define cómo se navega por la aplicación y el patrón visual y de interacción que comparten todas las categorías, para que el uso sea coherente.

## 2. Pantallas y rutas

- **Cambio 12/12/2026:** sección del menú «Seguimiento» con Listas de seguimiento, Dividendos, Marcas del gráfico e Índices (en el móvil, una entrada a `/tracking` con pestañas; SPEC-27-01). Configuración agrupa sus apartados en General, Datos, Divisas, Claves y Móvil.
- `/` – Home con el patrimonio total, los próximos dividendos, las listas de seguimiento, las noticias destacadas y, debajo de ellas, el bloque de política monetaria. **Cambio 11/12/2026:** las tarjetas de acceso a los módulos ya no están en Inicio: pasan al final de `/dashboard` (sección «Módulos»), con una tarjeta por pantalla de módulo activo: Empresas, Fondos, Activos refugio, Propiedades, Cuentas bancarias, Presupuestos, Política monetaria, Noticias, Operaciones acciones y, nuevas, Listas de seguimiento, Histórico del patrimonio e Historial de ventas. Se quita la tarjeta «Dashboard» (ya se está en él). Cada tarjeta se oculta si su módulo está desactivado (SPEC-20-02); ver criterios en SPEC-20-02, decisión 9.
- Menú lateral `NavMenu`: Home, Dashboard, Fondos de Inversión, Empresas, Activos Refugio, Propiedades, Cuentas Bancarias, Operaciones Acciones y Configuración.
- `/settings` – Configuración: sube el logo de la app (SPEC-20-01). Entrada «Configuración» en la sección «Sistema» del menú. El icono del programa (`.exe`, acceso directo, barra de tareas y, en móvil, el de la app) es el símbolo de ese logo sin texto: `Resources/AppIcon/appiconfg.png`, configurado por plataforma en el `.csproj`, y la pantalla de carga de Android usa el mismo símbolo (`Resources/Splash/splash.png`) sobre el color de fondo de la app (no se actualizan solos al subir otro logo).
- `/settings/countries` – catálogo de países con código, nombre, región y divisa (SPEC-01-02). Se llega desde la tarjeta «Países» de Configuración, que también incluye la sección «País base» (clave `BaseCountryCode`, España por defecto) cuya divisa es la de los totales.
- Tarjeta «Lectura de facturas con IA» en `/settings` (SPEC-14-01): clave de API de Claude (campo enmascarado, guardar y quitar; solo en el almacén seguro del dispositivo), modelo de IA (por defecto `claude-haiku-4-5-20251001`) y aviso fijo de que los documentos se envían a Anthropic y se facturan a la clave. Sin clave, la lectura con IA queda desactivada y todo lo demás funciona.
- Tarjeta «Tipos de cambio» en `/settings` (SPEC-01-03): una fila por divisa en uso con el tipo, su origen y fecha, «Actualizar», escritura a mano y «Actualizar todos». El botón «Detalles» (icono de cambio de divisa) abre la ventana compartida `ExchangeDetailsModal` en operaciones, histórico de ventas y empresas de otra divisa.
- `/indices` – índices para comparar en el gráfico de cotización (SPEC-05-04); se llega con el botón «Índices» de `/companies` (no tiene entrada en el menú).
- Pantalla no encontrada (`NotFound`) para rutas inexistentes.

- `/news` – Noticias (SPEC-26-01, módulo `AppModule.News`): entrada «Noticias» en la sección «Análisis» del menú, bloque «Noticias destacadas» en Inicio y tarjeta en «Módulos» de `/settings`. Con la clave de Claude, `/settings` muestra el interruptor «Puntuar noticias con IA».

## 3. Reglas de negocio

- **Patrón unificado** en todas las categorías: listado de la entidad principal → formulario de alta/edición → operaciones asociadas desplegables bajo cada fila.
- Cada fila ofrece acciones de editar, eliminar y ver detalle, con su nombre al situarse encima; la baja pide confirmación.
- **Patrón de cabecera de las listas** (SPEC-20-04):
  - Primera línea: título y, a su derecha, los botones de icono, en este orden: exportar y importar en Excel (verdes, símbolo de Excel con flecha), alta («+» índigo) y, si la vista la tiene, una acción de actualizar. Sin texto visible: su nombre aparece al situarse encima.
  - Debajo: subtítulo y, en una fila, las acciones propias de la vista en tamaño normal, con icono y texto (Volver, Histórico de ventas, Propuestas, Capturar patrimonio…). A la derecha del título no va ningún botón.
  - Después, los filtros con el título «Filtros» y el mismo estilo que los títulos de bloque como «Cartera».
  - En cada fila, una columna «Acciones» con ver, editar y eliminar solo con icono y su nombre al situarse encima; no se usa selección de fila ni barra de acciones aparte.
  - En las sublistas desplegables, los botones de Excel van arriba a la derecha, en tamaño pequeño.
- **Exportar e importar en Excel** (SPEC-20-03): las listas llevan el componente `ListExcelActions`, con un botón solo con símbolo para exportar a `.xlsx` las filas que se ven y, salvo en histórico de ventas, capturas y catálogo, otro para importar. Las columnas de cada lista están en `ListExcelCatalog`. Importar solo añade filas nuevas: valida sin escribir, enseña una vista previa y, al confirmar, copia la BD en `import-backups` y escribe todo en una transacción. El apartado «Excel» de `/settings` activa cada botón por separado e indica la carpeta de los ficheros; vacía, van a Descargas (SPEC-20-04).
- El componente `DataTableBase<TItem>` encapsula una tabla reutilizable (título, botón de alta, plantilla de filas, fila de operaciones, mensaje «No hay registros disponibles» y paginación opcional).
- Interfaz en español, basada en Bootstrap con iconos Bootstrap Icons. El aspecto propio (colores, tipografías y componentes comunes) está en variables CSS de `wwwroot/app.css` que sobrescriben las de Bootstrap.
- Sistema visual «instrumento de precisión» en versión cálida: fondo gris cálido, texto en azul índigo oscuro, menú lateral índigo profundo y un color por clase de activo (acciones índigo, fondos turquesa, refugio ámbar, inmuebles ciruela, efectivo salvia). Verde y rojo se reservan para ganancias y pérdidas (con flecha ▲/▼ además del color). Importes en tipografía monoespaciada con cifras tabulares.
- El menú lateral es índigo oscuro, con el elemento activo marcado en ámbar; ya no hay barra superior con enlaces externos.
- Las tipografías previstas son Bricolage Grotesque, Instrument Sans y Spline Sans Mono desde `wwwroot/fonts`; si faltan los `.woff2` se usa la fuente del sistema (Segoe UI, Consolas).
- La página de host define viewport móvil y una zona de seguridad superior (`status-bar-safe-area`).
- Existe un banner de error no controlado de Blazor con opción de recargar.
- **Logo de la app** (SPEC-20-01): se sube en `/settings` (PNG, JPG o WebP de hasta 2 MB, máx. 6000 px por lado). Un script propio (`wwwroot/js/logoTools.js`) recorta los márgenes, lleva el fondo claro a blanco y guarda un PNG de 640 px como máximo. Se guarda en la tabla `AppSettings` (clave `AppLogo`) y se pinta con el componente `AppLogo` sobre una placa blanca redondeada (con `mix-blend-mode: multiply`) en cuatro sitios: cabecera del menú lateral, bloque principal de Inicio, cabecera del Dashboard y vista previa de Configuración. Sin logo se ve el rombo y el texto de siempre. «Quitar logo» pide confirmación.

## 4. Datos implicados

- Tabla `AppSettings` (entidad `AppSetting`: Key, TextValue, BinaryValue, UpdatedAt), creada desde `DatabaseSchemaUpgrader.EnsureAppSettingsTable`; la fila `AppLogo` guarda el tipo de contenido y la imagen. El resto de la capa es de presentación.

## 5. Flujo principal

1. El usuario entra por Home o por el menú.
2. Elige una categoría y llega al listado.
3. Desde el listado crea, edita o despliega operaciones sin salir de la sección.

## 6. Componentes técnicos

- `MainLayout.razor`, `NavMenu.razor`, `Routes.razor`, `Home.razor`, `NotFound.razor`, `DataTableBase.razor`.
- Logo: `Settings.razor`, `Components/Layout/AppLogo.razor`, `IAppSettingsService` / `AppSettingsService` (`GetLogoAsync`, `SaveLogoAsync`, `RemoveLogoAsync`, evento `LogoChanged`, caché en memoria) y `wwwroot/js/logoTools.js` (`processLogo`).
- `wwwroot/index.html`, `wwwroot/app.css`, hojas de estilo por componente.

## 7. Criterios de aceptación

- [ ] Todas las secciones son accesibles desde el menú lateral.
- [ ] El patrón listado → formulario → operaciones se repite en las cinco categorías.
- [ ] Una ruta inexistente muestra la pantalla de no encontrado.
- [ ] En `/settings` se sube un logo, se recorta, se guarda y aparece en el menú, Inicio, Dashboard y la vista previa; sin reiniciar al cambiarlo y tras reiniciar sigue ahí (SPEC-20-01).
- [ ] Un fichero que no es imagen, un SVG, más de 2 MB o más de 6000 px se rechazan con mensaje; «Quitar logo» devuelve la interfaz a su aspecto original.

## 8. Observaciones y limitaciones detectadas

- Bootstrap Icons y ApexCharts se cargan desde CDN, por lo que sin conexión faltarían iconos y gráficos.
- Las tablas de acciones y operaciones tienen muchas columnas y requieren adaptación para pantallas pequeñas (uso en móvil).
- Las rutas mezclan inglés y español (`/companies`, `/operations` frente a `/fondos`, `/banco`, `/inmuebles`).
- `DataTableBase` está definido pero las pantallas actuales usan tablas propias; conviene unificarlas.
- Existen páginas de plantilla sin uso funcional (`Counter`, `Weather`).
- El rediseño visual está aplicado a todas las páginas. Cada título lleva la marca de color de su clase y los resúmenes usan tarjetas con banda de color. El listado de Empresas agrupa sus cifras en 7 columnas (empresa, precio, inversión, dividendos, rentabilidad, yield y acciones). Los formularios y la tabla de Operaciones solo heredan colores y estilos globales.
- Inicio muestra el saldo de `IFinancialService` (legado v1), que no coincide con el patrimonio del Dashboard.
- **Android (11/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md)):** `MainLayout` marca la página con `platform-android` y las reglas del bloque «Móvil» de `app.css` solo se aplican con ella: menú plegable, formularios en una columna, botones de 44 px y listados en tarjetas. Toda tabla de listado lleva la clase `mobile-cards` y cada celda `data-label` con el nombre de su columna; una tabla nueva debe llevarlos. En Android «Capturas de datos» no existe y la franja de entorno dice de qué fecha es la copia del PC. Bootstrap Icons 1.11.3 va dentro de la app (`wwwroot/lib/bootstrap-icons`).
- **Del móvil al PC (24/12/2026, [SPEC-27-01](../spec27-mobile-app/spec27-01-android-consultation/spec27-01.md), RF-17 a RF-23):** en el PC, Guardar y Cancelar quedan fijos al pie en los formularios de página (clase `form-sticky-actions`, o `m-form-actions` si ya la llevaban); flecha «Atrás» arriba a la izquierda en todas las pantallas menos Inicio y atajo Alt+← (`mobileUi.back()`); capas del gráfico en el menú «Capas» con el número de capas activas; pestañas en Dashboard, Política monetaria, Noticias y Configuración (`MobileTabs Desktop="true"`: un bloque a la vez, los ocultos conservan su ancho para que los gráficos se dibujen bien); el panel de filtros abierto es una rejilla de 2 o 3 columnas (en el móvil, una); el Catálogo de mercado (Índice y País), el año del Histórico del patrimonio y la empresa de Capturas de datos pasan al embudo. Vista, periodo y filtros se recuerdan al volver a cada pantalla mientras la app está abierta (`IViewStateService`, solo en memoria; la empresa de la URL de `/operations` manda sobre la recordada).

## 9. Features relacionadas

| Feature | Estado | Documentos |
|---|---|---|
| [SPEC-24-01 · Panel de política monetaria](../spec24-monetary-policy/spec24-01-monetary-policy-dashboard/spec24-01.md) — módulo activable nuevo «Política monetaria» (SPEC-20-02), rutas `/macro` y `/macro/{zona}`, enlace en el menú, bloque en Inicio y tarjeta en `/settings` | Implementada (03/12/2026); falta probar la descarga con clave de FRED | [spec](../spec24-monetary-policy/spec24-01-monetary-policy-dashboard/spec24-01.md) · [plan](../spec24-monetary-policy/spec24-01-monetary-policy-dashboard/plan24-01.md) · [tareas](../spec24-monetary-policy/spec24-01-monetary-policy-dashboard/task24-01.md) |
| [SPEC-01-13 · Listas de seguimiento en Inicio](../spec01-gestion-de-empresas/spec01-13-watchlists/spec01-13.md) — bloque «Listas de seguimiento» en Inicio, enlace en el menú y ruta `/watchlists` del módulo Empresas | Implementada y compilada; probada en la app de Desarrollo (01/12/2026), pendiente de que el usuario la pruebe a mano | [spec](../spec01-gestion-de-empresas/spec01-13-watchlists/spec01-13.md) |
| [SPEC-22-02 · Exportar e importar presupuestos en Excel](../spec22-personal-budget/spec22-02-budget-excel-exchange/spec22-02.md) — añade `/budgets` a las listas de SPEC-20-03 | Implementada y compilada, pendiente de probar a mano | [spec](../spec22-personal-budget/spec22-02-budget-excel-exchange/spec22-02.md) · [plan](../spec22-personal-budget/spec22-02-budget-excel-exchange/plan22-02.md) · [tareas](../spec22-personal-budget/spec22-02-budget-excel-exchange/task22-02.md) |
| [SPEC-22-01 · Presupuesto de ingresos y gastos personales](../spec22-personal-budget/spec22-01-personal-budget/spec22-01.md) — ruta `/budgets`, módulo «Presupuestos» y tarjeta en `/settings` | Implementada y compilada, pendiente de probar a mano | [spec](../spec22-personal-budget/spec22-01-personal-budget/spec22-01.md) · [plan](../spec22-personal-budget/spec22-01-personal-budget/plan22-01.md) · [tareas](../spec22-personal-budget/spec22-01-personal-budget/task22-01.md) |
| [SPEC-20-04 · Ajustes de Excel y cabeceras de las listas](spec20-04-excel-settings/spec20-04.md) — apartado «Excel» de `/settings` y rediseño de cabeceras | Implementada y compilada, pendiente de probar a mano | [spec](spec20-04-excel-settings/spec20-04.md) · [plan](spec20-04-excel-settings/plan20-04.md) · [tareas](spec20-04-excel-settings/task20-04.md) |
| [SPEC-20-03 · Exportar e importar listas en Excel](spec20-03-list-excel-exchange/spec20-03.md) — botones con símbolo en las listas para exportar a `.xlsx` e importar filas nuevas con vista previa | Implementada y compilada, pendiente de probar a mano | [spec](spec20-03-list-excel-exchange/spec20-03.md) · [plan](spec20-03-list-excel-exchange/plan20-03.md) · [tareas](spec20-03-list-excel-exchange/task20-03.md) |
| [SPEC-20-02 · Activar o desactivar módulos desde Configuración](spec20-02-module-toggles/spec20-02.md) — tarjeta «Módulos» en `/settings`, pantalla «Módulo desactivado» y menú, Inicio y Dashboard según módulos activos | Implementada y compilada, pendiente de probar a mano | [spec](spec20-02-module-toggles/spec20-02.md) · [plan](spec20-02-module-toggles/plan20-02.md) · [tareas](spec20-02-module-toggles/task20-02.md) |
| [SPEC-20-01 · Configuración y logo de la aplicación](spec20-01-app-logo-settings/spec20-01.md) | Implementada, pendiente de compilar y probar a mano | [spec](spec20-01-app-logo-settings/spec20-01.md) · [plan](spec20-01-app-logo-settings/plan20-01.md) · [tareas](spec20-01-app-logo-settings/task20-01.md) |
| [SPEC-01-02 · Países y divisa](../spec01-gestion-de-empresas/spec01-02-countries-and-currency/spec01-02.md) | Implementada, pendiente de compilar y probar a mano | [spec](../spec01-gestion-de-empresas/spec01-02-countries-and-currency/spec01-02.md) · [plan](../spec01-gestion-de-empresas/spec01-02-countries-and-currency/plan01-02.md) · [tareas](../spec01-gestion-de-empresas/spec01-02-countries-and-currency/task01-02.md) |
| [SPEC-01-03 · Tipo de cambio y totales convertidos](../spec01-gestion-de-empresas/spec01-03-exchange-rate/spec01-03.md) | Implementada, pendiente de compilar y probar a mano | [spec](../spec01-gestion-de-empresas/spec01-03-exchange-rate/spec01-03.md) · [plan](../spec01-gestion-de-empresas/spec01-03-exchange-rate/plan01-03.md) · [tareas](../spec01-gestion-de-empresas/spec01-03-exchange-rate/task01-03.md) |
| [SPEC-01-04 · Catálogo de empresas de mercado](../spec01-gestion-de-empresas/spec01-04-market-catalog/spec01-04.md) | Implementada, pendiente de compilar y probar a mano | [spec](../spec01-gestion-de-empresas/spec01-04-market-catalog/spec01-04.md) · [plan](../spec01-gestion-de-empresas/spec01-04-market-catalog/plan01-04.md) · [tareas](../spec01-gestion-de-empresas/spec01-04-market-catalog/task01-04.md) |
| [SPEC-14-01 · Documentos adjuntos de inmuebles y lectura con IA](../spec14-gestion-de-inmuebles/spec14-01-property-documents/spec14-01.md) | Spec cerrada, plan pendiente de aprobar | [spec](../spec14-gestion-de-inmuebles/spec14-01-property-documents/spec14-01.md) · [plan](../spec14-gestion-de-inmuebles/spec14-01-property-documents/plan14-01.md) · [tareas](../spec14-gestion-de-inmuebles/spec14-01-property-documents/task14-01.md) |
| [SPEC-17-01 · Módulo Histórico y capturas mensuales del patrimonio](../spec17-patrimonio-global-y-distribucion/spec17-01-wealth-snapshots/spec17-01.md) — entrada «Histórico» en el menú (sección «Análisis»), hub `/history` y «Volver» de `/sales-history` según origen | Implementada, pendiente de compilar y probar a mano | [spec](../spec17-patrimonio-global-y-distribucion/spec17-01-wealth-snapshots/spec17-01.md) · [plan](../spec17-patrimonio-global-y-distribucion/spec17-01-wealth-snapshots/plan17-01.md) · [tareas](../spec17-patrimonio-global-y-distribucion/spec17-01-wealth-snapshots/task17-01.md) |
| [SPEC-05-04 · Comparación de dos gráficos](../spec05-grafico-de-cotizacion/spec05-04-chart-comparison/spec05-04.md) — ruta nueva `/indices` con botón «Índices» en `/companies` | Implementada y compilada, pendiente de probar a mano | [spec](../spec05-grafico-de-cotizacion/spec05-04-chart-comparison/spec05-04.md) · [plan](../spec05-grafico-de-cotizacion/spec05-04-chart-comparison/plan05-04.md) · [tareas](../spec05-grafico-de-cotizacion/spec05-04-chart-comparison/task05-04.md) |
| [SPEC-21-01 · Calendario de dividendos](../spec21-dividend-calendar/spec21-01-dividend-calendar/spec21-01.md) | Implementada y compilada, pendiente de probar a mano | [spec](../spec21-dividend-calendar/spec21-01-dividend-calendar/spec21-01.md) · [plan](../spec21-dividend-calendar/spec21-01-dividend-calendar/plan21-01.md) · [tareas](../spec21-dividend-calendar/spec21-01-dividend-calendar/task21-01.md) |

> **SPEC-01-12 (25/10/2026):** `/companies` ya sigue el patrón de detalle desplegable bajo cada fila: una flecha abre el desglose de la empresa (lotes, ventas y dividendos), una empresa a la vez.

> **SPEC-17-03 (25/10/2026):** `/settings` tiene la sección «IA local: capturas diarias y alertas» (carpeta del JSON, días de la serie y límites de las alertas) y `/history` la tarjeta «Capturas diarias e IA local» (Exportar para IA, Abrir carpeta, Completar históricos).

> **SPEC-05-05 (25/10/2026):** ruta nueva `/marks` (`ChartMarksList.razor`), sin entrada en el menú lateral: se llega desde la cabecera de `/companies` y desde el panel de marcas del gráfico.

> **SPEC-19-02 (09/11/2026): `MainLayout` enseña una franja naranja «DESARROLLO · datos de prueba» (con la ruta de la base en `title`) solo en Desarrollo, y un aviso descartable de arranque cuando Producción se acaba de preparar o falla la copia diaria.**
