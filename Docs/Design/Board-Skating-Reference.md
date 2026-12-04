# Patinaje de tabla de MAIKOL

## Evidencia de Bomb Rush Cyberfunk

En la copia de PC suministrada, el código de juego está en `Assembly-CSharp.dll`, Unity Mono AnyCPU. SHA-256 `2c3ced00efcfbb08b12947ab4f07b00cca67729f28c08c3adc97178d8bd8002c`, MVID `e7d5b3bb-0379-47ef-98da-01aaf09c9871`. REA identificó el ensamblado y los métodos. La lectura estática de CIL y de campos serializados permitió verificar los valores sin ejecutar el juego ni importar sus recursos a FLOWSTATE.

| Dato verificado | Valor y origen |
| --- | --- |
| Paso fijo | 0,016666668 s en el `TimeManager` de `globalgamemanagers`, SHA-256 `8711c4e992b03c43931e3b8746018043f1eecd85cc479f2fe52822ca70c36700`. |
| Velocidad base, lenta y boost | 9, 5 y 15,6 unidades/s. `Player` en `common_assets`, objeto 343233828256288265. |
| Suelo y aire | Aceleración 11,5 y 7,5, desaceleración 11 y 2 en unidades/s². El motor proyecta el avance de suelo sobre la tangente y limita el cambio de rapidez por paso. |
| Dirección | Coeficientes 25 en reposo, 3,1 a velocidad base y 1,22 en aire. El giro usa interpolación de rotación con coeficiente multiplicado por el intervalo de actualización. |
| Ollie | Impulso vertical 8, extra de grind 1,5 y de pared 2. Gravedad y velocidad terminal de magnitud 14,5 en el objeto `MovementMotor` 1078700164961602675. Si se suelta salto, una ventana de 0,06–0,08 s puede aplicar un factor de 0,76 a la velocidad vertical ascendente. |
| Grind | Velocidad objetivo 11,2. Aceleración 8 y desaceleración 2,9 por encima de la rapidez normal, 10 por debajo. El derrape de grind baja el objetivo al 35 %. La habilidad distingue el truco de entrada y los trucos de mando. |
| Cambio de estilo | El estilo cambia al comienzo de la habilidad. La animación distingue parado y en marcha. La ventana de salto puede empezar a aceptar entradas tras 0,25 s y ejecutarlas después de 0,45 s. El accesorio tiene una referencia de hueso de tabla en modo montado y otra de boostpack para guardarlo. |

El bundle `common_assets` de esta copia tiene SHA-256 `b4efce06e164b97d9eb43f21dfb21c6f714268df7b89ea3056859ec91cd23f66`. El inventario REA del ensamblado quedó en `ev_532050678bd449e7f3b663763881499905d597a0843175ab45eb29227ee4145a`. Las selecciones de miembros son `ev_cc3b16ae52764e8316160bcf70184de9927f35fd70d4cab4135e6264711b34e7` y `ev_2abfe765f6e9e9308b5b94374a5379778c43018c196f57c34610a087fd8102e2`. Puntos de contraste local en CIL `Player.GetDesiredVelocity` 0x06001952, `MovementMotor.ApplyGroundMovement` 0x06000704, `Player.UpdateJumpStatus` 0x0600195a, `GrindAbility.UpdateSpeed` 0x060017e8 y `SwitchMoveStyleAbility.FixedUpdateAbility` 0x06001869.

## Evidencia de Shopify Skate

