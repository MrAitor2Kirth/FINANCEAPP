# SPEC-26 · Noticias financieras

| | |
|---|---|
| **Categoría** | 8. Análisis |
| **Identificador** | SPEC-26 |
| **Documento** | `spec26-news/spec26.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Noticias de las entidades y medios más relevantes (gestoras y bancos de inversión, bancos centrales y prensa económica), sin duplicados, clasificadas por empresa, entidad y fecha, con las 20 más relevantes de cada día y las de cada empresa. Se unen a las capturas de datos (SPEC-25-01) para que un recorte lleve las noticias de su tramo.

## 1. Estado

**Noticias financieras** ([SPEC-26-01](spec26-01-financial-news/spec26-01.md), 10/12/2026; compilada y probada por Claude en la app de Desarrollo, pendiente de que el usuario la pruebe; RF-8 pendiente):

- Módulo activable `AppModule.News`, página `/news` (`Components/Pages/News/NewsHub.razor`) en la sección «Análisis», bloque «Noticias destacadas» en Inicio (`NewsHomePanel`, solo lo guardado) y botón «Noticias» en las filas de `/companies` y de las listas de seguimiento (`/news?company=` o `?symbol=`).
- Catálogo fijo de 12 entidades con canales RSS en `NewsSourceCatalog` (Fed, BCE y FT propios; Google News por sitio y por nombre; Yahoo por ticker). Reglas en `NewsRules`, detección de empresas en `NewsCompanyMatcher`, lectura de RSS en `NewsFeedReader`, servicio `INewsService` (descarga fuera de la BD, guardado por canal en su transacción, `DbAccessGate`) e IA opcional en `INewsAiScorer`.
- Cambio del 10/12/2026 «tus empresas primero» (sección 11 de la feature): puntuación al leer (medios por familia con tope 5, empresa tuya +3 y +1 si pesa más del 10 %, gestoras sobre tu empresa +3/+4/+5, gestora sin tus empresas +1, comunicado +2, banco central +3, analista +2 o palabras clave +1), tres bloques en `/news` (tus empresas, 3 del catálogo con más ruido que lo habitual y Mercado) y nombres que se repiten con «Seguir» (a una lista de seguimiento).
- Tablas `NewsStories`, `NewsArticles`, `NewsStoryEntities` y `NewsStoryCompanies` (con `SystemId` desde `EnsureNewsTables`, sin FK, no importables). Ajustes `News.LastUpdate` y `News.AiEnabled`.

## 2. Idea de partida

Petición del 10/12/2026: un proceso dentro de la app que destaque las 20 noticias más relevantes de cada día de BlackRock, J.P. Morgan, Goldman Sachs, Morgan Stanley, Vanguard, Expansión, El Economista, Bloomberg, Financial Times, Reuters, la Reserva Federal y el BCE; sacar también las de una acción; clasificarlas por empresa, entidad y fecha; no duplicar (una noticia repetida sube de relevancia); y, cuando funcione, unirlo con los recortes para que un recorte de una empresa en un periodo traiga sus noticias.

## 3. Features relacionadas

| Feature | Estado | Documento |
|---|---|---|
| SPEC-26-01 · Noticias financieras | Compilada y probada en Desarrollo; RF-8 pendiente | [spec26-01-financial-news/spec26-01.md](spec26-01-financial-news/spec26-01.md) |
