# FLOWSTATE — COMPLETE HIGH-FIDELITY SKATEBOARD SYSTEM

## DIRECTIVA PRINCIPAL

Actúa como el equipo senior de desarrollo de videojuegos definido en AGENTS.md, utilizando todas las herramientas y Skills pertinentes instaladas en FLOWSTATE.

Tu objetivo es investigar, reproducir funcionalmente, implementar, validar y posteriormente mejorar un sistema COMPLETO de skateboard de calidad profesional.

No quiero una mecánica aislada, un controlador genérico, una simple modificación del FPSController ni un conjunto superficial de animaciones.

Quiero desarrollar un sistema integral de skateboard que alcance la mayor fidelidad funcional y visual demostrable respecto a las referencias proporcionadas y que posteriormente supere sus limitaciones mediante características propias de FLOWSTATE.

La implementación anterior no ha cumplido satisfactoriamente este objetivo. Debes auditarla y corregirla.

La metodología obligatoria es:

INVESTIGAR → REPRODUCIR → VALIDAR → CORREGIR → MEJORAR → INTEGRAR.

No alteres arbitrariamente el comportamiento de las referencias durante la etapa de reproducción.

---

## 1. FUENTES OBLIGATORIAS

### Referencia principal de skateboard

Bomb Rush Cyberfunk, instalación oficial de Steam:

E:\SteamLibrary\steamapps\common\BombRushCyberfunk

Ensamblado administrado principal:

E:\SteamLibrary\steamapps\common\BombRushCyberfunk\Bomb Rush Cyberfunk_Data\Managed\Assembly-CSharp.dll

### Referencia web

https://bfcm.shopify.com/skate

Investiga su sistema de skateboard, animaciones, físicas, controles, comportamiento corporal, trucos y transiciones.

### Referencia complementaria

Jet Set Radio para PC.

Reutiliza el informe Jet-Set-Radio-PC-Skating-Static-Analysis.md y el paquete de 504 registros de evidencia REA generado anteriormente.

Utiliza Jet Set Radio especialmente para investigar momentum, aceleración, frenado y fluidez arcade.

### Proyecto de destino

FLOWSTATE, Unity.

Personaje principal: MAIKOL.

Respeta su rig, identidad visual, arquitectura, sistemas de parkour, graffiti, interacciones y narrativa.

---

## 2. HERRAMIENTAS DISPONIBLES

Ya están instaladas y configuradas:

- REA MCP 6.10.1.
- Skill reverse-engineer-anything versión 63.
- Ghidra 12.2.
- Java JDK 25.
- Node.js 24.22.3.
- .NET SDK 10.0.400.
- ILSpy CLI 11.2.0.10050.
- Unity MCP.
- Blender MCP.
- Playwright.
- Context7.
- Superpowers.
- Skills especializadas de FLOWSTATE.

Utiliza las herramientas adecuadas para cada tarea.

No repitas instalaciones ni diagnósticos ya realizados, excepto cuando exista un fallo concreto.

No utilices Ghidra innecesariamente para investigar código administrado que pueda analizarse mediante ILSpy y REA.

---

## 3. INVESTIGACIÓN DE BOMB RUSH CYBERFUNK

ILSpy ya ha leído correctamente Assembly-CSharp.dll.

Se han identificado, entre otras, las siguientes clases reales:

- Reptile.Player
- Reptile.MovementMotor
- Reptile.MovementStats
- Reptile.PlayerIK
- Reptile.PlayerMoveStyleProps
- Reptile.GrindAbility
- Reptile.AirTrickAbility
- Reptile.GroundTrickAbility
- Reptile.GrindLine
- Reptile.GrindNode
- Reptile.GrindPath
- Reptile.SplineBasedGrindLineGenerator
- Reptile.AnimationAssetManager
- Reptile.AnimationEventRelay
- Reptile.Player.AnimInfo
- Reptile.Player.Trick
- Reptile.PlayerVisualEffects
- Reptile.CameraModeGrind

Estas clases son puntos iniciales de investigación, no un límite.

Utiliza REA e ILSpy para investigar sus métodos, campos, estados, relaciones, parámetros, dependencias y flujos funcionales.