La página sirvió sus módulos públicos por HTTPS. REA enlazó el módulo de entrada con el renderizador en `ev_7407246eb43d8b266a9fe22aacbb7c09f5a89db5a4faa7846337295d79c7a943`. El módulo del mundo dejó una vista parcial de REA al superar el plazo de análisis `ev_606e72f0ce416cec0ec1d1e3e0820531a76864e6ae326241d7cbc294232d8af8`. La inspección focalizada de ese módulo corroboró los empujes de 0,575 s, con contacto cerca de 0,283 s, el ajuste del ollie según carga y la distinción entre subir, bajar, hacer manual, girar y grindear. Los tiempos nominales de clip del kickflip y el 360 flip son 0,60 y 0,72 s. [Shopify Skate](https://bfcm.shopify.com/skate) · [Módulo público World](https://bfcm.shopify.com/cdn/shopifycloud/data_stories_website/assets/World-bRUAVeRj.js)

El SHA-256 del módulo del mundo fue `1420b376a4800900cf25d0890123733597c2262007295e1eaee1168cb536ed5e`. Los tiempos son observaciones estáticas. El empuje, el pop y el grind de Shopify tienen parámetros propios.

En el video aportado, entre 2 y 3 s se ve un giro sostenido en la rampa. Entre 3 y 4,5 s se aprecia la salida del plano inclinado y, entre 5 y 6,5 s, distintas rotaciones de la tabla con las piernas recogidas. Entre 23 y 26 s queda una postura relajada en reposo. El video muestra Shopify Skate y no incluye las pulsaciones. La vista parcial de REA de esta revisión es `ev_8d6ed0e5e38252412d7b63ea8aadd1e18a8db39ad839e3dbad004928fb6ffbd3`.

## Implementación en FLOWSTATE

La escena `SkatingLab` carga `Board Profile` a 60 Hz. `Reference Profile` conserva el modelo histórico a 30 Hz para comparaciones. El perfil de tabla usa los valores de desplazamiento de Bomb Rush con una equivalencia inicial de una unidad Unity por unidad Unity del referente. La cápsula de FLOWSTATE resuelve suelo, obstáculos y contactos. El alcance de capturas, las transiciones de pared, las ayudas de giro, la cámara y el boost mientras se sostiene la tecla siguen siendo decisiones del laboratorio.

La tabla de FLOWSTATE sigue el agarre de la mano derecha antes de montar. El rig prepara el lanzamiento y suelta la tabla a los 0,23 s. Las ruedas llegan al suelo a los 0,53 s y el cuerpo termina la transferencia de peso a los 0,64 s. El arco sigue el desplazamiento de la cápsula al montar en movimiento. Al desmontar voluntariamente, MAIKOL recoge la tabla hacia la mano. Las poses y trayectorias son originales de FLOWSTATE.

En rodaje, el rig alinea el torso con una inclinación ligera, limita la torsión del pecho y calcula la altura de la pelvis a partir del alcance de ambas piernas. El empuje primero despega el pie trasero de la tabla, lo planta en el suelo y lo devuelve al deck. La pierna delantera conserva su apoyo y recibe el peso. El paso de impulso se acorta si el pie plantado empieza a quedar fuera del alcance de la pierna. La flexión de rodillas aumenta al empujar y al recibir un salto. El giro combina el estado de dirección y el arco del movimiento para desplazar el peso de forma progresiva. En reposo con la tabla en mano, el codo queda cerca del cuerpo y el canto de la tabla se alinea con la palma.

La dirección pivota alrededor del rumbo actual y conserva el desplazamiento al soltar el avance. La pérdida de rodaje libre es de 2,8 unidades/s². El giro máximo pasa de 172°/s a baja velocidad a 116°/s a velocidad de rodaje, con entrada y salida progresivas. Al perder el apoyo de una pendiente ascendente, el laboratorio toma la componente vertical de la velocidad tangente y limita su magnitud a un 70 % del impulso de ollie. Son ajustes de FLOWSTATE. La cámara en tercera persona sigue la trayectoria cuando se deja de mover el ratón.

- `K` monta o desmonta. `W` impulsa, `A / D` trazan la curva y `S` frena. `E` aplica boost de laboratorio y `Shift` derrapa.
- `Espacio` hace ollie. Pulsa `Espacio` otra vez durante la subida para alternar kickflip, heelflip, 360 flip y 360 shove-it. `A + Espacio` hace un varial kickflip y `D + Espacio` hace un impossible. Las combinaciones direccionales se pueden usar al despegar o en la segunda pulsación si el ollie empezó sin truco. Cada ollie admite un truco y la duración se ajusta al tiempo de vuelo estimado.
- En suelo y con velocidad, `T` y `Y` eligen manual o nose manual. En rail eligen crooked o boardslide. `Ctrl izquierdo` suelta el rail.
- `4` lleva a la estación de salto y raíles. `V` cambia de cámara. `F3` muestra telemetría y `F8` exporta el CSV con frecuencia y truco activo.

El modelo de control aéreo y el derrape local adaptan las reglas observadas a la cápsula. La grabación y la evidencia estática permiten comparar trayectorias, apoyos y transiciones. La correspondencia cuadro a cuadro y el tacto de ambos juegos con mando siguen sin medirse.

## Validación del laboratorio

Unity 6000.0.41f1 compiló la revisión y aprobó 27 pruebas EditMode y 17 PlayMode del laboratorio. Las comprobaciones abarcan el giro continuo con inercia, la salida de una rampa sin salto, el traslado entre mano y suelo, la selección de trucos, la postura de ambas piernas en rodaje y las regresiones del perfil histórico.

La toma de 172 fotogramas con mando virtual mostró la transición entre mano y suelo, el empuje, un cambio de rumbo, los dos trucos direccionales, ambos aterrizajes y la recogida de la tabla. Una vez montada, la tabla permaneció entre 0,29 y 0,34 de altura normalizada en pantalla durante la toma. En una muestra anterior sobre suelo plano, la tabla midió aproximadamente 1,85 unidades Unity de largo por 0,49 de ancho. Las rodillas quedaron cerca de 57° y 44° de flexión en esa postura, con el tramo de torso medido a unos 5° de la vertical.
