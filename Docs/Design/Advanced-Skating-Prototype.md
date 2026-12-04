# Prototipo de patinaje de FLOWSTATE

Esta especificación documenta el perfil histórico basado en Jet Set Radio. Para el perfil activo de la tabla, la transición desde la mano y sus controles, consulta [Patinaje de tabla de MAIKOL](Board-Skating-Reference.md).

## Plan de implementación

1. Conservar como línea base el estado de Unity y las pruebas existentes. Usar el informe estático y los registros de REA como referencia matemática.
2. Fijar mediante EditMode los casos de aceleración, rodaje, reversión, radio angular, salto y acumulación de tiempo. Implementar el paso de simulación en unidades originales.
3. Conectar el motor a una sola cápsula en un laboratorio. Dar al controlador existente la autoridad mientras se camina o se ejecuta parkour. Mantener las referencias del laboratorio fuera de las escenas de juego.
4. Añadir contactos con rail, pared y suelo. Validar entrada, continuidad y salida con geometría de prueba y entradas reproducibles.
5. Conectar pose, apoyos, cámara y feedback a la muestra física resultante. Comprobar las transiciones desde y hacia los sistemas existentes.
6. Ejecutar EditMode, PlayMode y una inspección visual. Conciliar los resultados con tolerancias y registrar qué comportamiento procede del binario y cuál es adaptación local.

## Arquitectura

El motor opera una vez por paso nominal de 30 Hz. Usa rapidez firmada, yaw cuantizado y estados de suelo, frenado, aire, grind y wall ride. Un acumulador conserva el tiempo sobrante entre frames y un buffer conserva flancos entre pasos. El adaptador limita a doce pasos por frame y conserva el resto si se acumula un retraso mayor. El perfil convierte longitud por un factor configurable de unidades Unity por U. Para escala `s`, el desplazamiento de un paso es `v × s`, y la rapidez y aceleración equivalentes por segundo son `v × 30 × s` e `incremento × 30² × s`. La física entrega una sola orden de movimiento a la cápsula por paso y usa contacto y desplazamiento realizados para resolver bloqueo, aterrizaje y progreso.

El adaptador está habilitado únicamente en el laboratorio. El `FPSController` conserva la decisión de montar y desmontar, el input existente, graffiti, interacción, parkour y escalada. La presentación consume la muestra física después de resolver el movimiento. Los puntos de rail, enlaces de extremo y superficies de wall ride se autorizan con componentes de escena. La telemetría expresa tanto magnitudes originales como magnitudes convertidas.

| Caso de riesgo | Verificación prevista |
| --- | --- |
| Compresión de varios pasos en un frame de render | Comparar resultados de simulación a 30, 60 y 120 FPS bajo la misma entrada. |
| Cambio de sentido en un límite de frenado | Verificar los intervalos por rapidez y que la transición no invierta el avance antes del cero. |
| Contacto oblicuo y enlace de dos rails | Comprobar conservación de avance, dirección de la muestra y contador de truco. |
| Pérdida de soporte, pared o techo | Validar salida del estado y signo de la rapidez vertical tras colisión. |
| Cambio de dueño de la cápsula | Verificar marcha, graffiti y parkour antes y después de montar y que una única ruta invoque Move. |

## Investigación complementaria

La evidencia de REA de la copia SHA-256 `26f0ab972dc4e78e3d409196b6b3d95f5f64d59ed27043e20315917c7771a998` conserva la relación entre el dispatcher, los callbacks de entidad y el movimiento. El limitador de presentación a 16 o 32 ms y la referencia nominal de 30 Hz describen mecanismos diferentes. La frecuencia observada en cada combinación de modo y hardware queda pendiente de evidencia. El prototipo fija explícitamente 30 pasos por segundo. La conversión provisional del laboratorio es 0,1 unidades Unity por U, editable en el perfil, con una U/paso equivalente a tres unidades Unity/s a esa escala.

