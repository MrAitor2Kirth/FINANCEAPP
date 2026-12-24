# SPEC-27 · App en el móvil

| | |
|---|---|
| **Categoría** | 7. Plataforma y datos |
| **Identificador** | SPEC-27 |
| **Documento** | `spec27-mobile-app/spec27.md` |
| **Volver al índice** | [README de specs](../README.md) |

> FINANCEAPP en el teléfono del usuario: primero Android, como copia de consulta de los datos del PC; más adelante, sincronización y, si hay Mac, iOS.

## 1. Estado

Spec base creada al abrir la primera feature (11/12/2026). [SPEC-27-01](spec27-01-android-consultation/spec27-01.md) está implementada y compilada (11/12/2026); falta probarla en el móvil.

**Qué hay (SPEC-27-01):**
- **Copia cifrada de la base.** `/settings` → «Copia para el móvil» exporta un fichero `financeapp-copia-aaaaMMdd-HHmm.fabk` (en Windows, a la carpeta de los Excel; en Android, a compartir). Formato en `DatabaseCopyFormat`: identificador, cabecera JSON sin datos (fecha, versión de la app, tablas y columnas), base comprimida con GZip y cifrada con AES-256-CBC, claves con PBKDF2-SHA256 (600.000 vueltas) y HMAC-SHA256 de todo. La contraseña no se guarda.
- **Importar en el PC (cambio 13/12/2026, RF-16):** también en Windows (Producción y Desarrollo), sustituyendo la base entera. Copia previa en la carpeta de copias de importación del entorno, sin podar. La cabecera guarda el origen (PC o Móvil) y, en las del móvil, de qué copia del PC parten; el PC avisa en rojo de que se pierde lo hecho después y pide escribir la fecha de la copia. Compilado; falta probarlo en la app.
- **Importar en Android** (`DatabaseTransferService`): comprueba identificador, contraseña, `quick_check` y tablas principales antes de tocar nada; avisa si la copia viene de una app más nueva; retiene `DbAccessGate`, guarda la base actual (`antes-de-importar-*.db`, las 3 últimas), cierra las conexiones, sustituye el fichero y cierra la app. La fecha de la copia se guarda en `Preferences` (`Mobile.ImportedCopyDate`).
- **Solo en Android** (`AppPlatform.IsAndroid`): franja «Copia del PC del …» en lugar de «DESARROLLO», reglas «Móvil» de `app.css` bajo `.platform-android` (menú plegable, una columna, botones de 44 px, listados en tarjetas con `mobile-cards` + `data-label`), gráfico sin dibujo, sin «Capturas de datos» ni «Exportar para IA», y presupuestos solo con el botón.
- **En PC y móvil:** ApexCharts 8.10.0 y Bootstrap Icons 1.11.3 dentro de la app (`wwwroot/lib`).
- **Vistas del móvil (cambio 12/12/2026, RF-9 a RF-15 y tres revisiones):** mismo diseño que el PC con otra colocación: filas compactas `mobile-rows`, pestañas `MobileTabs` en las pantallas largas, barra inferior con Atrás, filtros plegados `FilterPanel`, Configuración en pestañas, gráfico a pantalla completa con las capas en un menú y Comprar/Vender abajo, y «Ver como móvil» en la app de Desarrollo. También cambiaron en el PC: sección «Seguimiento» del menú (Listas, Dividendos, Marcas, Índices), Empresas «Actuales · Históricas · Todas» y «Desplegar todo», Operaciones con periodo, vistas y tarjetas de dinero, y los filtros plegados. Compilado en Windows y Android; falta revisarlo en el PC y probar un solo `.apk` en el móvil.

**Generar el `.apk`** (la precompilación AOT de Release falla en este equipo, por eso va desactivada):

```
dotnet publish FINANCEAPP/FINANCEAPP.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk -p:RunAOTCompilation=false -p:AndroidEnableProfiledAot=false -o "C:\Users\Mr X\Apps\FINANCEAPP-Android"
```

Se instala `com.companyname.financeapp-Signed.apk`. Va firmado con la clave de depuración de este PC: para actualizar la app sin perder la base, el `.apk` nuevo debe salir de este mismo equipo.

Punto de partida comprobado el 11/12/2026: el proyecto ya compila para `net10.0-android` sin cambios (APK firmado con la clave de depuración, Android 7 o superior). En Android la app siempre se comporta como **Desarrollo** (SPEC-19-02), no hace copias automáticas y su base nace vacía con las empresas de ejemplo.

## 2. Idea de partida

Idea ID-9 de `FINANCEAPP/Doc/IDEAS.md`: «Llevar la app a Android e iOS, además de escritorio», con los datos del PC y sin subirlos a un servidor ajeno.

## 3. Reglas permanentes

- **El PC manda.** La base de Producción del PC es la fuente de los datos; el móvil tiene una copia.
- **Sin servidor del proyecto.** Los datos viajan en un fichero que mueve el usuario; nunca pasan por un servidor de la app.
- **El PC no cambia por el móvil.** Lo que se adapta para el móvil solo se activa en Android.
- Instalación para uso propio (fichero `.apk`), sin tiendas.

## 4. Features relacionadas

| Feature | Estado | Documento |
|---|---|---|
| SPEC-27-01 · App de consulta en Android con copia cifrada de la base (`android-consultation`) | Implementada (11/12/2026); vistas del móvil hechas (12/12/2026); falta probar en el móvil | [spec27-01-android-consultation/spec27-01.md](spec27-01-android-consultation/spec27-01.md) |
