# Skateboard en FLOWSTATE

## Comparación y criterios de integración

| Mecánica | Bomb Rush Cyberfunk | Shopify Skate | Jet Set Radio | Reproducción y prueba en FLOWSTATE |
| --- | --- | --- | --- | --- |
| Rodaje | Aceleración a velocidad objetivo, 11,5 u/s² hasta 9 u/s | Empuje por ciclos y dirección relativa | Aproximación proporcional a una rapidez objetivo por paso | Perfiles independientes. Medir velocidad por paso en recta y con entrada suelta. |
| Salto | Impulso de 8 u/s, gravedad de 14,5 u/s² y ventana de corte | Carga, pop y recogida de piernas | Ascenso discreto nominal de 18 pasos | Medir pico de altura, recepción y variación con duración de la pulsación. |
| Postura y tabla | Cambio de estilo y anclajes de accesorio, eventos de animación, IK | Se observan poses de reposo, empuje y curva, separación de tabla en vuelo | El dispatcher publica estado, fase y mezcla de dirección | Usar animación original sobre rig Generic y comprobar silueta, apoyo y continuidad en varios ángulos. |
| Grind y trucos | Habilidades con ventana de registro, nodos de grind y velocidad objetivo de 11,2 u/s | Manuales, grinds y flips visibles en la aplicación | Acumulación de distancia y contador por estado | Verificar entrada por contacto, momento del registro, salida de extremo y conservación de la cadena. |
| Cambio a parkour | Las habilidades comparten jugador y motor | El video muestra montaje y recepción | Controlador actualizado por estado | En FLOWSTATE, el detector existente debe aceptar un obstáculo antes de cederle la cápsula. En espacio libre la misma entrada debe permitir saltar. |

Los parámetros de Bomb Rush y Jet Set Radio proceden de las lecturas estáticas identificadas en `Board-Skating-Reference.md` y `Jet-Set-Radio-PC-Skating-Static-Analysis.md`. La confianza es alta para los campos y operaciones identificados y parcial para el movimiento corporal comparable entre rigs. Las tolerancias visuales de los juegos originales siguen sin cuantificar.

Playwright cargó el canvas WebGPU público en 929 × 909 y envió avance, giro y salto. El render cambió entre capturas. Esto prueba actividad de la aplicación. La captura carece de telemetría para deducir magnitudes físicas. El módulo World servido el 28 de noviembre tiene SHA-256 `ee1e31c6512f4184ce08d8150300191d9fea5239f51807aa179619b81fa027f2`. La licencia de reutilización de los recursos visuales queda sin confirmar. [Shopify Skate](https://bfcm.shopify.com/skate)

La selección REA de `PlayerIK`, `PlayerMoveStyleProps`, `AnimationEventRelay` y `CameraModeGrind` quedó en `ev_f511561f743e266d8f653b608ccfda7400fbab4cf80d8a656bfde1a129ef6a06`. El paquete conserva evidencia estática sobre tipos y métodos. Los tiempos de contacto visual requieren observación adicional.

## Auditoría de la versión anterior

`SkatingLab` tenía locomoción especializada y presentación asignadas al jugador. Ciudad Nueva usaba el camino antiguo de `FPSController`. El pie podía perder la tabla al saltar a pie por la condición de apoyo aplicada al transporte. El controlador montado consumía el salto antes de intentar un vault. La salida voluntaria hacía una transición a Idle incluso con velocidad. Los sistemas de reputación, misiones y graffiti escuchan sus propios eventos. El skate debe ceder el movimiento cuando el combate o el graffiti toman el control, sin emitir recompensas por su cuenta.
