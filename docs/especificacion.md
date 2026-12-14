# Especificación de Arraigo

Plataforma de precalificación de proveedores mineros con lectura de documentos por IA y evaluación de "proveedor local" según la normativa de San Juan y el RIGI. Es un proyecto de portfolio y todos los datos son ficticios.

Las desviaciones respecto de esta especificación están registradas en [decisiones.md](decisiones.md).

## 1. Problema
Las mineras de San Juan tienen que demostrar cuánto le compran a proveedores "locales", y hay dos definiciones distintas:
- **RIGI (nacional):** alcanza con domicilio o residencia en Argentina (Decreto 1366/2026).
- **Ley provincial 2827-M (San Juan), reglamentada por el Decreto 10/2026:** exige arraigo real en la provincia (domicilio operativo, tributar en San Juan, alto porcentaje de empleados sanjuaninos).

El sistema recibe la documentación del proveedor, la lee con IA, valida que sea coherente y dice, con el motivo, si el proveedor es local para cada régimen.

**Reglas de oro:** datos ficticios marcados "DOCUMENTO FICTICIO – DEMO", reglas legales configurables en JSON versionado (nunca escritas en el código) y simple y terminado antes que grande y a medias.

## 2. Alcance
Dentro: (1) documentos con IA, (2) motor de reglas, (3) tablero de la minera.
Fuera: integración real con ARCA o RE.PRO.MIN. (se simulan), simulador de adjudicaciones, crédito fiscal, subcontratistas, pagos, multi-idioma, app móvil, antivirus y OCR propio.

## 3. Modelo de dominio
- **Organization** (TPH): `MiningCompany` | `Supplier`. Tiene `LegalName`, `Cuit` (value object con dígito verificador) y `CreatedAt`.
- **Supplier**: domicilio fiscal, domicilio operativo (con tipo: taller, depósito, oficina o ninguno), jurisdicción de IIBB, categoría (industrial, comercial o servicios), % de capital sanjuanino declarado, % de capital nacional declarado y estado en RE.PRO.MIN. (mock).
- **Document**: tipo, archivo, hash SHA-256, estado (`Pending → Processing → Extracted → Validated | Observed | NeedsReview | Rejected`), datos extraídos (JSON), confianza por campo, vencimiento y hallazgos de validación.
- **PayrollSnapshot**: período, total de empleados, residentes en San Juan y empleados por departamento.
- **MiningProject**: minera, nombre, departamento y si está adherido al RIGI.
- **PurchaseOrder**: proyecto, proveedor, fecha, monto, moneda y tipo (bien, obra o servicio).
- **LocalityEvaluation** (inmutable, solo se agregan registros): régimen, versión de reglas, fecha de referencia, si es local, motivos por regla y documentos usados.

### Tipos de documento
| Tipo | Campos | Vence |
|---|---|---|
| ConstanciaArca | CUIT, razón social, domicilio fiscal, actividades, fecha de emisión | 30 días desde la emisión (configurable) |
| F931 | CUIT, período, empleados | Mensual |
| DdjjNomina | CUIT, período, empleados con departamento y provincia de residencia | Mensual |
| CertificadoArt | CUIT, aseguradora, vigencia desde/hasta, trabajadores cubiertos | Fecha "hasta" |
| ConstanciaIIBB | CUIT, régimen (local o Convenio Multilateral), jurisdicción sede, fecha de emisión | Anual (configurable) |
| HabilitacionEstablecimiento | CUIT, domicilio, tipo, municipio, vencimiento | Fecha de vencimiento |

## 4. Reglas
### 4.1 Coherencia documental
| Código | Regla | Severidad |
|---|---|---|
| CUIT_NO_COINCIDE | Mismo CUIT en todos los documentos | Error |
| CUIT_INVALIDO | Dígito verificador correcto | Error |
| DOC_VENCIDO | Ningún documento vencido a la fecha de referencia | Error |
| DOC_POR_VENCER | Vence en 15 días o menos | Advertencia |
| NOMINA_NO_COINCIDE | DDJJ = F.931 del mismo período (tolerancia configurable, 0 por defecto) | Error |
| ART_INSUFICIENTE | Cubiertos por la ART ≥ empleados del F.931 | Error |
| PERIODO_DESACTUALIZADO | F.931 y DDJJ del último período cerrado o del anterior | Advertencia |
| BAJA_CONFIANZA_IA | Campo crítico con confianza < 0,8 → `NeedsReview` | Advertencia |