Sigue las referencias hacia cualquier otra clase relevante, aunque su nombre no contenga Skateboard, Player o Movement.

Determina:

- Cómo se procesa el input.
- Cómo se calcula el desplazamiento.
- Cómo se actualiza el motor físico.
- Cómo cambia el estilo de movimiento.
- Cómo funciona la propulsión.
- Cómo se conserva y pierde velocidad.
- Cómo se seleccionan los trucos.
- Cómo funcionan las transiciones entre habilidades.
- Cómo se coordina el Animator.
- Cómo se posicionan los objetos asociados al skateboard.
- Cómo se sincronizan las animaciones con la lógica física.
- Cómo se gestionan grinds, pendientes, saltos y colisiones.

Realiza análisis de solo lectura sobre los archivos autorizados.

Utiliza los comportamientos, especificaciones y relaciones funcionales recuperadas para desarrollar código propio en FLOWSTATE.

No copies código propietario descompilado al proyecto ni eludas mecanismos de protección.

---

## 4. INVESTIGACIÓN DE SHOPIFY SKATE

Utiliza Playwright, REA y las herramientas de navegador disponibles.

Accede realmente a la aplicación.

Examina los recursos accesibles legítimamente desde el cliente, su documentación, comportamiento interactivo y posibles licencias.

Investiga:

- Character controller.
- Skateboard controller.
- Procesamiento de inputs.
- Curvas de movimiento.
- Simulación física.
- Estados de locomoción.
- Sistema de trucos.
- Sistema de grinding.
- Sistema de manuales.
- Transformaciones del skateboard.
- Animaciones y curvas.
- Contacto de los pies.
- Inclinación corporal.
- Rotaciones.
- Transiciones.
- Sincronización entre personaje y tabla.

No te limites a leer una descripción comercial de la página.

Si existe código o recursos con una licencia compatible, considera su reutilización directa respetando dicha licencia.

No interpretes que un recurso es reutilizable simplemente porque puede descargarse desde el navegador.

Si la aplicación no puede ejecutarse o inspeccionarse correctamente, informa el impedimento y utiliza las evidencias observables disponibles.

---

## 5. ESPECIFICACIÓN COMPARATIVA

Antes de implementar, establece una comparación técnica entre Shopify Skate, Bomb Rush Cyberfunk y Jet Set Radio.

Para cada mecánica registra:

- Comportamiento observado.
- Fuente de evidencia.
- Parámetros recuperados.
- Fórmulas o reglas funcionales.
- Estados y transiciones.
- Diferencias entre referentes.
- Nivel de confianza.
- Método de reproducción.
- Método de validación.

Crea perfiles independientes de comportamiento cuando los referentes sean incompatibles entre sí.

No mezcles arbitrariamente parámetros de diferentes juegos.

Utiliza Bomb Rush Cyberfunk y Shopify Skate como referencias principales de skateboard. Utiliza Jet Set Radio como referencia complementaria de movimiento arcade.

---

## 6. AUDITORÍA DE FLOWSTATE

Inspecciona mediante Unity MCP:

- FPSController.
- Sistemas de movimiento existentes.
- Sistema de parkour.
- Sistema de skateboard previamente desarrollado.
- Input System.
- Animator de MAIKOL.
- Rig y jerarquía de huesos.
- Animaciones existentes.
- Cámara FPS.
- Cinemachine.
- Sistemas de físicas.
- Colisiones.
- Graffiti.
- Interacciones.
- Misiones.
- Reputación.
- Sistemas de game feel.

Identifica los problemas de la implementación anterior.

Comprueba qué características funcionan realmente y cuáles solamente existen como scripts, componentes o estados incompletos.

Conserva las partes correctas y sustituye o refactoriza las deficientes.

Establece una línea base de pruebas y mantén los cambios reversibles.

---

## 7. SISTEMA COMPLETO DE LOCOMOCIÓN

Desarrolla un controlador de skateboard especializado, no una variante superficial del movimiento a pie.

Investiga e implementa:

