# Punto de integración futuro en FLOWSTATE

La fase 1 deja una correspondencia de responsabilidades para contrastar la locomoción web con el prototipo existente. Se leyó el código local para identificar propietarios. Los archivos de Unity quedaron fuera del diff.

| Responsabilidad observada en Shopify | Punto existente a contrastar en FLOWSTATE | Comprobación para una fase posterior |
|---|---|---|
| `uX.readInput`, `uX.fixedUpdate` y `FGe.stepPhysics` | [FPSController](../../Assets/01_Scripts/FPSController.cs), [SkateLocomotion](../../Assets/01_Scripts/Skating/SkateLocomotion.cs), [SkateProfile](../../Assets/01_Scripts/Skating/SkateProfile.cs) | El perfil Shopify ya declara 50 Hz. Medir si el flanco, el mando sostenido y la liberación se consumen en el paso correspondiente. |
| `stepRiding`, `stepPush`, `applyFriction`, `steerTurn`, `alignTravelWithBoard` | [SkateMotor](../../Assets/01_Scripts/Skating/SkateMotor.cs) | Comparar curvas, cadencia, umbrales y orientación con [las ramas verificadas](02_MOVEMENT.md). El motor existente ya declara `0,575 s` de ciclo y `0,2833 s` de contacto. |
| `eX`, `iBe`, sondeo y actualización de contacto | [SkateLocomotion](../../Assets/01_Scripts/Skating/SkateLocomotion.cs) y el `CharacterController` requerido por `FPSController` | Verificar quién resuelve el movimiento en cada estado, especialmente en la cesión a parkour. Medir velocidad solicitada y realizada en rampas, bordes y colisiones. |
| Marcador de apoyo e inclinación asociada al giro | [SkatePresentation](../../Assets/01_Scripts/Skating/SkatePresentation.cs) y [SkateBodyRig](../../Assets/01_Scripts/Skating/SkateBodyRig.cs) | Comparar el apoyo visible de MAIKOL con el paso de impulso y la normal del terreno. Elaborar poses y curvas propias del rig. |
| Inicio desde fuera de la tabla y retorno a pie | `FPSController`, `SkatePresentation` y `SkateLocomotion` | Validar la secuencia mano → lanzamiento hacia los pies → montaje → rodaje → recogida o retorno a pie. Registrar pose de cada apoyo, velocidad de entrada/salida y autoridad de la cápsula al ceder a parkour o graffiti. |

La guía de fases y resultados previos del laboratorio sigue en [progreso del prototipo](../../Docs/Design/Skateboard-Development-Progress.md). Las versiones leídas son Unity `6000.0.41f1`, URP `17.0.4`, Input System `1.13.1` y Cinemachine `3.1.7`.

## Criterios físicos tras la fase 2

En el perfil Shopify, usar la toma de llano como caso de comparación. El salto cargado entra a `7,40417 u/s` verticales, pierde `0,43164 u/s` por paso de aire, alcanza el ápice observado de `1,34468 u` en 18 pasos desde el último apoyo y conserva `9,44232 u/s` horizontales en la toma. Registrar la altura del punto del pie, la velocidad antes de mover la cápsula y el primer contacto aceptado. Las crestas, el rozamiento de muro y el agarre de recepción tienen casos separados. [Validación de fase 2](07_VALIDATION.md#fase-2-ejecutada)

