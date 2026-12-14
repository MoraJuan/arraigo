# Normativa y supuestos

Este documento explica de dónde sale cada umbral que usa el motor de reglas y qué supuestos tomamos donde la norma no es clara. **Arraigo es un proyecto de portfolio: nada de esto es asesoramiento legal.** Los valores se tomaron de la especificación del proyecto y no se cotejaron con el texto oficial publicado en el Boletín Oficial. Todo lo marcado **a verificar** tiene que confirmarse antes de usarlo en serio.

Los umbrales no están escritos en el código. Viven en `rules/{regimen}/v{fecha}.json` y se pueden consultar en `GET /api/v1/reglas`.

## 1. Los dos regímenes, en criollo

| | Ley 2827-M de San Juan | RIGI (Ley 27.742) |
|---|---|---|
| Quién la dicta | La provincia de San Juan | La Nación |
| Para qué sirve | Que la minería derrame en la economía sanjuanina: empleo, compras y capital de la provincia | Atraer grandes inversiones con beneficios fiscales y cambiarios. A cambio, el proyecto se compromete a comprar a proveedores locales |
| Qué es "local" | Una empresa con arraigo real en San Juan: taller o depósito en la provincia, IIBB en San Juan, empleados sanjuaninos y capital sanjuanino | Una empresa con domicilio en Argentina (desde el Decreto 1366/2026) |
| Meta del proyecto | 60% de las compras y 80% del empleo, locales | 20% del monto de bienes y obras a proveedores locales |

Por eso hay dos veredictos: una empresa de Mendoza con oficina en Buenos Aires es "local" para el RIGI pero no para San Juan.

## 2. Umbrales en uso

### San Juan: `rules/sanjuan-2827m/v2026-12-02.json` (Ley 2827-M + Decreto 10/2026)

| Regla | Umbral | Estado |
|---|---|---|
| `ReprominVigente`: inscripción vigente en RE.PRO.MIN. | Inscripto y no vencido | **A verificar** (el registro se simula, ver §4) |
| `EstablecimientoEnSanJuan`: establecimiento real en la provincia | Habilitación municipal vigente en San Juan de un taller, un depósito o una oficina | **A verificar**: no confirmamos si alcanza una oficina administrativa. Hoy se acepta, y los proveedores "de fachada" del seed caen por el porcentaje de empleados residentes, no por esta regla |
| `IibbEnSanJuan`: tributa Ingresos Brutos en San Juan | Contribuyente local de San Juan, o Convenio Multilateral con sede en San Juan | **A verificar** |
| `EmpleadosResidentes`: empleados con residencia en San Juan | ≥ 80% (`minResidentEmployeesPct`) | **A verificar** |
| `CapitalLocal`: capital sanjuanino declarado | ≥ 51% (`minLocalCapitalPct`) | **A verificar** |
| Meta de compras locales del proyecto | 60% (`targets.localPurchasesPct`) | **A verificar** |
| Meta de empleo local del proyecto | 80% (`targets.localEmploymentPct`) | **A verificar** |

Atributos informativos, que no deciden el veredicto: *proveedor de comunidad* (opera en el mismo departamento que el proyecto) y la categoría (industrial, comercial o servicios).

### RIGI: `rules/rigi/v2026-11-16.json` (Ley 27.742 + Decreto 1366/2026)

| Regla | Umbral | Estado |
|---|---|---|
| `DomicilioEnArgentina`: domicilio fiscal en el país | Provincia argentina en la constancia de ARCA | Según la especificación, el Decreto 1366/2026 eliminó el requisito de capital nacional. **A verificar** contra el texto oficial |
| Meta de bienes y obras locales | 20% (`targets.localGoodsAndWorksPct`) | **A verificar** |

## 3. Versiones históricas (supuestos de demo)

Las evaluaciones guardan qué versión de reglas usaron, y el tablero calcula cada orden de compra con la evaluación vigente en su fecha. Para que eso se vea en la demo hay dos versiones anteriores:

- `rules/sanjuan-2827m/v2025-01-01.json` (válida hasta 2026-12-01): **supuesto de demo.** Representa el período anterior al Decreto 10/2026 con los mismos umbrales. No sabemos si antes de la reglamentación se aplicaban estos criterios, así que es retroactivo por convención.
- `rules/rigi/v2024-08-22.json` (válida hasta 2026-11-15): reglamentación original del RIGI, que además exigía **≥ 51% de capital nacional**. **A verificar:** el 51% es un supuesto. No confirmamos ni el porcentaje ni cómo se medía.

## 4. Supuestos de implementación

| Tema | Qué hace Arraigo | Por qué |
|---|---|---|
| RE.PRO.MIN. | Tabla simulada `repromin_registry_mock`. No hay integración real | Fuera de alcance según la especificación. El registro oficial no tiene API pública |
| ARCA | No se consulta. Se lee la constancia que sube el proveedor | Fuera de alcance |
| Vencimiento de la constancia de ARCA | 30 días desde la emisión (configurable) | Valor de la especificación |
| Vencimiento de la constancia de IIBB | 365 días desde la emisión (configurable) | Valor de la especificación |
| Vencimiento de F.931 y DDJJ de nómina | Fin del mes P+2. Ejemplo: el período 2026-10 vale hasta el 31/12/2026 | Supuesto: el F.931 del período P se presenta en el mes P+1, así que la declaración del período P sigue siendo la más nueva disponible hasta que vence la de P+1 |
| `PERIODO_DESACTUALIZADO` | Advertencia si el F.931 o la DDJJ son de un período anterior al último cerrado, o si sus períodos no coinciden | Interpretación de "último período cerrado o el anterior" |
| Documentos que cuentan para el veredicto | Solo los que están en estado Validated u Observed, vigentes y sin hallazgos de severidad Error | Una DDJJ que no coincide con el F.931 no puede probar el 80% de residentes |
| Capital local y nacional | Lo declara el proveedor en su perfil y no se valida contra documentos | No hay un documento estándar que lo pruebe en el alcance |
| Moneda del tablero | Se suman los montos tal como vienen. La demo usa solo ARS | No hay conversión de monedas en el alcance |
| Empleo local del tablero | Último snapshot de nómina de cada proveedor con órdenes en el período | Es una estimación y el tablero lo aclara |

## 5. Cómo cambiar un umbral

1. Crear un JSON nuevo, por ejemplo `rules/sanjuan-2827m/v2027-03-01.json`, con `validFrom` igual a la fecha de la norma nueva.
2. Cerrar la versión anterior poniéndole `validTo` el día anterior.
3. Reiniciar la API o reevaluar a los proveedores (`POST /api/v1/proveedores/{id}/reevaluar`). Las evaluaciones anteriores no se tocan, porque son inmutables.
