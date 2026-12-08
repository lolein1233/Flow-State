# Trucos e interacciones

| Certeza | Evidencia de fase 1 | Alcance |
|---|---|---|
| VERIFIED | `World-LA0fUH4w.js`, `FGe.stepPhysics` `13:558125`, `stepRiding` `13:562597` y `stepPush` `13:570916` | El controlador despacha a `Grinding` y evalúa entradas de grind al rodar. El estado interno de manual puede bloquear el empuje. Estas son dependencias del rodaje observadas en el código. |
| UNKNOWN | Cobertura fuera de fase 1 | Disponibilidad jugable, controles y reglas de ollie, kickflip, heelflip, shuv-it, grabs, manuals, grinds, slides, combos y transiciones entre trucos. La presencia de estados o nombres por sí sola no verifica una ruta de activación jugable. |

La fase de trucos puede reutilizar las evidencias históricas ya catalogadas sin volver a extraer los ensamblados. [Referencias históricas](../../Docs/Design/Board-Skating-Reference.md) · [Trucos y balance existentes en FLOWSTATE](../../Docs/Design/Board-Tricks-and-Balance.md)

## Revisión del 4 de diciembre de 2026

**VERIFIED · estática.** En la build pública actual, la duración nominal del kickflip es 0,60 s y la del 360 flip 0,72 s. Hay un marcador separado de retención y un tramo final de alineación. El ajuste de reproducción reserva 0,05 s para la recepción y la velocidad de reproducción se limita a 1,75×. El contacto exacto de ambos pies con el deck queda **UNKNOWN**. [Módulo público](https://bfcm.shopify.com/cdn/shopifycloud/data_stories_website/assets/World-BDjh5uoe.js)

**Implementado en FLOWSTATE.** Los ejes de la tabla, el giro del cuerpo, la separación de los pies y el alcance del grab tienen curvas originales. Shopify usa duraciones nominales contrastadas con un límite según el vuelo disponible. La simulación conserva un cambio de orientación completado incluso cuando la presentación se salta los fotogramas del truco.
