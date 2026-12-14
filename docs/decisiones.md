# Registro de decisiones técnicas

ADR cortos: contexto → decisión → consecuencia. Los más nuevos van abajo.

## ADR-001 · Sin Docker en desarrollo
- **Contexto:** la especificación pedía docker-compose con api, web, postgres y minio. El autor desarrolla en Windows y no quiere depender de Docker Desktop.
- **Decisión:** todo corre en local. PostgreSQL 17 instalado en la máquina y `scripts/dev.ps1` levanta API y web.
- **Consecuencia:** se agrega un paso de instalación al README. En CI, GitHub Actions usa su propio servicio de PostgreSQL.

## ADR-002 · Almacenamiento de archivos desacoplado (`Local` y `S3`)
- **Contexto:** en desarrollo local no se usa Docker/MinIO, pero en producción conviene guardar los PDFs fuera del volumen del contenedor.
- **Decisión:** `IFileStorage` tiene dos implementaciones seleccionadas por `Storage:Provider`: `LocalFileStorage` (`App_Data/files`, por defecto) y `S3FileStorage` (compatible con AWS S3, Cloudflare R2 y MinIO).
- **Consecuencia:** desarrollo y tests corren en disco sin dependencias externas; producción puede usar un bucket privado solo cambiando variables de entorno.

## ADR-003 · Tests de integración contra PostgreSQL local, sin Testcontainers
- **Contexto:** Testcontainers necesita Docker.
- **Decisión:** cada corrida de los tests de integración crea una base temporal `arraigo_test_<guid>` en el PostgreSQL indicado por `ConnectionStrings:Default` y la borra al terminar.
- **Consecuencia:** se usa PostgreSQL real, igual que con Testcontainers. Requiere un PostgreSQL disponible: en local, el instalado; en CI, el servicio del workflow.

## ADR-004 · Código en inglés, interfaz en español
- **Decisión:** clases, métodos y variables van en inglés (`Supplier`, `LocalityEvaluation`). Los términos argentinos sin traducción natural se dejan como están (`Cuit`, `F931`, `Repromin`, `Iibb`). Todo texto visible para el usuario, incluidos los mensajes de error, va en español.
- **Glosario:** Proveedor = `Supplier`, Minera = `MiningCompany`, Orden de compra = `PurchaseOrder`, Evaluación de localidad = `LocalityEvaluation`, Snapshot de nómina = `PayrollSnapshot`, Proyecto minero = `MiningProject`, Habilitación = `SiteLicense`, DDJJ de nómina = `PayrollDeclaration`.

## ADR-005 · Versiones de paquetes alineadas a .NET 10
- **Contexto:** varios paquetes ya publicaron versiones 11.x que requieren .NET 11 o traen `System.Text.Json` 11.0.0, que tiene vulnerabilidades conocidas.
- **Decisión:** se fijan versiones 10.x (EF Core 10, Npgsql 10, Serilog.AspNetCore 10, Swashbuckle 10). Se fuerzan `Newtonsoft.Json` 13.0.4 y `Microsoft.Bcl.Cryptography` 10.0.16 para cerrar las vulnerabilidades transitivas que trae RulesEngine.

## ADR-006 · FluentAssertions 7.x
- **Contexto:** desde la versión 8, FluentAssertions tiene licencia comercial.
- **Decisión:** se fija la 7.2.0 (Apache 2.0).

## ADR-007 · OpenAPI nativo + Swagger UI
- **Decisión:** el documento OpenAPI se genera con `Microsoft.AspNetCore.OpenApi` (nativo de .NET 10) en `/openapi/v1.json` y se muestra con Swagger UI en `/swagger`. El frontend genera su cliente tipado desde ese mismo documento con `openapi-typescript`.

## ADR-008 · UI: shadcn/ui + lucide
- **Decisión:** componentes de shadcn/ui (Radix + Tailwind, copiados al repo, sin dependencia de un kit de UI cerrado) e íconos lucide de trazo fino. La estética es sobria, pensada como herramienta de trabajo B2B.

## ADR-009 · `IAppDbContext` en Application, sin repositorios
- **Contexto:** los casos de uso consultan datos de varias formas (filtros, proyecciones, paginado). Un repositorio por entidad termina copiando la API de EF Core.
- **Decisión:** Application define `IAppDbContext`, que expone los `DbSet`, y referencia EF Core. Infrastructure lo implementa con `ArraigoDbContext`. Tampoco se usa MediatR: cada caso de uso es un servicio con métodos explícitos.
- **Consecuencia:** Application depende de EF Core (no de Npgsql). Las reglas de negocio puras (validador de documentos, hechos de localidad, cálculo del tablero) viven en clases sin dependencias y se testean sin base de datos.

## ADR-010 · Reglas en archivos JSON versionados, no en una tabla
- **Contexto:** la especificación sugería una entidad `ConjuntoReglas` en la base.
- **Decisión:** las reglas viven en `rules/{regimen}/v{fecha}.json`, dentro del repositorio. Se cargan al iniciar y se elige la versión vigente según la fecha de referencia. Cada evaluación guarda el nombre de la versión que usó.
- **Consecuencia:** cada cambio de umbral pasa por un pull request con revisión e historial en git, que es lo que se espera de una regla legal. Para cambiar un umbral sin desplegar haría falta guardar los JSON en la base y agregar una pantalla de edición, y eso queda fuera del MVP.

## ADR-011 · Extractor LLM: salida estructurada y rechazos a revisión manual
- **Decisión:** `LlmDocumentExtractor` usa el SDK oficial de Anthropic (`Anthropic` 13.20.0) con `claude-haiku-5-5`, esfuerzo `low` y salida estructurada con un JSON Schema por tipo de documento. Los prompts y esquemas están versionados como recursos embebidos (`{Tipo}.v1.md`, `{Tipo}.v1.schema.json`). La API key se lee de `ANTHROPIC_API_KEY`.
- **Rechazos:** si el modelo rechaza la solicitud (`stop_reason = refusal`) o la respuesta no respeta el esquema, el documento pasa a `NeedsReview`. No se activa el `fallback` a otro modelo del lado del servidor: un documento que el modelo no quiso leer debería verlo una persona, y no otro modelo.
- **Consecuencia:** la demo y los tests usan `FakeDocumentExtractor` (`Extraction:Provider=Fake`), que no requiere API key ni tiene costo.

## ADR-012 · Hangfire con almacenamiento en PostgreSQL
- **Decisión:** el procesamiento de documentos y el control nocturno de vencimientos (3 AM, hora de San Juan) corren en Hangfire, sobre la misma base PostgreSQL. En los tests y en el seed se usa `Jobs:Mode=Inline`, que ejecuta el trabajo en el momento.
- **Consecuencia:** no hace falta Redis ni otro servicio. El panel `/hangfire` solo se expone en Development.

## ADR-013 · Sesión del frontend en cookie `HttpOnly`
- **Contexto:** guardar el JWT en `localStorage` lo exponía ante un eventual XSS.
- **Decisión:** la API emite el JWT en una cookie `HttpOnly` (`arraigo_token`, `SameSite=Lax` en local o configurable a `None` en cross-site HTTPS, `Secure` fuera de desarrollo) al hacer login o registro, expone `GET /api/v1/auth/me` para hidratar metadatos de sesión sin devolver el token y `POST /api/v1/auth/logout` para limpiar la cookie. El header `Authorization: Bearer` sigue soportado para Swagger y clientes API.
- **Consecuencia:** el JWT nunca es accesible desde `window.localStorage` ni `document.cookie` en el navegador. El frontend envía `credentials: "include"` y redirige a `/login?expirada=1` ante un 401.
