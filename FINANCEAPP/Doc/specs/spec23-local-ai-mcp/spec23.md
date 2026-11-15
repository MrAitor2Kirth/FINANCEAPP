# SPEC-23 · IA local: servidor MCP de solo lectura

| | |
|---|---|
| **Categoría** | 7. Plataforma y datos |
| **Identificador** | SPEC-23 |
| **Documento** | `spec23-local-ai-mcp/spec23.md` |
| **Volver al índice** | [README de specs](../README.md) |

> Un programa aparte, `FINANCEAPP.Mcp`, que una IA local (LM Studio) lanza por stdio para consultar la cartera bajo demanda. Solo lee la base de datos; no escribe nunca y no abre puertos.

## 1. Estado

Spec base creada al abrir la primera feature. Todavía no hay nada implementado: el resultado se volcará aquí cuando [SPEC-23-01](spec23-01-readonly-mcp-server/spec23-01.md) esté hecha.

## 2. Idea de partida

Idea ID-14 de `FINANCEAPP/Doc/IDEAS.md`. Hoy `cartera-ia.json` (SPEC-17-03) entrega a la IA local unos 9.000 tokens de una vez. Con un servidor MCP el modelo pide solo lo que necesita para cada pregunta.

## 3. Diseño en dos capas

- **Capa MCP**: publica las herramientas (nombre, descripción y parámetros) y habla el protocolo con el cliente.
- **Gateway `IPortfolioSource`**: sabe de dónde salen los datos y devuelve objetos planos. Cambiar de fuente (capturas, tablas de cada módulo, una réplica) toca solo esta capa.

Reparto de trabajo: el servidor hace lo que exige exactitud (filtrar, contar, ordenar, sumar) y la IA lo que exige lenguaje (explicar, comparar).

## 4. Fases previstas

| Fase | Contenido | Estado |
|---|---|---|
| Versión 1 | Resumen, historial, posiciones, empresa, estadísticas de precio y marcas, desde las capturas diarias y el histórico de cotización | [SPEC-23-01](spec23-01-readonly-mcp-server/spec23-01.md) |
| Versión 1.5 | Fondos, cuentas, activos refugio e inmuebles, desde las tablas de cada módulo | Pendiente de decidir según lo que se aprenda con la versión 1 |
| Versión 2 | Operaciones y dividendos como tabla derivada de lectura | Pendiente de decidir |

## 5. Reglas permanentes

- Solo lectura siempre: ninguna herramienta escribe datos.
- Sin red ni puertos: transporte stdio.
- Claude Code no lee `Documents\FINANCEAPP-Produccion` (SPEC-19-02); el servidor se prueba contra la base de Desarrollo o una copia.

## 6. Features relacionadas

| Feature | Estado | Documento |
|---|---|---|
| SPEC-23-01 · Servidor MCP de solo lectura, versión 1 | Spec revisada, plan pendiente de aprobar | [spec23-01-readonly-mcp-server/spec23-01.md](spec23-01-readonly-mcp-server/spec23-01.md) |
