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
- **Decisión:** `LlmDocumentExtractor` pide salida estructurada con un JSON Schema por tipo de documento. Los prompts y esquemas están versionados como recursos embebidos (`{Tipo}.v1.md`, `{Tipo}.v1.schema.json`). El proveedor del modelo es intercambiable (ADR-017); el valor por defecto es `claude-haiku-5-5`.
- **Rechazos:** si el modelo rechaza la solicitud (`FinishReason = ContentFilter`, que es como llega un `refusal` de Anthropic) o la respuesta no respeta el esquema, el documento pasa a `NeedsReview`. No se activa el `fallback` a otro modelo del lado del servidor: un documento que el modelo no quiso leer debería verlo una persona, y no otro modelo.
- **Consecuencia:** la demo y los tests usan `FakeDocumentExtractor` (`Extraction:Provider=Fake`), que no requiere API key ni tiene costo.

## ADR-012 · Hangfire con almacenamiento en PostgreSQL
- **Decisión:** el procesamiento de documentos y el control nocturno de vencimientos (3 AM, hora de San Juan) corren en Hangfire, sobre la misma base PostgreSQL. En los tests y en el seed se usa `Jobs:Mode=Inline`, que ejecuta el trabajo en el momento.
- **Consecuencia:** no hace falta Redis ni otro servicio. El panel `/hangfire` solo se expone en Development.

## ADR-013 · Sesión del frontend en cookie `HttpOnly`
- **Contexto:** guardar el JWT en `localStorage` lo exponía ante un eventual XSS.
- **Decisión:** la API emite el JWT en una cookie `HttpOnly` (`arraigo_token`, `SameSite=Lax` en local o configurable a `None` en cross-site HTTPS, `Secure` fuera de desarrollo) al hacer login o registro, expone `GET /api/v1/auth/me` para hidratar metadatos de sesión sin devolver el token y `POST /api/v1/auth/logout` para limpiar la cookie. El header `Authorization: Bearer` sigue soportado para Swagger y clientes API.
- **Consecuencia:** el JWT nunca es accesible desde `window.localStorage` ni `document.cookie` en el navegador. El frontend envía `credentials: "include"` y redirige a `/login?expirada=1` ante un 401.

## ADR-014 · El simulador re-evalúa con el mismo motor y no persiste nada
- **Contexto:** para anticipar el efecto de un cambio normativo hace falta evaluar a todos los proveedores con reglas que todavía no existen. Escribir esas evaluaciones rompería la inmutabilidad del historial.
- **Decisión:** `IRuleEvaluator` acepta un `RuleSetDefinition` arbitrario. El escenario es una versión existente con umbrales cambiados o reglas desactivadas; los parámetros viajan al motor en tiempo de ejecución, así que solo cambia el workflow compilado cuando cambian las expresiones. El impacto por proyecto clasifica las órdenes de los últimos 12 meses con el estado actual de cada proveedor en las dos columnas, para aislar el efecto de la regla.
- **Consecuencia:** el porcentaje "hoy" del simulador puede diferir del tablero, que usa el estado de cada proveedor en la fecha de cada orden. La pantalla lo aclara. Con 40 proveedores el cálculo tarda milisegundos; con miles convendría cachear los hechos por proveedor.

## ADR-015 · La brecha se calcula consultando al motor, no con fórmulas paralelas
- **Contexto:** decir "te faltan 4 empleados residentes" con una fórmula propia arriesga que el número no coincida con el veredicto (redondeo a dos decimales, `>=` contra `>`, cambios futuros en la expresión).
- **Decisión:** `LocalityGapCalculator` busca, con búsqueda binaria, la menor cantidad de altas o de domicilios actualizados que hace pasar la regla, evaluando el mismo `RuleSetDefinition` con hechos modificados. El documento del que depende cada regla y la acción sugerida viven en el JSON de reglas (`evidence`, `remedy`).
- **Consecuencia:** si cambia un umbral o una expresión, la brecha se ajusta sola. El supuesto es que el resultado es monótono en la cantidad de personas, lo que vale para reglas de mínimo.

## ADR-016 · Señales entre proveedores: alertas para una persona, solo para el administrador
- **Contexto:** cruzar nóminas y habilitaciones de distintas empresas detecta patrones de arraigo simulado, pero cada patrón tiene explicaciones legítimas (pluriempleo, parque industrial, una contratación real).
- **Decisión:** las señales nunca cambian una evaluación. Tienen prioridad alta, media o baja según cuánto podrían inflar el cumplimiento. Los umbrales están en `RiskSignals` (appsettings) y el mínimo de residentes se lee de la regla vigente. Solo el rol `Admin` las ve, porque la evidencia incluye CUIL de empleados de otras empresas (Ley 25.326 de datos personales).
- **Consecuencia:** se calculan en cada consulta sobre toda la población. Con decenas de miles de empleados convendría materializarlas en un job nocturno.

## ADR-017 · Extracción agnóstica del proveedor de IA (`IChatClient`)
- **Contexto:** el extractor usaba el SDK de Anthropic directamente. Quien adopte la herramienta puede tener contrato con otro proveedor, exigir que los documentos no salgan de su red, o querer comparar modelos por costo y precisión.
- **Decisión:** `LlmDocumentExtractor` depende de `IChatClient` (Microsoft.Extensions.AI), la abstracción estándar de .NET para modelos de lenguaje. El documento viaja como `DataContent` y el esquema como `ChatResponseFormat.ForJsonSchema`. `Extraction:Llm:Provider` elige el adaptador: `Anthropic` (SDK oficial) u `OpenAI`, que con `Extraction:Llm:Endpoint` cubre cualquier API compatible: Azure OpenAI, Gemini, Mistral, OpenRouter, o un modelo local con Ollama o LM Studio. `LlmProviderRequestTests` fija lo que cada adaptador manda por la red, sin conectarse.
- **Consecuencia:** cambiar de modelo es configuración, no código, y el extractor se prueba con un `IChatClient` falso. El modelo elegido tiene que aceptar PDF de entrada y JSON Schema de salida; muchos modelos locales solo aceptan imágenes. Se perdió el parámetro `effort` específico de Anthropic, que no tiene equivalente en la abstracción. Sumar otro proveedor nativo es agregar un caso en `LlmExtractorRegistration`.
