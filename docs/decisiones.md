# Registro de decisiones técnicas

ADR cortos: contexto → decisión → consecuencia. Los más nuevos van abajo.

## ADR-001 · Sin Docker en desarrollo
- **Contexto:** la especificación pedía docker-compose con api, web, postgres y minio. El autor desarrolla en Windows y no quiere depender de Docker Desktop.
- **Decisión:** todo corre en local. PostgreSQL 17 instalado en la máquina y `scripts/dev.ps1` levanta API y web.
- **Consecuencia:** se agrega un paso de instalación al README. En CI, GitHub Actions usa su propio servicio de PostgreSQL.

## ADR-002 · Almacenamiento de archivos solo en disco (sin MinIO)
- **Contexto:** MinIO solo tenía sentido dentro de docker-compose.
- **Decisión:** `IFileStorage` tiene una sola implementación, `LocalFileStorage` (carpeta `App_Data/files`).
- **Consecuencia:** para sumar S3 o MinIO alcanza con una nueva implementación de `IFileStorage`, sin tocar el resto del código.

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