- Idle sobre la tabla.
- Arranque desde reposo.
- Propulsión con una pierna.
- Propulsión repetida.
- Aceleración progresiva.
- Velocidad de crucero.
- Velocidad máxima.
- Momentum.
- Inercia.
- Fricción de ruedas.
- Resistencia al desplazamiento.
- Frenado activo.
- Frenado pasivo.
- Foot brake.
- Derrapes.
- Powerslide.
- Carving.
- Giros cerrados.
- Giros abiertos.
- Contrarrotación corporal.
- Movimiento hacia atrás.
- Switch stance.
- Fakie.
- Transferencia de peso.
- Pendientes ascendentes y descendentes.
- Rampas.
- Superficies irregulares.
- Cambios de material.
- Colisiones con obstáculos.
- Pérdida y recuperación de equilibrio.
- Conservación de velocidad entre habilidades.

La simulación debe funcionar de manera estable e independiente del framerate de renderizado.

Los comportamientos deben basarse en evidencia cuando exista y parametrizarse cuando sean extensiones propias.

---

## 8. INTERACCIÓN COMPLETA CON EL SKATEBOARD

Implementa todas las modalidades de interacción entre MAIKOL y su tabla.

### Transporte

- Sostener la tabla en la mano.
- Idle transportando la tabla.
- Caminar transportando la tabla.
- Correr transportando la tabla.
- Saltar mientras transporta la tabla, cuando sea compatible.
- Posicionamiento coherente de la mano y el agarre.

### Equipamiento

- Preparación corporal.
- Movimiento del brazo.
- Liberación de la tabla.
- Trayectoria física o controlada.
- Rotación de la tabla.
- Contacto de las ruedas con el suelo.
- Posicionamiento del pie de apoyo.
- Transferencia de peso.
- Montaje dinámico.
- Inicio de la propulsión.

### Desmontaje

- Desmontaje estando detenido.
- Desmontaje en movimiento.
- Recogida de la tabla.
- Transición hacia caminar.
- Transición hacia correr.
- Transición hacia parkour.

No teletransportes visualmente la tabla entre la mano y los pies.

Utiliza eventos de animación, anclajes, constraints, IK y estados físicos para sincronizar cada etapa.

---

## 9. SISTEMA COMPLETO DE TRUCOS

Investiga primero los trucos presentes en los referentes.

Desarrolla una arquitectura extensible que permita implementar, como mínimo, los siguientes comportamientos cuando sean compatibles con la simulación:

### Trucos básicos

- Ollie.
- Nollie.
- Bunny hop.

### Flip tricks

- Kickflip.
- Heelflip.
- Pop shuv-it.
- Frontside shuv-it.
- Varial kickflip.
- Varial heelflip.
- Tre flip.
- Hardflip.
- Inward heelflip.
- Impossible.

### Rotaciones

- Frontside 180.
- Backside 180.
- Rotaciones de 360 grados.
- Combinaciones de giro corporal y flip.

### Grabs

- Indy.
- Melon.
- Nosegrab.
- Tailgrab.
- Otros grabs compatibles.

Cada truco debe disponer de:

- Condiciones de entrada.
- Input correspondiente.
- Anticipación.
- Impulso.
- Trayectoria.
- Rotación de la tabla.
- Movimiento corporal.
- Posicionamiento de manos y pies.
- Ventana de recepción.
- Recuperación.
- Condiciones de aterrizaje.
- Transiciones hacia otros trucos.
- Feedback visual y sonoro.

No simules trucos únicamente rotando la tabla mientras MAIKOL permanece inmóvil.

El personaje y la tabla deben comportarse como un sistema coordinado.

Los trucos adicionales que no existan en los referentes deben clasificarse como extensiones originales de FLOWSTATE.

---

## 10. SISTEMA DE GRINDING AVANZADO

Investiga profundamente Reptile.GrindAbility, GrindLine, GrindNode, GrindPath y las clases relacionadas.

Implementa un sistema profesional de grinding que contemple:

- Detección de barandillas y bordes.
- Evaluación del ángulo de entrada.
- Evaluación de velocidad.
- Predicción de contacto.
- Enganche dinámico.
- Alineación.
- Adaptación a pendientes.
- Barandillas curvas.
- Trayectorias conectadas.
- Cambios de dirección.
- Conservación del momentum.
- Fricción.
- Saltos entre grinds.
- Cambio de postura.
- Trucos durante grinding.
- Salida voluntaria.
- Salida al finalizar una trayectoria.
- Recuperación del equilibrio.
- Aterrizaje posterior.

