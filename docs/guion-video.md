# Guion del video (2 minutos)

**0:00 – 0:15 · El problema.** *Pantalla: login.*
"En San Juan, una minera tiene que demostrar cuánto le compra a proveedores locales. Pero hay dos definiciones de local: la del RIGI, que pide domicilio en Argentina, y la de la ley provincial 2827-M, que pide arraigo real en San Juan. Hoy eso se controla a mano, con papeles."

**0:15 – 0:50 · El proveedor sube sus papeles.** *Login como `proveedor@demo.com` → Mis documentos.*
"Soy un proveedor. Subo mi constancia de ARCA, el F.931, la nómina, la ART, Ingresos Brutos y la habilitación." *(Arrastrar los 6 PDFs.)*
"Cada documento se lee con IA y se valida contra los demás: el mismo CUIT, que la nómina coincida con el F.931 y que la ART cubra a todos." *(Abrir un documento: PDF a la izquierda y campos extraídos con su confianza a la derecha.)*
*Mi estado:* "Resultado: local para el RIGI, pero no para San Juan. Y el sistema dice por qué, regla por regla: no estoy en RE.PRO.MIN., no tengo un establecimiento habilitado en la provincia, tributo IIBB con sede en Mendoza y solo el 8% de mis empleados vive en San Juan, cuando la ley pide el 80%. Es una empresa de fachada."

**0:50 – 1:25 · La minera ve el impacto.** *Login como `minera@demo.com` → Tablero.*
"Del lado de la minera, el tablero muestra qué porcentaje de las compras del proyecto fue a proveedores locales, por régimen y contra la meta: 60% para San Juan y 20% en bienes y obras para el RIGI." *(Pasar el mouse por el gráfico mensual.)*
"Cada orden de compra se calcula con la evaluación vigente en su fecha. Si cambia la ley, el pasado no se reescribe." *(Proveedores → filtrar "no local San Juan" → abrir uno y ver el motivo por regla.)*
*Alertas:* "Y avisa qué documentos están por vencer, antes de que un proveedor deje de contar como local."

**1:25 – 1:45 · Revisión humana.** *Login como `admin@demo.com` → Cola de revisión.*
"Cuando la IA no está segura, porque la confianza es baja o el período está escrito a mano, el documento va a revisión. El administrador corrige el campo, queda auditado y el proveedor se reevalúa en el momento."

**1:45 – 2:00 · Cómo está hecho.** *Pantalla: repo de GitHub (`rules/` y tests en verde en Actions).*
"Está hecho en .NET 10 y Next.js. Las reglas legales viven en JSON versionado, no en el código, y las evaluaciones son inmutables. Tiene tests de integración contra PostgreSQL real. Todo es ficticio, y el código está en GitHub."