### 4.2 San Juan (Ley 2827-M + Decreto 10/2026), valores a verificar
Inscripción vigente en RE.PRO.MIN., establecimiento real en San Juan, IIBB en San Juan, ≥ 80% de empleados residentes y ≥ 51% de capital sanjuanino. Atributos informativos: proveedor de comunidad (departamento del proyecto) y categoría. Metas del proyecto: 60% de compras locales y 80% de empleo local.

### 4.3 RIGI (Ley 27.742 + Decreto 1366/2026)
Domicilio en Argentina. Desde el Decreto 1366/2026 no se exige capital nacional. Meta: ≥ 20% del monto de bienes y obras a proveedores locales (los servicios no entran en el denominador).

### 4.4 Implementación
JSON con formato de Microsoft RulesEngine en `rules/{regimen}/v{fecha}.json`. Se usa la versión vigente a la fecha de referencia, se guarda el resultado de cada regla, las evaluaciones nunca se pisan y los mensajes van en lenguaje claro.

## 5. Lectura de documentos con IA
Carga (PDF, JPG o PNG, máx. 10 MB) → almacenamiento y hash (rechaza duplicados) → job de Hangfire → `IDocumentExtractor` → validación del esquema (un reintento y después `NeedsReview`) → validaciones 4.1 → snapshot de nómina → nueva evaluación en ambos regímenes. El extractor `Llm` usa prompts versionados y el `Fake` lee el `*.extraction.json` del documento de demo. Nunca se registra en logs el contenido de los documentos. El admin corrige los campos con auditoría.

## 6. API (`/api/v1`)
Auth: `POST /auth/login`, `POST /auth/register-proveedor`.
Proveedor: `GET|PUT /me/proveedor`, `POST|GET /me/documentos`, `GET /me/documentos/{id}`, `GET /me/evaluaciones`.
Minera: `GET /proyectos`, `GET /proyectos/{id}/tablero`, `GET /proveedores` (filtros y paginado), `GET /proveedores/{id}`, `GET /proyectos/{id}/ordenes`, `POST /proyectos/{id}/ordenes/import` (CSV), `GET /alertas/vencimientos`.
Admin: `GET /revision/documentos`, `PUT /revision/documentos/{id}`, `GET /reglas`, `GET /reglas/{regimen}/{version}`, `POST /proveedores/{id}/reevaluar`.

Tablero: % compras San Juan (sobre el total), % RIGI (solo bienes y obras), empleo local estimado (último snapshot de los proveedores con órdenes) y cortes por proveedor, categoría y departamento. Cada orden usa la evaluación vigente a su fecha.

## 7. Frontend
Proveedor: Mi empresa, Mis documentos y Mi estado. Minera: Tablero, Proveedores, Detalle de proveedor y Alertas. Admin: Cola de revisión. UI sobria, en español, con estados de carga y de error.

## 8. Seed
1 minera ("Minera Demo Cordillera S.A.") con 2 proyectos: Altos de Iglesia (RIGI) y Valle Jáchal (sin RIGI). 40 proveedores: 15 locales San Juan, 8 solo RIGI, 5 de fachada, 6 con vencimientos, 4 con inconsistencias y 2 de baja confianza. 600 órdenes en 12 meses, PDFs con QuestPDF y usuarios `proveedor@demo`, `minera@demo` y `admin@demo`.

## 9. Pruebas, seguridad y entrega
xUnit, FluentAssertions y PostgreSQL real. Autorización por rol y por propiedad del dato, validación de MIME real, rate limiting, secretos por variables de entorno, `AuditLog` y analizadores. Deploy en Railway, README y video de 2 minutos.