La rutina de entrada de wall ride compara el rumbo con 14 563 BAM (≈80°). El valor de 5461 BAM (≈30°) pertenece a continuidad, junto con un margen de 910 BAM en el lado opuesto. La ruta ordinaria vuelve a consultar geometría, exige altura superior al inicio aéreo al entrar y toma el salto antes de actualizar la cuenta o el umbral de truco. Con la cuenta inicial de 15, sale al hacerse negativa. La transición directa de pared a rail queda como extensión autorizada del laboratorio.

El grind reevalúa geometría de cada paso y conserva el contador al recibir otro contacto de rail compatible. El formato de autoría del laboratorio usa recorridos de puntos y enlaces explícitos, puesto que la tolerancia de unión y la topología completa del referente siguen abiertas. La cámara principal original, las poses de contacto de cada pie y la escala física absoluta también quedan abiertas.

La consulta complementaria identificó los conmutadores de 16 y 32 ms en las virtuales de Overlay y DlgBase. El menú de pausa los invoca mediante `0x5CAEF0` y `0x5CAF00`. El suelo, el aire y ambas superficies especiales siguen compartiendo la llamada al controlador `0x4CE4D6`. Para continuidad de pared, `0x4D8F30` conserva unas ventanas de error angular de [−910, 5461) y (−5461, 910] BAM según el lado. La guarda de `0x4D59F0` usa producto escalar contra el plano de salida. Para rail, `0x4D9960` consulta las listas de contacto `+0x408` y `+0x41C`, y `0x4D5270` usa una recta de proyección y redetección. Las tolerancias de recorrido de los enlaces del laboratorio son decisiones locales. Véase el [informe de evidencia](Jet-Set-Radio-PC-Skating-Static-Analysis.md).

## Configuración y uso

Abre `Assets/Experiments/AdvancedSkating/SkatingLab.unity` en Unity y entra en Play Mode. `K` monta o desmonta en suelo. `WASD` dirige, `E` impulsa mientras te desplazas, `Shift` frena y `Espacio` ejecuta un ollie. Pulsa `T` durante la subida para un kickflip o `Y` para un 360 flip. `V` cambia entre la cámara de seguimiento y la primera persona. `Ctrl izquierdo` suelta el rail o la pared. Con mando, el stick mueve, A salta, X hace kickflip, Y hace 360 flip y el gatillo derecho impulsa. Las teclas del perfil `Reference Profile.asset` se pueden editar en el Inspector.

| Tecla | Estación |
| --- | --- |
| 1 | Aceleración y frenado, con marcas cada cinco unidades Unity |
| 2 | Slalom, curva amplia y curva cerrada |
| 3 | Rampas y terreno irregular |
| 4 | Plataforma de salto, rail recto, rail curvo conectado y rail separado |
| 5 | Pared de wall ride, salida hacia rail y obstáculo |
| 6 | Obstáculos de parkour en cuatro alturas |

`F6` reinicia en la estación elegida. `F3` abre el panel de telemetría y `F8` exporta la última sesión montada a `Application.persistentDataPath/SkatingTelemetry`. El CSV guarda pasos, reloj nominal, velocidad interna y convertida, aceleración, giro, contacto, normales, distancia, aire y cadena. La lectura de Hz del HUD se calcula respecto al tiempo real mientras está montado. La medición puede fluctuar al pausar o cambiar de estación.

Para comparar con el modelo plano, reinicia en la estación 1, monta desde reposo y avanza en línea recta manteniendo `W`. Exporta con `F8` y compara `speed_source` con la curva desde el primer paso de avance. Usa `velocity_x` y `velocity_z` para observar el desplazamiento real, que puede diferir del rumbo y de la rapidez interna al rodar marcha atrás o perder tracción.

Para autoría, añade `SkateRail` a un objeto con puntos locales ordenados. El gizmo marca inicio y final. Configura dos extremos recíprocos y colócalos dentro de la distancia de unión. Un tramo puede ser curvo mediante puntos sucesivos. Ajusta radio y ángulo de captura en el perfil del jugador. La geometría visible de un rail del laboratorio prescinde de colisión de choque porque la cápsula ya se posiciona sobre su recorrido. Añade `SkateWallSurface` a un collider sólido para autorizar wall ride. `SkateSurface` selecciona respuesta alterna y modifica nivel de sonido de rueda.