Incluye soporte para posturas diferenciadas, como:

- 50-50 grind.
- 5-0 grind.
- Nosegrind.
- Crooked grind.
- Smith grind.
- Feeble grind.
- Boardslide.
- Lipslide.
- Noseslide.
- Tailslide.
- Bluntslide.

Cada postura debe modificar coherentemente los puntos de contacto, orientación de la tabla y posición corporal.

Desarrolla herramientas de autoría para configurar superficies y trayectorias de grinding dentro de Unity.

No obligues a programar individualmente cada barandilla.

---

## 11. MANUALES Y EQUILIBRIO

Implementa:

- Manual.
- Nose manual.
- Transición desde locomoción.
- Transición desde trucos aéreos.
- Transición desde grinding.
- Cambio dinámico del centro de gravedad.
- Inclinación de la tabla.
- Contacto coherente de las ruedas.
- Posicionamiento corporal.
- Recuperación.
- Pérdida de equilibrio.
- Salida hacia otros trucos.

Estudia cómo se utilizan los manuales para conectar combos y conservar la fluidez del desplazamiento.

---

## 12. MOVIMIENTO AVANZADO Y COMBOS

Desarrolla la interacción entre:

- Wall rides.
- Wall jumps.
- Rampas.
- Quarter pipes.
- Half pipes.
- Transferencias entre rampas.
- Boost.
- Saltos encadenados.
- Trucos aéreos.
- Grinding.
- Manuales.
- Parkour.
- Cambios de modalidad.

Investiga el sistema de combos, puntuación y continuidad de trucos de las referencias.

Diseña un sistema extensible de combos propio de FLOWSTATE.

No introduzcas restricciones innecesarias que destruyan la fluidez del movimiento.

---

## 13. ANIMACIÓN DE CUERPO COMPLETO

La animación tiene la misma prioridad que la programación de gameplay.

Analiza las referencias visualmente, cuadro a cuadro cuando sea posible.

Investiga:

- Siluetas corporales.
- Poses principales.
- Rotaciones articulares.
- Anticipaciones.
- Transferencias de peso.
- Movimiento de brazos.
- Rotación del torso.
- Movimiento de cadera.
- Flexión de rodillas.
- Movimiento de tobillos.
- Contacto de los pies.
- Contacto de las manos.
- Compresión durante aterrizajes.
- Recuperación.
- Ritmo de propulsión.
- Timing de trucos.

Crea AnimationClips originales, curvas de animación, poses y sistemas procedurales de alta calidad.

Cuando existan animaciones autorizadas para reutilización, realiza retargeting y adaptación al rig real de MAIKOL.

Comprueba si el personaje continúa utilizando un rig Generic. No asumas un Avatar Humanoid inexistente.

Utiliza Unity MCP, Blender MCP, Animation Rigging u otras herramientas disponibles cuando sean pertinentes.

Genera todas las animaciones necesarias para:

- Transporte.
- Equipamiento.
- Desmontaje.
- Locomoción.
- Propulsión.
- Giros.
- Carving.
- Frenado.
- Derrapes.
- Saltos.
- Trucos.
- Grinds.
- Manuales.
- Wall rides.
- Caídas.
- Recuperaciones.
- Transiciones hacia parkour.
- Transiciones hacia caminar.
- Transiciones hacia correr.

No acepto clips vacíos, animaciones estáticas disfrazadas de movimiento, interpolaciones robóticas ni reutilización genérica de animaciones que no correspondan a la acción.

No reutilices animaciones propietarias sin autorización.

---

## 14. ANIMACIÓN PROCEDURAL E IK

Implementa una representación corporal que responda dinámicamente a la simulación.

Incluye, según la viabilidad del rig:

- Foot IK.
- Hand IK.
- Transferencia procedural de peso.
- Inclinación corporal.
- Compensación de cadera.
- Flexión dinámica de rodillas.
- Contrarrotación del torso.
- Adaptación de pies a la tabla.
- Adaptación de pies a superficies.
- Contacto durante la propulsión.
- Contacto durante grinding.
- Posicionamiento de manos durante grabs.
- Anticipación de impactos.
- Compresión de aterrizajes.
- Recuperación elástica corporal.

