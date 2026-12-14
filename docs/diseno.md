# Guía visual — "Expediente vivo"

Referencia: ![referencia](img/referencia-visual.png)

La idea es que cada proveedor tenga un **expediente vivo**: se actualiza solo a medida que la IA lee documentos y el motor de reglas re-evalúa. La UI tiene que transmitir eso con calma y precisión, como una herramienta de trabajo y no como una landing.

## Principios
- Minimalista y actual: mucho aire, bordes finos, sin sombras pesadas ni gradientes.
- Los datos van primero: los valores extraídos, los CUIT y los porcentajes se muestran en tipografía monoespaciada.
- Cada veredicto muestra el motivo: valor observado contra valor requerido y una barra con la marca de la meta.

## Tokens
| Token | Claro | Oscuro | Uso |
|---|---|---|---|
| `background` | `#F7F5F0` (blanco cálido) | `#151412` | Fondo de la app |
| `card` | `#FFFFFF` | `#1D1B19` | Paneles y tarjetas |
| `border` | `#E7E3DB` | `#2E2B27` | Bordes 1px |
| `foreground` | `#1C1A17` | `#EDEAE4` | Texto |
| `muted` | `#7A746B` | `#9A948A` | Texto secundario |
| `accent` | `#C2410C` (terracota) | `#EA7A3F` | Foco, selección, marca |
| `success` | `#15803D` | `#4ADE80` | Cumple |
| `danger` | `#DC2626` | `#F87171` | No cumple, vencido |
| `warning` | `#D97706` | `#FBBF24` | Por vencer, revisión |

Tipografía: **Geist Sans** para la UI y **Geist Mono** para valores. Los títulos de sección van en mayúsculas y bold, con tracking ajustado.

## Layout
- **Sidebar angosta de íconos** con etiqueta abajo (lucide, trazo 1.5): Inicio, Expediente, Regímenes, Tablero, Ajustes. Las opciones cambian según el rol.
- **Barra superior**: buscador "Buscar proveedor o CUIT…" con atajo `Ctrl+K`, a la derecha el toggle de modo oscuro y el usuario.
- **Lectura de documentos**: pantalla dividida, con el documento original a la izquierda y los campos extraídos a la derecha. Cada campo muestra su etiqueta, el valor en mono y el estado ("✓ Extraído", "Analizando…" o "Revisar", según la confianza). La zona de carga usa un borde punteado: "Subí tu constancia de ARCA para empezar".
- **Veredicto de régimen**: una tarjeta por régimen con el encabezado teñido (rojo si no cumple, verde si cumple, ámbar si está por vencer) y un badge "NO CUMPLE" o "CUMPLE". Abajo va la checklist ✓/✗ con "observado de requerido" y una barra fina con la marca de la meta punteada.
- **Tablero de impacto**: una tarjeta por meta con una barra grande (el valor adentro y la línea punteada "META 60%") y una lista desplegable "Proveedores que bajan la meta (n)" con la diferencia en rojo.