La cámara de seguimiento encuadra los pies, la tabla y la trayectoria. En primera persona la cámara parte de la altura de los ojos y la malla del personaje se oculta de forma reversible para liberar el campo visual. `SkatePresentation` permite ajustar la escala visible de la tabla, la vista inicial, pose, cámara, partículas y audio. La lata copiada al laboratorio se oculta mientras MAIKOL patina. El rig Generic usa el solver de dos huesos de BodyFlow para fijar el pie delantero, recuperar el trasero después del empuje y separar ambos de la tabla durante los flips. El ollie tiene fases de despegue, recogida, extensión y compresión. El contacto de grind usa partículas estiradas con el shader `FLOWSTATE/Graffiti/Cartoon Aerosol Particle`.

El kickflip gira la tabla sobre su eje longitudinal. El 360 flip añade una vuelta de yaw. La entrada simultánea con el salto queda en cola hasta que la cápsula sube, y cada despegue acepta un truco. El 360 flip exige una entrada más temprana por su duración. Mientras se patina, un volumen temporal pone a cero el motion blur heredado de URP para mantener legibles los pies, la tabla y las chispas. Estas poses y el feedback son adaptaciones de FLOWSTATE. La cápsula sigue usando el modelo de salto investigado.

## Compatibilidad

La auditoría mediante Unity MCP observó en Gameplay y CiudadNueva un `FPSController`, un `BodyFlowController`, MAIKOL Generic con Root Motion apagado, graffiti, reputación y emisores de partículas. CiudadNueva tiene además el encuentro de rail de misión, que sigue siendo independiente del motor. Las dos escenas carecen de los componentes del prototipo. El laboratorio reutiliza el jugador, una cámara y una cápsula activa. Sus controles siguen el Input Manager existente y la entrada analógica adicional se lee con Input System 1.13.1. En las escenas inspeccionadas no hay Brain ni cámara de Cinemachine activos en la ruta normal del jugador. El proyecto mantiene los paquetes y ajustes existentes.

En las escenas de producción, los dos campos nuevos de FPSController quedan sin asignar y se toma la ruta de patinaje preexistente. En el laboratorio, montar desvía únicamente el paso de movimiento hacia la cápsula existente. Graffiti, teletransporte y pérdida de permiso de movimiento desmontan el modo. Pausa silencia el feedback y limpia los flancos. El laboratorio no instala UI de graffiti ni las misiones de CiudadNueva. La integración de interacciones y cinematics con el prototipo requiere ensayo con sus objetos de escena al pasar de esta fase aislada.

Para la operación de cápsula se corroboraron `Move` y su estado de contacto contra la referencia de Unity 6000.0. [CharacterController.Move](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/CharacterController.Move.html) · [CharacterController.isGrounded](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/CharacterController-isGrounded.html)

## Validación en Unity

La línea base fue de 152 pruebas EditMode aprobadas en Unity 6000.0.41f1. Las pruebas matemáticas adicionales comprueban la curva plana, el límite firmado, el frenado, el ápice y la independencia de la simulación con entradas de frame de 30, 60 y 120 Hz. Las pruebas del laboratorio usan la cápsula y la geometría guardada para verificar aterrizaje, rampa, colisión frontal, enganche y enlace de rail, impulso de pared, devolución del control a FPS por graffiti o teletransporte y un vault real después de desmontar.

Las regresiones de rail reprodujeron dos fallos. Salir voluntariamente podía provocar un reenganche inmediato. Rodar de espaldas podía invertir el avance al enganchar. La captura del último rail queda inhibida hasta salir de su radio de contacto y la selección de la tangente usa la dirección efectiva de desplazamiento. Los demás rails siguen disponibles durante la salida.