Combina animaciones originales y sistemas procedurales cuando sea técnicamente superior.

La representación corporal debe reaccionar a la velocidad, aceleración, dirección, gravedad, pendientes y estado actual.

Evita que los pies atraviesen la tabla o se deslicen incorrectamente sobre ella.

---

## 15. FÍSICAS Y REPRESENTACIÓN DEL SKATEBOARD

La tabla debe ser un elemento funcional y visualmente coherente.

Investiga e implementa:

- Transformaciones de la tabla.
- Rotación de ruedas.
- Orientación de ejes.
- Inclinación durante giros.
- Contacto con superficies.
- Puntos de apoyo.
- Respuesta a pendientes.
- Rotaciones durante trucos.
- Trayectorias aéreas.
- Contacto con barandillas.
- Rebotes.
- Aterrizajes.
- Recuperación.

Separa adecuadamente la simulación de gameplay de las físicas visuales cuando sea necesario para mantener estabilidad, precisión y control arcade.

No sacrifiques la jugabilidad por una simulación física innecesariamente compleja.

---

## 16. GAME FEEL Y CÁMARA

Integra:

- Sonidos de rodamiento.
- Variaciones por superficie.
- Sonidos de propulsión.
- Sonidos de aterrizaje.
- Sonidos de grinding.
- Chispas.
- Partículas.
- Derrapes.
- Feedback de velocidad.
- Feedback de trucos.
- Feedback de combos.
- Vibración de mando configurable.
- Respuesta de cámara.
- Inclinación moderada de cámara.
- FOV dinámico configurable.
- Anticipación de movimientos.
- Compresión durante aterrizajes.
- Estabilización visual.

Utiliza recursos originales o autorizados.

No introduzcas motion blur.

Respeta el estilo visual y audiovisual de FLOWSTATE.

---

## 17. INTEGRACIÓN CON FLOWSTATE

El skateboard debe formar parte del ecosistema de gameplay existente.

No debe sentirse como un minijuego desconectado.

Integra transiciones fluidas entre:

- Caminar.
- Correr.
- Skateboard.
- Parkour.
- Escalada.
- Saltos.
- Grinding.
- Wall ride.
- Graffiti.
- Interacciones.
- Misiones.
- Combate, cuando esté implementado.

Establece una autoridad única sobre el movimiento para evitar conflictos entre controladores.

Permite utilizar las mecánicas para explorar la ciudad de manera creativa y continua.

Preserva las funcionalidades existentes.

---

## 18. VALIDACIÓN VISUAL OBLIGATORIA

Crea una escena aislada de desarrollo y pruebas de skateboard.

Incluye:

- Rectas de aceleración.
- Zonas de frenado.
- Curvas.
- Slalom.
- Rampas.
- Quarter pipes.
- Half pipes.
- Barandillas.
- Bordes.
- Paredes.
- Desniveles.
- Plataformas.
- Zonas de trucos.
- Transiciones entre skate y parkour.

Crea cámaras de diagnóstico temporales:

- Primera persona.
- Tercera persona.
- Vista lateral.
- Vista frontal.
- Vista cercana de los pies y la tabla.

Las cámaras de diagnóstico no deben modificar definitivamente la cámara FPS de FLOWSTATE.

Ejecuta realmente el prototipo.

Captura secuencias visuales utilizando las herramientas disponibles.

Compara las animaciones y comportamientos con los referentes.

No declares que una animación es correcta solamente porque existe un AnimationClip, porque cambia el Animator o porque el código compila.

---

## 19. VALIDACIÓN MATEMÁTICA Y FUNCIONAL

Desarrolla pruebas y telemetría para medir:

- Curvas de aceleración.
- Velocidad máxima.
- Distancia de frenado.
- Radio de giro.
- Velocidad angular.
- Altura de salto.
- Tiempo en el aire.
- Trayectorias.
- Duración de trucos.
- Conservación de momentum.
- Contacto de los pies.
- Duración de transiciones.
- Entrada y salida de grinding.
- Estabilidad de manuales.
- Respuesta a pendientes.
- Independencia del framerate.

Establece tolerancias medibles basadas en las evidencias disponibles.

Ejecuta pruebas EditMode y PlayMode.

