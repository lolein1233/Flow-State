# Animación vinculada a la locomoción

| Certeza | Función y evidencia | Valores y dependencias | Equivalencia propuesta en Unity |
|---|---|---|---|
| VERIFIED | `World-LA0fUH4w.js`, `Xd` `11:12717`, `FGe.stepPush` `13:570916` | El marcador de apoyo de `0,2833 s` y el final a `0,575 s` salen de tres tiempos del clip de empuje. El controlador utiliza ese marcador para iniciar la ganancia de velocidad y detectar el cruce del evento de apoyo. | Sincronizar el impacto del pie y el incremento de velocidad mediante fase compartida en una animación propia para MAIKOL. |
| VERIFIED | `FGe.updateCarveLean` `13:576567`, `uX.leanCollider` `18:19717` | La normal de inclinación y su desplazamiento se calculan por rapidez y yaw. `uX` lee la inclinación publicada por el controlador. Véase el cálculo en [02_MOVEMENT.md](02_MOVEMENT.md#dirección-carving-y-postura). | Pasar el valor al sistema de presentación y medir en escena inclinación, contacto visual y desplazamiento de la cápsula por separado. |
| UNKNOWN | Postura base, apoyos de piernas y pies, brazos, torso, pelvis, anticipación, follow-through, transiciones completas, sincronización de personaje y tabla, procedural, IK, interpolación y curvas por hueso | Cobertura reservada para una fase de animación. La captura visual anterior aporta una referencia cualitativa y carece de un registro sincronizado de entradas. | Auditar el rig y la presentación existentes antes de ajustar poses propias. |

El video histórico y las anclas de esta build están referenciados en [progreso previo](../../Docs/Design/Skateboard-Development-Progress.md) y [análisis web](01_WEB_ANALYSIS.md).
