# Shopify Skate en el navegador

## Target y cobertura

| Operación REA | Evidencia | Resultado |
|---|---|---|
| `list_browser_targets` con `https://bfcm.shop` | `ev_7075cb0f686adc2992e5b66293724dee99d70b8c8f44514818b8ed4e8a14066c` | Chrome respondió. Cero páginas coincidieron con ese origen exacto. La portada consultada por HTTPS redirigió a `https://bfcm.shopify.com/`. |
| `list_browser_targets` sin filtro de origen | `ev_10e1f38a1fb38b715798b452ea64683a5ece48a889af61cf1b350e94a7e3310b` | Una página elegible, `BFCM Live`, target `725BCE554632BDA00334A045ED798F23`, URL `https://bfcm.shopify.com/skate`. |
| `inspect_web_page` con `https://bfcm.shopify.com` | `ev_4828379555022fc26c39507fa06db248da50b4fbb9f3f066a5f21439923e75ae` | Canvas y scripts observados en la pestaña existente. Ventana solicitada de 1,2 s a partir de la conexión. El inventario incluye identificadores y hashes CDP. |
| `analyze_javascript_application`, selección `Game` y `World` | `ev_8345c94c10407191d670c081f12fb0482747a8b21db09b65b16d1166d4a7f6e1` | Resultado parcial. REA devolvió `provider_timeout` a los 22 000 ms por fuente durante `World`. La vista retenida es `ev_da5d2000a75fdca07db323fa7cd4e972a745b9af7d1cb2bb7eef429335be8059`. |

La captura pasiva empezó con el juego cargado. Identifica scripts registrados por el depurador y el DOM presente. La ejecución de métodos concretos y las solicitudes anteriores a la conexión quedan fuera de esa ventana. Se pidió a REA omitir el texto de los scripts en esa inspección. Se examinaron con un parser AST, como texto inerte, los tramos de locomoción de los archivos HTTPS que coinciden con el hash observado. El mapa declarado de `World` respondió `404 Not Found` a `HEAD`. Se usan nombres del bundle y coordenadas del texto publicado.

## Módulos identificados

| Script observado | SHA-256 observado y comprobado sobre HTTPS | Función en la cadena de skate |
|---|---|---|
| `application-D-f9y6ID.js` | `de0fab81f702a491cf139d82529971039a444647599781c9d7cd0ae937ef5c66` | **VERIFIED.** En `82:58615` carga `World` de forma dinámica desde el flujo de arranque del mundo. En `82:59082` declara la carga diferida de `Game`. |
| `Game-CGXNv-mT.js` | `cff24f16d29e1eda8b919d80eab91ad26b2221f166faa3be47304ee1b9be4f34` | **VERIFIED.** La envoltura importa Three.js y su renderer WebGPU. La ruta del paso fijo de skate se localizó en `World`. |
| `World-LA0fUH4w.js` | `f8aad191bb62a6f14a3d217b5013b585c97458891923884f6cbefcbe8b7cf308` | **VERIFIED.** `MZe` (`18:158578`) crea `uX` (`18:16207`), que crea el controlador `FGe` (`13:547810`). `rX.readPad` alimenta a `uX.readInput`, que llama a `FGe.submitInput`. `uX.fixedUpdate` llama a `FGe.stepPhysics` y luego a `iBe.simulate`. En suelo, `FGe.stepPhysics` despacha a `stepRiding`. |

En `World`, `Q` (`2:8936`) y `Au` (`2:11166`) son los tipos locales de vectores y rotaciones. `uX` construye un adaptador de consultas del mundo `eX` y el cuerpo del controlador es `iBe`. La cadena de locomoción y sus dependencias inmediatas se describen en [02_MOVEMENT.md](02_MOVEMENT.md) y [03_PHYSICS.md](03_PHYSICS.md).

Las coordenadas `línea:columna` son de base 1 y corresponden al texto JS minificado de los hashes indicados. Los nombres cortos pueden cambiar entre builds. [Sitio original](https://bfcm.shop/) · [Target inspeccionado](https://bfcm.shopify.com/skate) · [Bootstrap](https://bfcm.shopify.com/cdn/shopifycloud/data_stories_website/assets/application-D-f9y6ID.js) · [Game](https://bfcm.shopify.com/cdn/shopifycloud/data_stories_website/assets/Game-CGXNv-mT.js) · [World](https://bfcm.shopify.com/cdn/shopifycloud/data_stories_website/assets/World-LA0fUH4w.js)

## Continuidad con investigaciones anteriores

- El paquete `C:/Users/alons/Documents/FLOWSTATE-REA-Skate-Direccion-20261127.json` contiene cuatro registros. El análisis JS `ev_6a93b5f1a2bc8cdae70956bddae4d2b12bebca24e368babb8679fbe7e85fae04` seleccionó `Game-CkdITLJw.js`. El paquete también contiene la vista `ev_8d6ed0e5e38252412d7b63ea8aadd1e18a8db39ad839e3dbad004928fb6ffbd3`. Las notas posteriores apuntan a `World-bRUAVeRj.js` y `World-QnpINQu2.js`. Los dos archivos locales del 28 de noviembre siguen en `C:/Users/alons/AppData/Local/Temp/flowstate-shopify-skate-20261128`. [Referencia](../../Docs/Design/Board-Skating-Reference.md) · [Perfiles](../../Docs/Design/Skate-Motion-Profiles.md) · [Integración](../../Docs/Design/Skateboard-Integration.md)
- El paquete `C:/Users/alons/Documents/FLOWSTATE-BRC-Skate-REA-20261127.json` contiene diez registros, incluidos el inventario y las dos selecciones de miembros del ensamblado citados en el informe. Se recuperó como contexto de Bomb Rush Cyberfunk para una fase posterior. [Informe BRC](../../Docs/Design/Board-Skating-Reference.md#evidencia-de-bomb-rush-cyberfunk)
- El paquete actual `C:/Users/alons/Documents/FLOWSTATE-Shopify-Skate-Phase1-REA-20261129.json` conserva los cinco registros REA de esta fase. En otro proceso REA se puede restaurar con `import_evidence_bundle` usando esa ruta local. Las anclas de AST y los SHA-256 de esta carpeta permiten repetir la lectura focalizada de los archivos públicos.

## Reconexión y cobertura de fase 2

- **VERIFIED.** REA enumeró el mismo target y `inspect_web_page` confirmó el mismo SHA-256 de `World`. Evidencias `ev_30ce9576b11fb68ccc0abf3172f603bb1a9188f8522a92d0e558fb7731af9ffb` y `ev_39af61065a162fb7affcc13a967c8dee8496c5bb17bfd4948530809f7e9a5d61`.
- **VERIFIED.** `observe_web_execution` devolvió `resource_constraint` por exceder el canal MCP de 10 MiB. La operación sí completó y dejó el registro `ev_de6d9fc5ea5613c901bdd50b28a7ee0451cc16a0ed5d69bd76cdc742e49bb4ec`. Se exportó para leerlo localmente. Su ventana nominal de 900 ms en la pestaña en segundo plano reportó siete funciones de `World`, sin cobertura de los métodos de rodaje y salto buscados. La finalización de la instrumentación figura como confirmada.
- Se conservó una selección de metadatos, hashes, rangos y conteos en `C:/Users/alons/Documents/FLOWSTATE-Shopify-Skate-Phase2-Evidence-20261129.json`. El archivo de selección referencia el original de REA por ID y hash. Para el contraste activo se conservó una traza numérica independiente de CDP. [Metodología y archivos](07_VALIDATION.md#fase-2-ejecutada)

