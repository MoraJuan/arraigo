# Arraigo

**Precalificación de proveedores mineros con lectura de documentos por IA y evaluación de "proveedor local" según la Ley 2827-M de San Juan y el RIGI.**

> Proyecto de portfolio. Todos los datos, empresas, CUIT y documentos son **ficticios** y llevan la marca "DOCUMENTO FICTICIO – DEMO". Nada de esto es asesoramiento legal.

## El problema

En San Juan, una minera tiene que mostrar cuánto le compra a proveedores locales, y hay dos definiciones de "local":

- **RIGI (nacional):** alcanza con domicilio en Argentina.
- **Ley 2827-M (San Juan):** pide arraigo real en la provincia: inscripción en RE.PRO.MIN., establecimiento en San Juan, IIBB en la provincia, ≥ 80% de empleados sanjuaninos y ≥ 51% de capital local.

Hoy esto se controla a mano, revisando constancias de ARCA, formularios F.931, nóminas y certificados de ART. Arraigo lo automatiza:

1. **Lectura con IA.** El proveedor sube sus documentos, que se leen con Claude (salida estructurada) o con un extractor simulado para la demo.
2. **Coherencia.** Se valida que el CUIT sea el mismo en todos los documentos, que la nómina coincida con el F.931, que la ART cubra a todos los empleados y que no haya documentos vencidos.
3. **Motor de reglas.** Hay un veredicto por régimen y cada regla explica su motivo ("64% de empleados residentes en San Juan (mínimo 80%)"). Los umbrales están en JSON versionado, no en el código.
4. **Tablero de la minera.** Muestra el porcentaje de compras locales por régimen contra la meta del proyecto, el empleo local estimado y cortes por proveedor, categoría y departamento.

## Stack

| | |
|---|---|
| Backend | ASP.NET Core (.NET 10), EF Core + PostgreSQL, Identity + JWT, Hangfire, Microsoft RulesEngine, QuestPDF, Serilog |
| IA | SDK oficial de Anthropic (`claude-haiku-5-5`, salida estructurada con JSON Schema) detrás de `IDocumentExtractor` |
| Frontend | Next.js + TypeScript + Tailwind + shadcn/ui, cliente tipado generado desde OpenAPI |
| Calidad | xUnit + FluentAssertions, tests de integración contra PostgreSQL real, `dotnet format`, ESLint + Prettier, GitHub Actions |

Detalles en [docs/arquitectura.md](docs/arquitectura.md), [docs/decisiones.md](docs/decisiones.md) (ADRs) y [docs/normativa.md](docs/normativa.md) (de dónde sale cada umbral y qué falta verificar).

## Cómo correrlo en local

Requisitos: **.NET 10 SDK**, **Node 22+** y **PostgreSQL 17** en `localhost:5432` (usuario y contraseña `postgres`, o cambiá `ConnectionStrings__Default`). No hace falta Docker.

```bash
# 1. Base de datos con datos de demo: 40 proveedores, 2 proyectos, 600 órdenes
dotnet run --project seed

# 2. API (http://localhost:5200, Swagger en /swagger)
dotnet run --project src/Arraigo.Api --launch-profile http

# 3. Web (http://localhost:3000)
cd web && npm install && npm run dev
```

En Windows, `scripts/dev.ps1` levanta la API y la web juntas.

### Usuarios de demo (contraseña `Demo1234!`)

| Usuario | Rol | Qué ver |
|---|---|---|
| `minera@demo.com` | Minera | Tablero del proyecto Altos de Iglesia, listado de proveedores con veredictos y alertas de vencimiento |
| `proveedor@demo.com` | Proveedor | Empresa sin documentos. Subí los PDFs de `seed/demo-docs/servicios-andinos-del-sol-demo-srl/` y mirá cómo cambia el veredicto |
| `admin@demo.com` | Admin | Cola de revisión con documentos de baja confianza para corregir |

### Leer documentos con Claude

Por defecto se usa el extractor `Fake`, que reconoce los PDFs de demo por su hash. Para leer documentos reales con Claude:

```bash
export Extraction__Provider=Llm
export ANTHROPIC_API_KEY=...   # nunca va al repositorio
```

## Tests

```bash
dotnet test        # dominio, reglas, tablero e integración de la API (usa una base temporal que se borra al terminar)
cd web && npm run lint && npm run build
```

Los tests de integración levantan la API real contra PostgreSQL y cubren:

- login por rol;
- la carga completa de los 6 documentos;
- CUIT cruzado;
- revisión con auditoría;
- permisos (401, 403 y 404 para datos ajenos);
- duplicados;
- archivos que no son PDF aunque se llamen `.pdf`;
- inmutabilidad de las evaluaciones;
- importación de órdenes por CSV.

## Estructura

```
src/Arraigo.Domain          reglas puras: CUIT, documentos, validador, hechos de localidad
src/Arraigo.Application     casos de uso, tablero, importación CSV, puertos
src/Arraigo.Infrastructure  EF Core, Identity, Hangfire, RulesEngine, extractores, almacenamiento
src/Arraigo.Api             controllers REST /api/v1
rules/                      reglas legales versionadas (JSON)
seed/                       generador de datos y PDFs ficticios
web/                        frontend Next.js
docs/                       arquitectura, ADRs, normativa, diseño, guion del video
```
