<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/logo-dark.svg">
  <img src="docs/img/logo-light.svg" alt="Arraigo" width="260">
</picture>

### Acreditación de proveedores locales para proyectos mineros

Arraigo lee la documentación fiscal, laboral y de habilitación de cada proveedor con IA, cruza los datos entre documentos y decide con un motor de reglas versionado si el proveedor es **local** según la **Ley 2827-M de San Juan** y el **RIGI**. Cada veredicto muestra el valor observado, el umbral exigido y la versión de la norma que lo produjo.

[![CI](https://github.com/MoraJuan/arraigo/actions/workflows/ci.yml/badge.svg)](https://github.com/MoraJuan/arraigo/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?logo=nextdotjs&logoColor=white)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![IA: cualquier modelo](https://img.shields.io/badge/IA-Anthropic%20%C2%B7%20OpenAI%20%C2%B7%20Ollama-C2410C)
![Tests](https://img.shields.io/badge/tests-149-15803D)
[![Licencia MIT](https://img.shields.io/badge/licencia-MIT-7A746B)](LICENSE)

[Cómo funciona](#cómo-funciona) ·
[El producto](#el-producto) ·
[Ingeniería](#ingeniería) ·
[Ejecutar en local](#ejecutar-en-local) ·
[ADRs](docs/decisiones.md) ·
[Normativa](docs/normativa.md)

</div>

<br>

<a href="docs/img/demo/arraigo-resumen.mp4">
  <img src="docs/img/demo/recorrido.gif" alt="Recorrido de 40 segundos: el proveedor carga su documentación, la IA la lee, el veredicto explica qué falta, la minera mide su compra local, señales de fachada, simulador normativo y revisión humana">
</a>

<p align="center"><a href="docs/img/demo/arraigo-resumen.mp4"><b>▶ Video con sonido (40 s)</b></a> · <a href="#el-producto">Pantalla por pantalla</a> · <sub>Datos de demo ficticios, ver <a href="#alcance">alcance</a></sub></p>

## El problema

Un proyecto minero en San Juan se compromete a comprar una parte de sus bienes y servicios a proveedores locales, y tiene que poder demostrarlo. El RIGI y la ley provincial no definen "local" de la misma forma:

| Régimen | Qué exige al proveedor | Meta del proyecto |
|---|---|---|
| **RIGI** (Ley 27.742, nacional) | Domicilio en Argentina | 20 % de bienes y obras |
| **Ley 2827-M** (San Juan) | Inscripción en RE.PRO.MIN., establecimiento habilitado en la provincia, Ingresos Brutos en San Juan, **≥ 80 %** de empleados residentes y **≥ 51 %** de capital local | 60 % de compras, 80 % de empleo |

Una empresa de Mendoza con oficina en Buenos Aires cumple el RIGI y no la ley provincial. Para distinguirlas, hoy alguien abre la constancia de ARCA, el F.931 de cargas sociales, la nómina, el certificado de la ART, la constancia de Ingresos Brutos y la habilitación municipal de cada proveedor, y compara los datos a mano. Con 40 proveedores son 240 documentos, cada uno con su propio vencimiento.

## Cómo funciona

```mermaid
flowchart LR
    A["Proveedor carga<br/>6 documentos"] --> B["Un modelo de IA extrae los campos<br/>(salida estructurada con JSON Schema)"]
    B -->|confianza baja| R["Cola de revisión<br/>humana"]
    R --> C
    B --> C["Validación cruzada<br/>CUIT · nómina vs F.931 · ART · vencimientos"]
    C --> D["Motor de reglas<br/>rules/*.json versionadas"]
    D --> E["Veredicto por régimen<br/>con el motivo de cada regla"]
    E --> F["Tablero de la minera<br/>% local vs meta del proyecto"]
```

1. **Extracción.** Cada tipo de documento tiene su propio prompt y JSON Schema, y el modelo se elige por configuración: Claude, GPT, Gemini, Mistral o uno local con Ollama. Si el modelo duda en un campo crítico, o la salida no valida dos veces, el documento va a revisión humana. El sistema no adivina.
2. **Validación cruzada.** El CUIT tiene que coincidir en los seis documentos, la nómina declarada con el F.931 y la cobertura de la ART con la dotación. Un documento vencido o inconsistente no aporta datos a la evaluación.
3. **Reglas como datos.** Los umbrales viven en archivos JSON con fecha de vigencia (`rules/sanjuan-2827m/v2026-12-02.json`), no en el código. Un cambio normativo es un archivo nuevo, revisable en un PR.
4. **Veredicto trazable.** Cada regla devuelve el valor observado contra el exigido: *"64 % de empleados residentes en San Juan (mínimo 80 %)"*. Las evaluaciones son inmutables, y el tablero calcula cada orden de compra con la evaluación vigente en su fecha, así que una regla nueva no reescribe el historial.

## El producto

Los GIFs son la aplicación real con los datos de demo. Cada uno tiene debajo una captura fija en modo claro u oscuro, según tu tema de GitHub.

### 1. El proveedor carga su expediente

Arrastra los seis documentos. Cada uno entra a una cola y se procesa en segundo plano mientras el contador avanza.

<img src="docs/img/demo/carga.gif" alt="El proveedor carga sus documentos y el contador del expediente va sumando los procesados">

### 2. Cada dato extraído muestra su origen y su confianza

El documento original a la izquierda y los campos extraídos a la derecha, con su confianza y la marca de los campos que deciden alguna regla.

<img src="docs/img/demo/lectura.gif" alt="Vista dividida: PDF de la DDJJ de nómina y campos extraídos por IA con 98% de confianza">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/extraction-dark.png">
  <img src="docs/img/screenshots/extraction-light.png" alt="Vista dividida: PDF original y campos extraídos por IA con su confianza">
</picture>

</details>

### 3. El veredicto dice por qué y cuánto falta

Una tarjeta por régimen y una fila por requisito, con el valor observado contra la meta. En el GIF, el proveedor cumple el RIGI y no la ley provincial: tiene 2 de 25 empleados residentes en San Juan. Para llegar al 80 % necesita 90 altas de residentes, o que 18 de sus empleados actuales acrediten domicilio en la provincia.

<img src="docs/img/demo/veredicto.gif" alt="Regímenes del proveedor: qué le falta para ser local en San Juan y tarjetas No cumple / Cumple">

<details>
<summary>Captura fija: otro proveedor, con la habilitación vencida</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/verdict-dark.png">
  <img src="docs/img/screenshots/verdict-light.png" alt="Ficha de proveedor con veredicto No cumple para Local San Juan y Cumple para RIGI">
</picture>

</details>

### 4. Revisión humana de lo que la IA no leyó con seguridad

Los documentos con baja confianza llegan a una cola. El administrador corrige el campo marcado y aprueba o rechaza. La corrección queda en la auditoría y dispara una reevaluación.

<img src="docs/img/demo/revision.gif" alt="Revisión humana: el campo Período marcado con 58% de confianza se revisa y se aprueba">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/review-dark.png">
  <img src="docs/img/screenshots/review-light.png" alt="Pantalla de revisión con un campo de baja confianza resaltado para corregir">
</picture>

</details>

### 5. La minera mide su compra local contra la meta

El tablero calcula el porcentaje de compra local de cada proyecto por régimen (San Juan, RIGI y empleo provincial), lo compara con la meta y señala los proveedores que lo bajan. Se exporta a CSV y PDF.

<img src="docs/img/demo/tablero.gif" alt="Tablero de la minera: compras San Juan 53,8% contra meta 60%, RIGI 87,4% contra 20%, evolución mensual y ficha de un proveedor">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/dashboard-dark.png">
  <img src="docs/img/screenshots/dashboard-light.png" alt="Tablero de la minera: porcentaje de compras locales por régimen contra la meta del proyecto">
</picture>

</details>

## Análisis sobre toda la cartera

Un registro de proveedores responde si una empresa califica hoy. Arraigo usa los mismos documentos y el mismo motor para responder las tres preguntas que vienen después.

### ¿Qué le falta para ser local, y qué margen tiene si ya lo es?

Para cada regla, la ficha dice qué documento falta o venció, o cuántas personas o puntos de capital faltan. Los números salen de consultar al propio motor con hechos modificados (búsqueda binaria sobre la nómina), no de una fórmula paralela, así que nunca contradicen al veredicto. Si el proveedor ya cumple, muestra cuánto aguanta: *"Un alta con domicilio fuera de San Juan lo deja por debajo del mínimo. Admite hasta 1 baja de personal residente."*

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/gap-dark.png">
  <img src="docs/img/screenshots/gap-light.png" alt="Panel 'Qué le falta para ser local' con el margen de cada regla y una señal de personal compartido debajo">
</picture>

### ¿Hay proveedores de fachada?

La pantalla de señales cruza la documentación de todos los proveedores y detecta tres patrones:

- **Personal compartido:** el mismo CUIL en la nómina de dos empresas, sobre todo si una lo declara residente en San Juan y la otra en Mendoza. La señal recalcula el porcentaje de residentes sin esas personas.
- **Domicilio compartido:** varias habilitaciones en la misma dirección, normalizada ("N° 1250" y "1250" son la misma).
- **Saltos de residentes:** entre dos meses de nómina, el porcentaje cruza el mínimo legal con la misma dotación, es decir, por domicilios redeclarados y no por contrataciones.

Una señal no modifica ningún veredicto: marca dónde tiene que mirar una persona. Solo la ve el administrador, porque expone CUIL de empleados de otras empresas.

<img src="docs/img/demo/senales.gif" alt="Señales a revisar: se abre la evidencia de personal compartido con 4 CUIL declarados en dos empresas">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/signals-dark.png">
  <img src="docs/img/screenshots/signals-light.png" alt="Señales a revisar: personal compartido con evidencia por CUIL, domicilio compartido y saltos de residentes">
</picture>

</details>

### ¿Qué pasa si cambia la norma?

El simulador toma una versión de las reglas, modifica umbrales o desactiva reglas y reevalúa a los 40 proveedores con los mismos hechos. Muestra quién gana o pierde la condición de local, por qué regla, y cuánto se mueve la compra local de cada proyecto en los últimos 12 meses. También compara versiones: partir del RIGI anterior al Decreto 1366/2026 muestra qué proveedores quedarían afuera si se volviera a exigir capital nacional. La simulación no persiste nada.

<img src="docs/img/demo/simulador.gif" alt="Simulador normativo: subir el mínimo de residentes a 85% deja 18 de 20 proveedores locales, y comparar con el RIGI anterior saca a 2 de 39">

<details>
<summary>Captura fija</summary>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/simulator-dark.png">
  <img src="docs/img/screenshots/simulator-light.png" alt="Simulador normativo: mínimo de residentes en 85%, 2 proveedores pierden la condición y el compre local de cada proyecto baja">
</picture>

</details>

<details>
<summary><b>Más pantallas</b>: cartera de proveedores y expediente</summary>

<br>

**Cartera de proveedores de la minera**, con el estado por régimen, las validaciones pendientes y el próximo vencimiento.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/suppliers-dark.png">
  <img src="docs/img/screenshots/suppliers-light.png" alt="Listado de 40 proveedores con badges SJ y RIGI">
</picture>

**Expediente del proveedor**, con los seis documentos requeridos.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/screenshots/upload-dark.png">
  <img src="docs/img/screenshots/upload-light.png" alt="Expediente del proveedor con los seis documentos requeridos y la zona de carga">
</picture>

</details>

## Ingeniería

### Arquitectura

Capas con dependencias hacia adentro: el dominio no depende de nada y la infraestructura implementa los puertos que define la aplicación.

```mermaid
flowchart LR
    web["web · Next.js"] -->|"REST + cookie HttpOnly<br/>/api/v1"| api["Arraigo.Api"]
    api --> app["Arraigo.Application<br/>casos de uso · puertos"]
    app --> dom["Arraigo.Domain<br/>CUIT · validador · hechos de localidad"]
    infra["Arraigo.Infrastructure"] -. implementa .-> app
    infra --> pg[("PostgreSQL<br/>datos + Hangfire")]
    infra --> s3[("Disco local o S3")]
    infra --> rules[["rules/*.json"]]
    infra --> llm(["Modelo de IA<br/>Anthropic · OpenAI-compatible"])
```

| Capa | Tecnología |
|---|---|
| Backend | ASP.NET Core (.NET 10), EF Core + PostgreSQL, Identity, Hangfire, Microsoft RulesEngine, QuestPDF, Serilog |
| IA | Microsoft.Extensions.AI (`IChatClient`) con salida estructurada. Adaptadores para Anthropic y para cualquier API compatible con OpenAI (OpenAI, Azure, Gemini, Mistral, OpenRouter, Ollama, LM Studio) |
| Frontend | Next.js 16, React 19, TypeScript, Tailwind 4, shadcn/ui, cliente tipado generado desde OpenAPI |
| Calidad | xUnit + FluentAssertions, tests de integración contra PostgreSQL real, `dotnet format`, ESLint + Prettier, GitHub Actions |

El flujo completo de un documento y el modelo de seguridad están en [docs/arquitectura.md](docs/arquitectura.md).

### Decisiones de diseño

- **La norma es configuración versionada.** Cada versión de reglas tiene fecha de vigencia y fuente documentada en [normativa.md](docs/normativa.md). ([ADR-010](docs/decisiones.md))
- **Las evaluaciones son inmutables.** El `DbContext` rechaza cualquier intento de editar o borrar una, así que el historial del tablero no cambia cuando cambia una regla.
- **La IA tiene límites explícitos.** Un rechazo del modelo, un esquema inválido o un campo crítico con baja confianza terminan en revisión humana. ([ADR-011](docs/decisiones.md))
- **El modelo de IA es intercambiable.** El extractor depende de `IChatClient`, no de un proveedor: pasar de Claude a GPT, a Gemini o a un modelo local que no saca los documentos de la red es cambiar dos variables. ([ADR-017](docs/decisiones.md))
- **Brecha y simulación usan el mismo motor que el veredicto.** No hay una segunda implementación de las reglas que se pueda desincronizar. ([ADR-014, ADR-015](docs/decisiones.md))
- **Sin datos personales en los logs.** Se registran ids y estados, nunca el contenido extraído.
- **Archivos validados por contenido**, con magic bytes y SHA-256 para detectar duplicados, no por la extensión.

Las 17 decisiones, con su contexto y las alternativas descartadas, están en [docs/decisiones.md](docs/decisiones.md).

### Tests

```bash
dotnet test                         # dominio, reglas, tablero e integración de la API
cd web && npm run lint && npm run build
```

Los tests de integración levantan la API real contra una base PostgreSQL temporal. Cubren login por rol, la carga completa de los seis documentos, CUIT cruzado, revisión con auditoría, permisos (401, 403 y 404 para datos ajenos), duplicados, archivos que no son PDF aunque terminen en `.pdf`, inmutabilidad de las evaluaciones, importación de órdenes por CSV, brecha por régimen, señales entre proveedores y simulación sin efectos sobre lo guardado. CI corre todo en cada push contra PostgreSQL 17.

### Estructura del repositorio

```
src/Arraigo.Domain          reglas puras: CUIT, documentos, validador, hechos de localidad
src/Arraigo.Application     casos de uso, tablero, importación CSV, puertos
src/Arraigo.Infrastructure  EF Core, Identity, Hangfire, RulesEngine, extractores, almacenamiento
src/Arraigo.Api             controllers REST /api/v1
rules/                      reglas normativas versionadas (JSON)
seed/                       generador de datos y PDFs ficticios
web/                        frontend Next.js
docs/                       arquitectura, ADRs, normativa, diseño, deploy
```

## Ejecutar en local

Requiere **.NET 10 SDK**, **Node 22+** y **PostgreSQL 17** en `localhost:5432` con usuario y contraseña `postgres` (o configurá `ConnectionStrings__Default`). No usa Docker.

```bash
# 1. Base de datos con la demo: 40 proveedores, 2 proyectos, 600 órdenes de compra
dotnet run --project seed

# 2. API en http://localhost:5200 (Swagger en /swagger)
dotnet run --project src/Arraigo.Api --launch-profile http

# 3. Web en http://localhost:3000
cd web && npm install && npm run dev
```

En Windows, `scripts/dev.ps1` levanta la API y la web juntas.

### Usuarios de demo

Contraseña para todos: `Demo1234!`

| Usuario | Rol | Qué mirar |
|---|---|---|
| `minera@demo.com` | Minera | Tablero del proyecto Altos de Iglesia, cartera de proveedores con sus veredictos, alertas de vencimiento, importación de órdenes por CSV |
| `proveedor@demo.com` | Proveedor | Empresa sin documentos. Cargá los PDFs de `seed/demo-docs/servicios-andinos-del-sol-demo-srl/` y mirá cómo cambia el veredicto |
| `admin@demo.com` | Admin | Cola de revisión, señales, simulador normativo, reglas vigentes y auditoría |

### Extracción con IA

Por defecto corre el extractor `Fake`, que reconoce los PDFs de demo por su hash y no necesita clave. Para leer documentos reales, activá `Extraction__Provider=Llm` y elegí el modelo. Las claves se leen del entorno y nunca van al repositorio.

```bash
export Extraction__Provider=Llm

# Claude (por defecto)
export ANTHROPIC_API_KEY=...

# OpenAI
export Extraction__Llm__Provider=OpenAI Extraction__Llm__Model=gpt-5-mini OPENAI_API_KEY=...

# Cualquier endpoint compatible con OpenAI: Gemini, Mistral, OpenRouter, Azure...
export Extraction__Llm__Provider=OpenAI \
       Extraction__Llm__Endpoint=https://generativelanguage.googleapis.com/v1beta/openai/ \
       Extraction__Llm__Model=gemini-2.5-flash OPENAI_API_KEY=...

# Modelo local con Ollama: los documentos no salen de la máquina
export Extraction__Llm__Provider=OpenAI \
       Extraction__Llm__Endpoint=http://localhost:11434/v1 \
       Extraction__Llm__Model=qwen2.5vl
```

El modelo tiene que aceptar PDF de entrada y JSON Schema de salida. Muchos modelos locales solo leen imágenes, así que con ellos conviene cargar los documentos escaneados como PNG o JPG.

## Alcance

Las empresas, CUIT y documentos de la demo son ficticios y llevan la marca "DOCUMENTO FICTICIO – DEMO". RE.PRO.MIN. y ARCA se simulan porque no tienen API pública. Los umbrales legales salen de la especificación del proyecto y todavía no se cotejaron con el Boletín Oficial: [normativa.md](docs/normativa.md) marca cuáles faltan confirmar y qué supuestos se tomaron. Nada de esto es asesoramiento legal.

Próximos pasos:

- [ ] Deploy público en Railway ([pasos](docs/deploy.md))
- [ ] Cotejar los umbrales marcados "a verificar" con el texto oficial

## Licencia

[MIT](LICENSE)
