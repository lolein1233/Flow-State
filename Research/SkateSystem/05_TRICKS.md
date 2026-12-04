# Trucos e interacciones

| Certeza | Evidencia de fase 1 | Alcance |
|---|---|---|
| VERIFIED | `World-LA0fUH4w.js`, `FGe.stepPhysics` `13:558125`, `stepRiding` `13:562597` y `stepPush` `13:570916` | El controlador despacha a `Grinding` y evalúa entradas de grind al rodar. El estado interno de manual puede bloquear el empuje. Estas son dependencias del rodaje observadas en el código. |
| UNKNOWN | Cobertura fuera de fase 1 | Disponibilidad jugable, controles y reglas de ollie, kickflip, heelflip, shuv-it, grabs, manuals, grinds, slides, combos y transiciones entre trucos. La presencia de estados o nombres por sí sola no verifica una ruta de activación jugable. |

La fase de trucos puede reutilizar las evidencias históricas ya catalogadas sin volver a extraer los ensamblados. [Referencias históricas](../../Docs/Design/Board-Skating-Reference.md) · [Trucos y balance existentes en FLOWSTATE](../../Docs/Design/Board-Tricks-and-Balance.md)