Comprueba las regresiones respecto a la línea base del proyecto.

No declares pruebas aprobadas que no hayan sido ejecutadas.

---

## 20. MEJORAS EXCLUSIVAS DE FLOWSTATE

Solo después de validar la reproducción funcional de cada módulo, desarrolla mejoras propias:

- Mayor fluidez entre modalidades.
- Animación procedural más expresiva.
- Mejor adaptación corporal a superficies.
- Mayor continuidad entre trucos.
- Mejor respuesta al input.
- Mejor transición entre skate y parkour.
- Integración con graffiti y exploración urbana.
- Mayor libertad de desplazamiento.
- Mejor accesibilidad.
- Mejor estabilidad física.
- Mejor feedback audiovisual.
- Identidad propia.

Compara el comportamiento base y el mejorado utilizando perfiles configurables.

No elimines las configuraciones de referencia.

No consideres una característica superior solamente porque sea más compleja: demuestra sus ventajas mediante pruebas y gameplay.

---

## 21. REGLAS DE EJECUCIÓN

Trabaja de manera autónoma dentro del alcance autorizado.

No te detengas después de elaborar un plan.

No entregues únicamente documentación.

No desarrolles sistemas genéricos ignorando las referencias.

No inventes resultados de investigación.

No confundas código funcional con gameplay de calidad.

No declares equivalencia sin evidencia.

No copies código, animaciones ni recursos propietarios sin autorización.

No eludas protecciones.

Mantén los archivos propietarios de investigación fuera del repositorio distribuible.

No modifiques sistemas ajenos al alcance.

No realices cambios destructivos.

No realices commits ni push sin autorización.

No introduzcas nuevas dependencias sin justificación.

---

## 22. ORDEN DE IMPLEMENTACIÓN

Divide el trabajo en entregas funcionales:

FASE A — Investigación y auditoría.

FASE B — Núcleo de físicas y locomoción.

FASE C — Animaciones de locomoción y sincronización de pies.

FASE D — Transporte, equipamiento y desmontaje.

FASE E — Saltos y trucos.

FASE F — Grinding.

FASE G — Manuales y equilibrio.

FASE H — Rampas, wall rides y movimiento avanzado.

FASE I — Combos y game feel.

FASE J — Integración con parkour, graffiti e interacciones.

FASE K — Mejoras originales de FLOWSTATE.

FASE L — Validación integral.

En cada fase:

1. Investiga las evidencias pertinentes.
2. Define criterios de aceptación.
3. Implementa.
4. Ejecuta Unity.
5. Comprueba el comportamiento.
6. Compara.
7. Corrige las diferencias.
8. Registra los resultados.
9. Continúa con la siguiente fase cuando los fallos críticos estén resueltos.

No abandones las fases posteriores ni reduzcas el objetivo exclusivamente al equipamiento del skateboard.

---

## 23. OPTIMIZACIÓN DEL CONSUMO

Utiliza eficientemente el contexto y las herramientas.

- No cargues los 504 registros de REA simultáneamente si solo necesitas una parte.
- Investiga clases y métodos específicos.
- Reutiliza evidencias verificadas.
- Evita llamadas MCP redundantes.
- Evita documentación repetitiva.
- Mantén un registro compacto de decisiones y progreso.
- Conserva los resultados de investigación entre fases.
- Prioriza la implementación efectiva y las pruebas.

Si alcanzas una limitación de contexto, guarda el estado técnico necesario para continuar sin repetir la investigación.

---

## DIRECTIVA FINAL

Comienza inmediatamente.

Utiliza REA, ILSpy y Playwright para investigar las referencias reales.

Audita la implementación anterior de FLOWSTATE.

Desarrolla el sistema completo de skateboard, incluyendo físicas, movimiento, animaciones, trucos, grinding, manuales, equipamiento, transiciones, interacción con parkour y game feel.

No reduzcas el alcance a una sola mecánica.

La primera meta es conseguir la máxima fidelidad demostrable a las referencias.

La segunda es desarrollar una versión mejorada, original y específicamente diseñada para FLOWSTATE.

El resultado debe ser un sistema profesional, jugable, fluido, expresivo, modular, configurable y validado visual y funcionalmente dentro de Unity.