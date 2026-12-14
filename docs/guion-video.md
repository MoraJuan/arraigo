# Guion del video (3 minutos)

Antes de grabar: `dotnet run --project seed` para partir de la base limpia. Los PDFs del proveedor están en `seed/demo-docs/servicios-andinos-del-sol-demo-srl/`.

**0:00 – 0:15 · El problema.** *Pantalla: login.*
"En San Juan, una minera tiene que demostrar cuánto le compra a proveedores locales. Hay dos definiciones de local: la del RIGI, que pide domicilio en Argentina, y la de la ley provincial 2827-M, que pide arraigo real en San Juan. Hoy eso se controla a mano, con papeles."

**0:15 – 0:55 · El proveedor sube sus papeles.** *Login como `proveedor@demo.com` → Regímenes.*
"Soy un proveedor recién registrado. Antes de subir nada, Arraigo ya me dice qué me falta para cada régimen: cada regla con el documento del que depende." *(Mostrar el panel con todo en "Falta cargar".)*
*Expediente:* "Subo la constancia de ARCA, el F.931, la nómina, la ART y la de Ingresos Brutos." *(Arrastrar los 5 PDFs.)* "Cada documento se lee con IA y se valida contra los demás: el mismo CUIT, que la nómina coincida con el F.931 y que la ART cubra a todos." *(Abrir un documento: PDF a la izquierda, campos extraídos con su confianza a la derecha.)*
*Regímenes:* "Resultado: local para el RIGI, no para San Juan. Y no solo dice que no: dice cuánto falta. De 25 empleados, 2 viven en San Juan. Para llegar al 80% harían falta 90 altas con domicilio en la provincia, o que 18 de los actuales lo acrediten. Además le falta la habilitación del establecimiento y tributa Ingresos Brutos en Mendoza. Es una empresa de fachada."

**0:55 – 1:25 · La minera ve el impacto.** *Login como `minera@demo.com` → Tablero.*
"La minera ve qué porcentaje de sus compras fue a proveedores locales, por régimen y contra la meta: 60% para San Juan y 20% en bienes y obras para el RIGI." *(Pasar el mouse por el gráfico mensual.)*
"Cada orden se calcula con la evaluación vigente en su fecha. Si cambia la ley, el pasado no se reescribe." *(Proveedores → abrir Electromecánica Albardón.)* "Este proveedor cumple, pero está en el límite: un alta de alguien de afuera de San Juan y deja de ser local. La minera lo sabe antes de que pase."

**1:25 – 1:55 · Señales.** *Login como `admin@demo.com` → Señales.*
"El administrador ve algo que un proveedor solo no puede mostrar: el cruce entre empresas. Acá, cuatro CUIL aparecen en la nómina de Electromecánica Albardón con domicilio en San Juan y en la de Grúas y Equipos con domicilio en Mendoza. Sin esas cuatro personas, Albardón pasaría de 80,65% a 67,74% y no sería local." *(Abrir la evidencia por CUIL.)*
"No cambia el veredicto. Marca dónde conviene mirar. También detecta habilitaciones con el mismo domicilio y saltos de residentes que cruzan el mínimo sin altas."

**1:55 – 2:30 · Simulador.** *Simulador.*
"¿Y si la provincia sube el mínimo de residentes al 85%?" *(Cambiar el parámetro y simular.)* "Dos proveedores pierden la condición, y el compre local de los proyectos baja: Altos de Iglesia pasa de 46% a 40%, más lejos todavía de la meta del 60%. Con el mismo motor de reglas y sin guardar nada."
*(Elegir RIGI, versión base anterior al Decreto 1366/2026.)* "También compara versiones: si se volviera a exigir capital nacional, estos dos proveedores quedarían afuera del RIGI."

**2:30 – 2:45 · Revisión humana.** *Revisión.*
"Cuando la IA no está segura, porque la confianza es baja o el período está escrito a mano, el documento va a revisión. El administrador corrige el campo, queda auditado y el proveedor se reevalúa en el momento."

**2:45 – 3:00 · Cómo está hecho.** *Pantalla: repo de GitHub (`rules/` y tests en verde en Actions).*
"Está hecho en .NET 10 y Next.js. Las reglas legales viven en JSON versionado, no en el código, y las evaluaciones son inmutables. La brecha y el simulador consultan ese mismo motor, así que sus números siempre coinciden con el veredicto. Tiene tests de integración contra PostgreSQL real. Todos los datos son ficticios."
