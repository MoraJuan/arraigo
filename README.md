<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/logo-dark.svg">
  <img src="docs/img/logo-light.svg" alt="Arraigo" width="260">
</picture>

### Precalificación de proveedores mineros locales, leída por IA y evaluada con reglas que se pueden auditar.

Lee la documentación de cada proveedor con Claude, cruza los datos entre documentos y decide si califica como **proveedor local** según la **Ley 2827-M de San Juan** y el **RIGI**, explicando el motivo de cada veredicto.

[![CI](https://github.com/MoraJuan/arraigo/actions/workflows/ci.yml/badge.svg)](https://github.com/MoraJuan/arraigo/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?logo=nextdotjs&logoColor=white)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![Claude](https://img.shields.io/badge/IA-Claude-C2410C)
![Tests](https://img.shields.io/badge/tests-140-15803D)
[![Licencia MIT](https://img.shields.io/badge/licencia-MIT-7A746B)](LICENSE)

[Cómo funciona](#cómo-funciona) ·
[Recorrido](#recorrido) ·
[Correrlo en local](#correrlo-en-local) ·
[Arquitectura](docs/arquitectura.md) ·
[Decisiones (ADRs)](docs/decisiones.md) ·
[Normativa](docs/normativa.md)

</div>

<br>

<a href="docs/img/demo/arraigo-resumen.mp4">
  <img src="docs/img/demo/recorrido.gif" alt="Recorrido de 40 segundos: el proveedor sube sus papeles, la IA los lee, el veredicto explica qué falta, la minera mide su compra local, señales de fachada, simulador normativo y revisión humana">
</a>

<p align="center"><a href="docs/img/demo/arraigo-resumen.mp4"><b>▶ Ver el video con sonido (40 s)</b></a> · <a href="#recorrido">Recorrido paso a paso</a></p>

> [!NOTE]
> Proyecto de portfolio. Las empresas, CUIT y documentos son **ficticios** y llevan la marca "DOCUMENTO FICTICIO – DEMO". Los umbrales legales no se cotejaron con el Boletín Oficial ([detalle](docs/normativa.md)). Nada de esto es asesoramiento legal.

## El problema

Un proyecto minero en San Juan tiene que demostrar qué parte de sus compras va a proveedores locales. La dificultad es que "local" significa cosas distintas según la norma:

| Régimen | Qué pide para ser "local" |
|---|---|
| **RIGI** (Régimen de Incentivo para Grandes Inversiones, nacional) | Domicilio en Argentina. |
| **Ley 2827-M** (San Juan) | Arraigo real en la provincia: inscripción en el registro de proveedores mineros (RE.PRO.MIN.), un establecimiento habilitado en San Juan, Ingresos Brutos tributado en la provincia, **≥ 80 %** de empleados residentes y **≥ 51 %** de capital local. |

Un mismo proveedor puede cumplir el RIGI y no la ley provincial. Para saberlo, alguien revisa a mano la constancia de ARCA, el formulario F.931 de cargas sociales, la nómina, el certificado de la ART, la constancia de Ingresos Brutos y la habilitación municipal, y compara los datos entre sí. Con 40 proveedores, eso son 240 documentos que además vencen.

## Cómo funciona

```mermaid
flowchart LR
    A["Proveedor sube<br/>6 documentos"] --> B["Claude extrae los campos<br/>(salida estructurada con JSON Schema)"]
    B -->|confianza baja| R["Cola de revisión<br/>humana"]
    R --> C
    B --> C["Validación cruzada<br/>CUIT · nómina vs F.931 · ART · vencimientos"]
    C --> D["Motor de reglas<br/>rules/*.json versionadas"]
    D --> E["Veredicto por régimen<br/>con el motivo de cada regla"]
    E --> F["Tablero de la minera<br/>% local vs meta del proyecto"]
```

1. **Lectura.** Cada documento pasa por un extractor con un prompt y un JSON Schema propios. Si el modelo duda (confianza baja en un campo crítico) o la salida no valida dos veces, el documento va a revisión manual en vez de adivinar.
2. **Coherencia.** El validador comprueba que el CUIT sea el mismo en los seis documentos, que la nómina declarada coincida con el F.931, que la ART cubra a todos los empleados y que nada esté vencido. Un documento con errores no aporta datos a la evaluación.
3. **Reglas.** Los umbrales viven en archivos JSON versionados por fecha de vigencia (`rules/sanjuan-2827m/v2026-12-02.json`), no en el código. Cambiar la ley es agregar un archivo.
4. **Veredicto.** Cada regla devuelve el valor observado contra el requerido: *"64 % de empleados residentes en San Juan (mínimo 80 %)"*. Las evaluaciones son inmutables, así que el tablero calcula cada orden de compra con la evaluación que estaba vigente en su fecha.

## Recorrido

Los GIFs son la app real con los datos de demo. Debajo de cada uno hay una captura fija, en modo claro u oscuro según tu GitHub.

### 1. El proveedor sube sus papeles

Arrastra los seis documentos al expediente. Cada uno entra a una cola y se procesa en segundo plano; el contador muestra cuántos van.

<img src="docs/img/demo/carga.gif" alt="El proveedor sube sus documentos y el contador del expediente va sumando los cargados">

### 2. Cada dato extraído muestra su origen y su confianza

El documento original a la izquierda y los campos que leyó la IA a la derecha, con el porcentaje de confianza y si el campo es crítico para alguna regla.

<img src="docs/img/demo/lectura.gif" alt="Vista dividida: PDF de la DDJJ de nómina y campos extraídos por IA con 98% de confianza">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/extraction-dark.png">
  <img src="docs/img/screenshots/extraction-light.png" alt="Vista dividida: PDF original y campos extraídos por IA con su confianza">
</picture>

</details>

### 3. El veredicto explica por qué, y cuánto falta

Una tarjeta por régimen y una fila por requisito, con la barra del valor observado y la marca de la meta. En el GIF, el proveedor cumple el RIGI pero no la ley provincial: tiene 2 de 25 empleados residentes en San Juan, y la app calcula que le faltan 90 altas o que 18 personas acrediten domicilio.

<img src="docs/img/demo/veredicto.gif" alt="Regímenes del proveedor: qué le falta para ser local en San Juan y tarjetas No cumple / Cumple">

<details>
<summary>Captura fija: otro proveedor, con la habilitación vencida</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/verdict-dark.png">
  <img src="docs/img/screenshots/verdict-light.png" alt="Ficha de proveedor con veredicto No cumple para Local San Juan y Cumple para RIGI">
</picture>

</details>

### 4. Una persona corrige lo que la IA no pudo leer bien

Los documentos con baja confianza llegan a una cola de revisión. El administrador corrige el campo marcado, aprueba o rechaza, y la corrección queda en la auditoría y dispara una reevaluación.

<img src="docs/img/demo/revision.gif" alt="Revisión humana: el campo Período marcado con 58% de confianza se revisa y se aprueba">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/review-dark.png">
  <img src="docs/img/screenshots/review-light.png" alt="Pantalla de revisión con un campo de baja confianza resaltado para corregir">
</picture>

</details>

### 5. La minera mide su compra local contra la meta

El tablero calcula el porcentaje de compra local de cada proyecto por régimen (San Juan, RIGI y empleo provincial), lo compara con la meta y lista los proveedores que la bajan.

<img src="docs/img/demo/tablero.gif" alt="Tablero de la minera: compras San Juan 53,8% contra meta 60%, RIGI 87,4% contra 20%, evolución mensual y ficha de un proveedor">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/dashboard-dark.png">
  <img src="docs/img/screenshots/dashboard-light.png" alt="Tablero de la minera: porcentaje de compras locales por régimen contra la meta del proyecto">
</picture>

</details>

## Más allá del veredicto

Un registro de proveedores responde si una empresa califica hoy. Arraigo además usa los mismos documentos y el mismo motor de reglas para responder tres preguntas que llegan después.

### ¿Qué le falta para ser local, y cuánto margen tiene si ya lo es?

Para cada regla, la ficha del proveedor dice qué documento falta o venció, o cuántas personas o puntos de capital faltan. Los números salen de probar el propio motor de reglas con hechos modificados (búsqueda binaria sobre la nómina), no de una fórmula aparte, así que siempre coinciden con el veredicto. Si el proveedor ya cumple, muestra cuánto aguanta: *"Un alta con domicilio fuera de San Juan lo deja por debajo del mínimo. Admite hasta 1 baja de personal residente."*

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/gap-dark.png">
  <img src="docs/img/screenshots/gap-light.png" alt="Panel 'Qué le falta para ser local' con el margen de cada regla y una señal de personal compartido debajo">
</picture>

### ¿Hay proveedores que parecen locales sin serlo?

La pantalla de señales cruza los documentos de todos los proveedores:

- el mismo CUIL en la nómina de dos empresas, sobre todo si una lo declara residente en San Juan y la otra en Mendoza (la señal calcula cómo quedaría el porcentaje sin esas personas);
- varias habilitaciones con el mismo domicilio, normalizado ("N° 1250" y "1250" son la misma dirección);
- saltos de residentes entre dos meses de nómina que cruzan el mínimo legal con la misma dotación, es decir, por domicilios declarados de nuevo y no por altas.

Una señal no cambia ningún veredicto. Indica dónde conviene que una persona mire, y solo la ve el administrador porque expone CUIL de empleados de otras empresas.

<img src="docs/img/demo/senales.gif" alt="Señales a revisar: se abre la evidencia de personal compartido con 4 CUIL declarados en dos empresas">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/signals-dark.png">
  <img src="docs/img/screenshots/signals-light.png" alt="Señales a revisar: personal compartido con evidencia por CUIL, domicilio compartido y saltos de residentes">
</picture>

</details>

### ¿Qué pasa si cambia la norma?

El simulador toma una versión de las reglas, cambia umbrales o desactiva reglas, y re-evalúa a los 40 proveedores con los mismos hechos. Muestra quién pierde o gana la condición, por qué regla, y cuánto se mueve el porcentaje de compra local de cada proyecto en los últimos 12 meses. También compara versiones: partir del RIGI anterior al Decreto 1366/2026 muestra qué proveedores quedarían afuera si se volviera a exigir capital nacional. No guarda nada.

<img src="docs/img/demo/simulador.gif" alt="Simulador normativo: subir el mínimo de residentes a 85% deja 18 de 20 proveedores locales, y comparar con el RIGI anterior saca a 2 de 39">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/simulator-dark.png">
  <img src="docs/img/screenshots/simulator-light.png" alt="Simulador normativo: mínimo de residentes en 85%, 2 proveedores pierden la condición y el compre local de cada proyecto baja">
</picture>

</details>

<details>
<summary><b>Más pantallas</b>: listado de proveedores y carga de documentos</summary>

<br>

**Proveedores de la minera**, con el estado por régimen, las validaciones pendientes y el próximo vencimiento.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/suppliers-dark.png">
  <img src="docs/img/screenshots/suppliers-light.png" alt="Listado de 40 proveedores con badges SJ y RIGI">
</picture>

**Expediente del proveedor**, donde sube los seis documentos requeridos.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/upload-dark.png">
  <img src="docs/img/screenshots/upload-light.png" alt="Expediente del proveedor con los seis documentos requeridos y la zona de carga">
</picture>

</details>

## Correrlo en local

Necesitás **.NET 10 SDK**, **Node 22+** y **PostgreSQL 17** escuchando en `localhost:5432` con usuario y contraseña `postgres` (o cambiá `ConnectionStrings__Default`). No hace falta Docker.

```bash
# 1. Base de datos con datos de demo: 40 proveedores, 2 proyectos, 600 órdenes de compra
dotnet run --project seed

# 2. API en http://localhost:5200 (Swagger en /swagger)
dotnet run --project src/Arraigo.Api --launch-profile http

# 3. Web en http://localhost:3000
cd web && npm install && npm run dev
```

En Windows, `scripts/dev.ps1` levanta la API y la web juntas.

### Usuarios de demo

Todos usan la contraseña `Demo1234!`.

| Usuario | Rol | Qué mirar |
|---|---|---|
| `minera@demo.com` | Minera | Tablero del proyecto Altos de Iglesia, proveedores con sus veredictos, alertas de vencimiento, importación de órdenes por CSV |
| `proveedor@demo.com` | Proveedor | Empresa sin documentos. Subí los PDFs de `seed/demo-docs/servicios-andinos-del-sol-demo-srl/` y mirá cómo cambia el veredicto |
| `admin@demo.com` | Admin | Cola de revisión, señales a revisar, simulador normativo, reglas vigentes y auditoría |

### Leer documentos reales con Claude

Por defecto corre el extractor `Fake`, que reconoce los PDFs de demo por su hash y no necesita clave. Para usar Claude:

```bash
export Extraction__Provider=Llm
export ANTHROPIC_API_KEY=...   # nunca va al repositorio
```

## Arquitectura

Arquitectura en capas: el dominio no depende de nada y la infraestructura implementa los puertos que define la aplicación.

```mermaid
flowchart LR
    web["web · Next.js"] -->|"REST + cookie HttpOnly<br/>/api/v1"| api["Arraigo.Api"]
    api --> app["Arraigo.Application<br/>casos de uso · puertos"]
    app --> dom["Arraigo.Domain<br/>CUIT · validador · hechos de localidad"]
    infra["Arraigo.Infrastructure"] -. implementa .-> app
    infra --> pg[("PostgreSQL<br/>datos + Hangfire")]
    infra --> s3[("Disco local o S3")]
    infra --> rules[["rules/*.json"]]
    infra --> claude(["Claude API"])
```

| Capa | Tecnología |
|---|---|
| Backend | ASP.NET Core (.NET 10), EF Core + PostgreSQL, Identity, Hangfire, Microsoft RulesEngine, QuestPDF, Serilog |
| IA | SDK oficial de Anthropic (`claude-haiku-5-5`) con salida estructurada, detrás de `IDocumentExtractor` |
| Frontend | Next.js 16, React 19, TypeScript, Tailwind 4, shadcn/ui, cliente tipado generado desde OpenAPI |
| Calidad | xUnit + FluentAssertions, tests de integración contra PostgreSQL real, `dotnet format`, ESLint + Prettier, GitHub Actions |

El flujo completo de un documento, el modelo de seguridad y las decisiones de diseño están en [docs/arquitectura.md](docs/arquitectura.md).

### Decisiones que vale la pena mirar

- **Las reglas legales son datos.** Versionadas por fecha de vigencia, con su fuente documentada en [normativa.md](docs/normativa.md). ([ADR-010](docs/decisiones.md))
- **Las evaluaciones no se modifican nunca.** El `DbContext` lanza una excepción si alguien intenta editar o borrar una, así que cambiar una regla no reescribe el historial del tablero.
- **La IA no decide sola.** Un rechazo del modelo, un esquema inválido o un campo crítico con baja confianza terminan en revisión humana. ([ADR-011](docs/decisiones.md))
- **Los logs no llevan datos personales.** Se registran ids y estados, nunca el contenido extraído.
- **El archivo se valida por su contenido**, con magic bytes y SHA-256 para detectar duplicados, no por la extensión.

Las 16 decisiones con su contexto y alternativas descartadas están en [docs/decisiones.md](docs/decisiones.md).

## Tests

```bash
dotnet test                         # dominio, reglas, tablero e integración de la API
cd web && npm run lint && npm run build
```

Los tests de integración levantan la API real contra una base PostgreSQL temporal que se borra al terminar. Cubren login por rol, la carga completa de los 6 documentos, CUIT cruzado, revisión con auditoría, permisos (401, 403 y 404 para datos ajenos), duplicados, archivos que no son PDF aunque se llamen `.pdf`, inmutabilidad de las evaluaciones, importación de órdenes por CSV, brecha por régimen, señales entre proveedores y simulación sin efectos sobre las evaluaciones guardadas. CI corre todo en cada push contra un servicio de PostgreSQL 17.

## Estructura del repositorio

```
src/Arraigo.Domain          reglas puras: CUIT, documentos, validador, hechos de localidad
src/Arraigo.Application     casos de uso, tablero, importación CSV, puertos
src/Arraigo.Infrastructure  EF Core, Identity, Hangfire, RulesEngine, extractores, almacenamiento
src/Arraigo.Api             controllers REST /api/v1
rules/                      reglas legales versionadas (JSON)
seed/                       generador de datos y PDFs ficticios
web/                        frontend Next.js
docs/                       arquitectura, ADRs, normativa, diseño, deploy
```

## Estado

- [x] Lectura de los 6 tipos de documento con Claude y extractor simulado para la demo
- [x] Validación cruzada, motor de reglas versionado y veredictos explicados
- [x] Tablero por régimen con exportación a CSV y PDF, alertas de vencimiento, importación de órdenes
- [x] Cola de revisión humana con auditoría
- [ ] Deploy público en Railway ([pasos](docs/deploy.md))
- [ ] Cotejar los umbrales marcados "a verificar" con el texto oficial de la ley

## Licencia

[MIT](LICENSE)