Las pruebas dedicadas se encuentran en `SkateMotorTests`, `SkateRailTests`, `SkatePresentationTests` y el ensamblado PlayMode `FLOWSTATE.Skating.PlayTests`. Se ejecutan desde el Test Runner del editor. Las pruebas PlayMode cargan el laboratorio desde su archivo de escena para mantenerlo fuera de Build Settings.

| Ejecución en Unity 6000.0.41f1 | Aprobadas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: |
| EditMode completo, línea base | 152 | 0 | 0 |
| EditMode completo, versión final | 177 | 0 | 0 |
| PlayMode completo, versión final | 40 | 0 | 0 |
| PlayMode del laboratorio, versión final | 8 | 0 | 0 |

La ejecución EditMode completa se corroboró con el XML NUnit de Unity. El dominio se recarga durante las pruebas de movimiento existentes y la respuesta de seguimiento MCP puede quedar incompleta. La ejecución PlayMode completa se corroboró con el resumen del Test Runner recibido por MCP.

La revisión de cámara, rig y VFX se comprobó con 113 pruebas EditMode pertinentes y las 11 pruebas PlayMode del laboratorio. Las nuevas regresiones cubren la posición de la tabla en pantalla, su escala, la visibilidad de la lata, la activación reversible del perfil de nitidez, los dos ejes de rotación y el shader de las chispas. La inspección visual incluyó rodaje, giro de tabla y grind.

En una comprobación en primera persona sobre la recta, Unity exportó 61 muestras de simulación. Con entrada de avance constante, a los 2,033 s nominales el estado era `Grounded`, la rapidez 1,562995 U/paso y el desplazamiento acumulado 6,242611 unidades Unity. A escala 0,1, la última velocidad fue 4,688988 unidades Unity/s. La comparación de las 61 muestras con `v[n] = (1/0,54) × (1 − 0,97ⁿ)` dio un error máximo de 0,00000012 U/paso en rapidez interna y de 0,000013 unidades Unity/s en velocidad longitudinal de la cápsula. El HUD, la vista del laboratorio y la salida CSV fueron comprobados en Play Mode. Esta muestra utiliza los pasos ordenados desde el editor y valida la integración del prototipo y la conversión de magnitudes.

## Clasificación de fidelidad

| Comportamiento | Clasificación y alcance |
| --- | --- |
| Ganancia de avance, objetivos y límite firmado | **Equivalencia matemática verificada** para la rama plana base. Tolerancia de pruebas de rapidez 0,00001 U/paso y determinismo de 60 pasos con muestras de render de 30, 60 y 120 Hz. |
| Reversión, rodaje y salto mantenido | **Equivalencia matemática verificada** en los casos cerrados. Prueba del frenado de 21 decrementos y 25 U dentro de 0,00002 U, rodaje desde 2,5 hasta el umbral y suma de 17 U en el ápice ideal. |
| Salto, rail unido, pared, parkour y cambio a graffiti | **Comportamiento funcional comprobado del prototipo** en Unity. El ápice con la cápsula se comprueba a 1,70 unidades Unity con tolerancia de 0,07 y la rapidez al saltar de la pared dentro de 0,001 U/paso respecto a la entrada. La equivalencia funcional con el juego de referencia sigue **pendiente de evidencia dinámica**, especialmente en los contactos simultáneos. |
| Escala, respuesta a caras oblicuas, enganche de rail y volumen de contacto | **Adaptación específica de FLOWSTATE** con parámetros editables. La conversión es aritméticamente válida bajo la escala escogida. La escala en metros de la referencia sigue pendiente. |
| Curva por inclinación, grabado de poses, fase del empuje y cámara | **Aproximación de prototipo** con parámetros iniciales y contacto real, pendiente de calibración perceptual. Las políticas de pose, sonido y encuadre son propias. |
| Variantes de terreno, contacto por pie, recursos y cadencia efectiva de Jet Set Radio | **Pendiente de evidencia** para las ramas y parámetros que el informe estático no determinó. |
