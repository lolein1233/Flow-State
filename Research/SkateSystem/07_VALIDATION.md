# Validación y reproducción

## Fase 1 ejecutada

| Comprobación | Resultado |
|---|---|
| REA y CDP | Disponible. Se enumeró el target Shopify y se inspeccionó la página. [Registros y cobertura](01_WEB_ANALYSIS.md#target-y-cobertura) |
| Identidad de código | Los SHA-256 de `application`, `Game` y `World` obtenidos por HTTPS coinciden con los hashes CDP del navegador. |
| Identificación de módulos | Se localizó el arranque y la cadena de entrada, controlador de locomoción, consultas de mundo y cuerpo. Las anclas de métodos y las constantes provienen de un parser AST sobre el archivo de hash indicado y de la lectura de tramos delimitados. |
| Cobertura de REA | El análisis estático de `World` alcanzó el límite configurado de 22 s y dejó un registro parcial. Las fórmulas de locomoción se comprobaron en los bytes del mismo hash por lectura estática focalizada. |
| Ejecución interactiva actual | Inspección pasiva de la pestaña existente. Sin mediciones de trayectoria, entradas instrumentadas ni comparaciones visuales nuevas. |
| Unity | Revisión de código y versiones de solo lectura. La compilación, las pruebas y el juego quedan fuera de esta fase documental. |

## Repetir la identificación

1. Enumerar `http://127.0.0.1:9222` con `list_browser_targets`. Seleccionar la página de skate por URL y obtener `target_id`. Una pestaña nueva o recargada puede tener un ID o scripts distintos.
2. Ejecutar `inspect_web_page` para el origen exacto `https://bfcm.shopify.com`, con `include_script_sources: false`. Conservar `evidence_id`, URL del script, `script_key` y `cdp_hash`.
3. Obtener los scripts públicos indicados en el inventario y calcular su SHA-256. Si cambia el hash de `World`, volver a situar `stepPhysics`, `stepRiding`, `stepPush`, `applyFriction`, `steerTurn` y sus constantes con un parser ESM. Mantener la lectura focalizada y registrar coordenadas de la nueva build.
4. Para retomar esta fase en otro proceso, importar el [paquete local REA](01_WEB_ANALYSIS.md#continuidad-con-investigaciones-anteriores) o consultar las anclas documentadas para el hash correspondiente.

## Pruebas de comportamiento para otra fase

| Escenario | Entrada que se deberá ejecutar | Dato a comparar |
|---|---|---|
| Empuje y rodaje en llano | Desde la tabla, sobre un tramo plano libre, dar un toque de `W`, soltar y dejar rodar. Repetir manteniendo `W` durante tres segundos y soltar. | Primer apoyo, intervalo entre apoyos, rapidez tras cada ciclo y pérdida por segundo al soltar. |
| Freno en llano | Desde el mismo punto, repetir tres segundos de `W`, soltar y mantener `S` hasta detenerse. | Rapidez inicial, distancia de frenado, instante en que empieza el descenso de la tabla. |
| Giro | Sobre el mismo llano, ganar velocidad en recta, soltar `W`, mantener `D` un segundo y soltar. Repetir con `A` e igual rapidez inicial. | Rumbo y trayectoria por fotograma, radio medido y signo de inclinación. |
| Pendiente | Rodar sin empuje sobre la misma rampa una vez cuesta arriba y una vez cuesta abajo. Mantener rumbo y rapidez inicial comparables. | Rapidez antes y después, normal y pérdida de apoyo, si ocurre. |

Las magnitudes en `u/s` requieren telemetría del paso o una escala espacial comprobada. El video de una cámara móvil sirve para ordenar fases y comparar pose, y la captura con entradas sincronizadas permite comprobar la latencia visual.

## Fase 2 ejecutada

El 29 de noviembre de 2026, REA confirmó el SHA-256 del módulo e hizo una observación de ejecución pasiva. En una operación separada se activó la pestaña original de WebGPU ya cargada, sin navegar, y se enviaron entradas de juego mediante CDP. Un punto de interrupción condicional que siempre devuelve falso leyó el estado de `uX.ctrl` en `World` `18:19119`. Las coordenadas efectivas devueltas por CDP en base 0 fueron línea 17 y columna 19120. Se retiró el observador al terminar. Las muestras describen el estado tras el paso anterior y el input ya muestreado para el siguiente. Los tiempos se calculan a partir de los pasos fijos de 20 ms. El ritmo de reloj de Chrome quedó fuera de la medición.

| Caso | Certeza y muestra | Resultado |
|---|---|---|
| Entrada desde fuera de la tabla | VERIFIED · pasos 1931–1937 | Se incrementaron los contadores de empuje y apoyo y se salió del estado fuera de la tabla. La curva de esta toma es la de montaje. |
| Rodaje libre | VERIFIED · pasos 1977–1997, normal vertical, sin freno | La pérdida media fue `0,420 u/s²` sobre 20 intervalos consecutivos. |
| Salto cargado y recepción | VERIFIED · pasos 2030–2066, normal vertical | Carga `0,56 s`, velocidad inicial vertical `7,40417 u/s`, gravedad `−21,582 u/s²` y altura de ápice `1,34468 u`. Aterrizaje con impacto registrado de `7,70323 u/s`, velocidad vertical a cero y rapidez horizontal de `9,44232 u/s`. |
| Frenado en llano | VERIFIED · pasos 2095–2153 | Primera muestra con freno a `9,19872 u/s`. Se registró descenso de la tabla en el paso 2129 y detención `3,63972 u` después de la muestra inicial, en `1,16 s` de simulación. |
| Giro, salto corto, rampa y muro | UNKNOWN · medición pendiente | La primera toma cubrió 314 muestras consecutivas. La repetición sincronizada dejó 84 muestras parciales y se detuvo durante la preparación del rodaje al no avanzar los pasos solicitados. Una comprobación con un único breakpoint tampoco recibió un paso de física dentro de su ventana. La evidencia estática de estas ramas se mantiene y sus medidas en juego quedan abiertas. |

**Evidencia portable.** La selección REA está en `C:/Users/alons/Documents/FLOWSTATE-Shopify-Skate-Phase2-Evidence-20261129.json`. La traza numérica de los pasos 1859–2172 está en `C:/Users/alons/Documents/FLOWSTATE-Shopify-Skate-Phase2-Trace-20261129.json`, SHA-256 `82bd142ab5e3b09f462755a60e43356b7483c6ee7643f0e80b9edce15d113c1b`. El campo `fields` indexa las columnas de `trace`. Para verificar la gravedad, restar la velocidad vertical entre muestras `Airborne` contiguas y dividir por `0,02 s`. Para el ápice, restar la altura del último paso `Riding` de la máxima altura de pie antes del aterrizaje. Los archivos conservados contienen datos de observación y referencias.

**Límites.** En dos contextos aislados el juego quedó en carga o no entregó pasos utilizables. En la pestaña original se completó una toma parcial de los escenarios con simulación variable respecto al reloj. La medida de distancias sigue en unidades del juego web. El análisis de materiales, rebotes y superficies especiales sigue abierto. Ningún archivo de Unity se editó.

