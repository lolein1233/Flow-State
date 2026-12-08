# Investigación de skate de FLOWSTATE

## Fase 1 · 29 de noviembre de 2026

- **VERIFIED · Conexión.** REA enumeró Chrome `158.0.8127.88` en `http://127.0.0.1:9222`. El filtro `https://bfcm.shop` devolvió cero páginas porque el target visible estaba en `https://bfcm.shopify.com/skate`. Evidencias `ev_7075cb0f686adc2992e5b66293724dee99d70b8c8f44514818b8ed4e8a14066c` y `ev_10e1f38a1fb38b715798b452ea64683a5ece48a889af61cf1b350e94a7e3310b`.
- **VERIFIED · Inspección.** `inspect_web_page` confirmó el canvas y el inventario de scripts en el target `725BCE554632BDA00334A045ED798F23`. REA observó `Game-CGXNv-mT.js` y `World-LA0fUH4w.js`. La inspección empezó con la página cargada. Evidencia `ev_4828379555022fc26c39507fa06db248da50b4fbb9f3f066a5f21439923e75ae`.
- **Avance recuperado.** Se localizaron las notas de [rodaje](../../Docs/Design/Skate-Motion-Profiles.md), [integración](../../Docs/Design/Skateboard-Integration.md) y [referencias](../../Docs/Design/Board-Skating-Reference.md). Existen los paquetes REA históricos de Shopify y Bomb Rush Cyberfunk en `C:/Users/alons/Documents/`, además de dos scripts del 28 de noviembre en el directorio temporal citado por las notas. Los nombres de la build actual difieren.
- **VERIFIED · Identidad de scripts.** Los SHA-256 de los dos archivos HTTPS examinados coincidieron con los hashes registrados por CDP en la inspección. `analyze_javascript_application` dejó evidencia parcial `ev_8345c94c10407191d670c081f12fb0482747a8b21db09b65b16d1166d4a7f6e1` después de agotar el plazo de 22 000 ms en `World`. Una lectura AST delimitada localizó en `World` la clase de locomoción y los métodos `stepPhysics`, `stepRiding`, `stepPush`, `applySlopeGravity`, `steerTurn` y `updateCarveLean`.
- **VERIFIED · Motor de rodaje.** El adaptador de input y paso fijo y el controlador viven en `World`. Se identificaron el paso de 20 ms, las ramas de empuje, la resistencia, el frenado, el giro y la inclinación asociada. Se separaron el tope por empuje y el umbral de reducción de exceso de velocidad. El análisis detallado y sus límites quedan en [locomoción](02_MOVEMENT.md).
- **VERIFIED · Persistencia.** REA exportó cinco registros a `C:/Users/alons/Documents/FLOWSTATE-Shopify-Skate-Phase1-REA-20261129.json`. El archivo contiene las inspecciones y el análisis parcial. Los scripts completos quedan fuera de la documentación y del paquete REA exportado.
- **Cierre de fase 1.** Se documentaron la cadena de carga, la locomoción y sus dependencias inmediatas. La comprobación cuantitativa en el navegador, la investigación completa de animación y trucos, y la integración de Unity quedan para fases posteriores. [Validación y protocolo de reproducción](07_VALIDATION.md)

## Índice para retomar

1. [Análisis web y evidencias REA](01_WEB_ANALYSIS.md)
2. [Locomoción y parámetros](02_MOVEMENT.md)
3. [Física en el límite del rodaje](03_PHYSICS.md)
4. [Animación vinculada a locomoción](04_ANIMATION.md)
5. [Trucos e interacciones pendientes](05_TRICKS.md)
6. [Integración futura en Unity](06_UNITY_ARCHITECTURE.md)
7. [Validación y reproducción](07_VALIDATION.md)

## Fase 2 · 29 de noviembre de 2026

- Alcance de esta fase. Verificación en navegador del motor de rodaje y lectura de la física ordinaria de contacto, rampa, salto y aterrizaje. La investigación sigue siendo documental.
- **VERIFIED · Reconexión.** REA volvió a enumerar el target de Shopify e inspeccionó la pestaña. Evidencias ev_30ce9576b11fb68ccc0abf3172f603bb1a9188f8522a92d0e558fb7731af9ffb y ev_39af61065a162fb7affcc13a967c8dee8496c5bb17bfd4948530809f7e9a5d61. El SHA-256 de World-LA0fUH4w.js sigue siendo f8aad191bb62a6f14a3d217b5013b585c97458891923884f6cbefcbe8b7cf308 y coincide con la copia HTTPS examinada.
- **VERIFIED · Física estática.** Se siguieron la depenetración de la cápsula, la pérdida de apoyo en cresta, el impulso de salto, la integración de vuelo y la recepción. Las anclas están identificadas en la build anterior. La captura de juego está en preparación.
- **VERIFIED · Primera traza de juego.** Se activó la pestaña ya cargada sin recargarla. El salto cargado, el aterrizaje y el frenado quedaron registrados por paso. Se está contrastando el giro y la carga corta con una secuencia sincronizada a los pasos de simulación.

- **VERIFIED · Cierre de fase 2.** Se verificaron por código el apoyo, la depenetración, la cresta, la trayectoria aérea y la recepción. La traza de juego confirma el salto cargado en llano, la gravedad aérea, el rodaje libre y el freno. Se conservaron la selección de REA y los datos por paso. [Física](03_PHYSICS.md#fase-2-de-física) · [Protocolo, resultados y límites](07_VALIDATION.md#fase-2-ejecutada)
- **Para retomar.** La comparación corporal y de tabla sigue pendiente en [animación](04_ANIMATION.md). También quedan pendientes mediciones de giro, salto corto y superficies no planas.


## Revisión de patinaje de MAIKOL · 4 de diciembre de 2026

- **Implementado en SkatingLab.** Curvas originales de cuerpo para el empuje y reposo montado. El movimiento del perfil Shopify aplica un giro progresivo y disipa el exceso de velocidad. La tabla usa su geometría para el recorrido lateral y coordina mano y pies al montar y recoger. Los flips y giros separan la pose de salida, rotación y recepción.
- **Validación en Unity.** 36 EditMode y 21 PlayMode, todos aprobados. La toma de 176 fotogramas incluye tabla en mano, colocación, reposo montado, empuje, giro, kickflip, aterrizaje, frenada y recogida. En la toma final la palma quedó a unos 2 cm del canto a los 0,42 s desde el inicio de la recogida. La escena usa Shopify a 50 Hz.
- **Alcance.** La revisión visual se hizo en el laboratorio. Gameplay, Ciudad Nueva y Obra conservan su conexión previa al sistema de skate. [Toma local en Unity](<C:/Users/alons/Documents/FLOWSTATE-Skate-QA-20261204/MAIKOL-Ciclo-de-Skate.mp4>)

