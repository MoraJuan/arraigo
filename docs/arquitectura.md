# Arquitectura

## Capas

```mermaid
flowchart LR
    web["web/ · Next.js<br/>(proveedor · minera · admin)"] -->|"REST + JWT<br/>/api/v1"| api

    subgraph backend["Backend .NET 10"]
        api["Arraigo.Api<br/>controllers · auth · rate limiting<br/>ProblemDetails · OpenAPI"]
        app["Arraigo.Application<br/>casos de uso · DTOs<br/>tablero · importación CSV"]
        dom["Arraigo.Domain<br/>CUIT · documentos · validador<br/>hechos de localidad"]
        infra["Arraigo.Infrastructure<br/>EF Core · Identity · Hangfire<br/>RulesEngine · extractores · disco"]
        api --> app --> dom
        infra --> app
        api -. "DI" .-> infra
    end

    infra --> pg[("PostgreSQL<br/>datos + Hangfire")]
    infra --> files[("App_Data/files")]
    infra --> rules[["rules/*.json<br/>versionadas"]]
    infra -->|"Extraction:Provider=Llm"| llm(["Modelo de IA<br/>Anthropic u OpenAI-compatible"])
```

- **Domain** no depende de nada. Contiene las reglas que no cambian con la tecnología: el dígito verificador del CUIT, el vencimiento de cada documento, las validaciones cruzadas (`CUIT_NO_COINCIDE`, `NOMINA_NO_COINCIDE` y las demás) y la construcción de los *hechos de localidad*, es decir, qué se puede afirmar de un proveedor a partir de sus documentos confiables.
- **Application** orquesta los casos de uso y define los puertos (`IDocumentExtractor`, `IRuleEvaluator`, `IFileStorage`, `IRepromin`, `IBackgroundJobs`).
- **Infrastructure** implementa esos puertos.
- **Api** es una capa delgada: autentica, autoriza por rol y traduce las excepciones a ProblemDetails en español.

## Flujo de un documento

```mermaid
sequenceDiagram
    actor P as Proveedor
    participant API
    participant J as Hangfire
    participant X as IDocumentExtractor
    participant V as DocumentValidator
    participant R as RulesEngine
    participant DB as PostgreSQL

    P->>API: POST /me/documentos (PDF/JPG/PNG ≤ 10 MB)
    API->>API: MIME real (magic bytes) + SHA-256 (duplicado → 409)
    API->>DB: Document(Pending)
    API->>J: encolar
    API-->>P: 201 Created
    J->>X: extraer (Fake o modelo de IA)
    alt esquema inválido dos veces, o rechazo del modelo
        J->>DB: NeedsReview
    else ok
        J->>V: validar todos los documentos del proveedor
        V-->>J: hallazgos → Validated / Observed / NeedsReview
        J->>DB: snapshot de nómina
        J->>R: hechos de localidad × reglas vigentes (San Juan y RIGI)
        R-->>J: veredicto + motivo por regla
        J->>DB: LocalityEvaluation (solo se agrega)
    end
```

## Decisiones clave

- **Las reglas son datos.** Los umbrales legales están en `rules/`, no en el código (ver [normativa.md](normativa.md) y ADR-010).
- **Las evaluaciones son inmutables.** `ArraigoDbContext` lanza una excepción si se intenta modificar o borrar una. El tablero calcula cada orden de compra con la evaluación vigente en su fecha, así que un cambio de reglas no reescribe el pasado.
- **Solo cuentan los documentos confiables.** Un documento vencido, con un error de coherencia o pendiente de revisión no aporta hechos.
- **Los logs no llevan contenido.** Solo se registran ids y estados, nunca datos extraídos.
- **Brecha, señales y simulador no escriben nada.** Los tres reconstruyen los hechos desde los documentos guardados (`SupplierFactsLoader`) y consultan el mismo `IRuleEvaluator` que la evaluación real (ADR-014 a 016).
- **Hay un extractor intercambiable.** `Fake` (por hash del archivo) sirve para la demo y los tests, y `Llm` habla con cualquier modelo a través de `IChatClient` (Microsoft.Extensions.AI), con salida estructurada. El proveedor se elige por configuración: Anthropic, o cualquier API compatible con OpenAI (ADR-011 y ADR-017).

## Seguridad

| Control | Dónde |
|---|---|
| JWT con rol (`Proveedor`, `Minera`, `Admin`) y `org_id` | `AuthService`, `[Authorize(Roles=…)]` |
| Propiedad del dato: un proveedor solo ve lo suyo, una minera solo sus proyectos (si no, 404) | Servicios de Application |
| Bloqueo de cuenta tras intentos fallidos | ASP.NET Identity |
| Rate limiting de login y carga de documentos | `Program.cs` (`RateLimits:*`) |
| Tipo de archivo por magic bytes, nombre saneado, sin path traversal | `FileInspector`, `LocalFileStorage` |
| Auditoría de correcciones, rechazos y reevaluaciones | Tabla `audit_log` |
| Secretos por variable de entorno | `.env.example` |
