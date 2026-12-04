# Jet Set Radio para PC · Especificación estática del patinaje

27 de noviembre de 2026 · Referencia para una futura implementación independiente en FLOWSTATE

El ejecutable implementa locomoción con **rapidez longitudinal con signo, orientación angular de 16 bits y actualizaciones discretas por estado**. En suelo, la rapidez tiende a un objetivo mediante una recurrencia proporcional. El frenado activo guarda una reducción constante calculada al entrar, con duración escogida por rapidez inicial. El salto construye el arco a partir de altura y duración discretas, con reglas diferentes al soltar el botón. El grind usa contactos de superficie, alineación geométrica y un contador de distancia compartido con los trucos.

**Verificado** indica instrucciones, datos o flujo comprobados en este archivo. **Inferido** indica una interpretación semántica, un resultado matemático condicionado o una posible correspondencia física. **Desconocido** indica que la cobertura estática alcanzada no permite fijar el dato. Las referencias E01–E23 identifican observaciones reproducibles al final. Las direcciones son VA sobre la base preferida `0x00400000`. Los nombres descriptivos de esta especificación son funcionales, asignados para el informe.

## Fase 0 · Identidad y verificación del análisis

| Comprobación | Resultado |
| --- | --- |
| Archivo analizado | `C:\Users\alons\Downloads\Jet-Set-Radio-SteamRIP.com\Jet Set Radio\jetsetradio.exe`, 5 701 632 bytes |
| SHA-256 | `26f0ab972dc4e78e3d409196b6b3d95f5f64d59ed27043e20315917c7771a998`. Coincidencia entre `Get-FileHash` y `open_binary`. El hash local al terminar la inspección coincide con el inicial. |
| Formato y entrada | PE32 x86, máquina COFF `0x014C`, PE Optional Header `0x010B`, seis secciones de archivo, ImageBase `0x00400000`, RVA de entrada `0x001D7D92`. Confirmación independiente mediante lectura binaria de cabeceras. |
| Conexión | `binary_session` respondió como REA MCP `6.10.1`. La skill instalada y la esperada por el servidor son versión `63`, catálogo de 263 herramientas y alineación `aligned`. |
| Ghidra | El diagnóstico de proveedor encontró Ghidra `12.2`, el lanzador headless, el descompilador nativo Windows x64 y un JDK compatible. `open_binary` seleccionó explícitamente `ghidra`. |
| Comprobación efectiva | `procedure_pseudo_code(0x5D7D92)` devolvió un cuerpo nativo de la entrada CRT. Después, `binary_overview` registró 11 144 procedimientos y 1 621 cadenas definidas por Ghidra. Las secciones siguientes se apoyan en descompilación de rutinas de gameplay, referencias cruzadas, tablas de datos y comprobaciones puntuales con LLVM. E01–E03. |
| Límites de procedencia | El SHA identifica esta copia local. El PE declara un PDB `jetsetradio.pdb` cuya carga quedó sin confirmar. Las búsquedas por nombre recuperaron principalmente importaciones y auxiliares de biblioteca. Los conteos corresponden al inventario del analizador. |

La inspección fue estática y local. El juego y sus DLL permanecieron sin ejecutar. Se consultó el inventario superficial de archivos acompañantes, incluidos `PLAYER.AFS` y `PLAYER.OFS`, sin extraer recursos ni estudiar mecanismos de protección. El análisis headless trabajó sobre la copia temporal privada de REA. Las ecuaciones y tablas de este informe describen comportamiento y datos observados, sin transcribir las funciones descompiladas.

## Fase 1 · Controlador, entrada y orden de actualización

### Despacho y campos de trabajo

**Verificado, confianza alta.** El bucle `0x4BB570` llama a `0x4BB480`. La rama ordinaria entra en `0x4BB370`, traduce el input en `0x4AD010` y ejecuta el dispatcher en `0x4947E0`. El registro `0x4E9120` instala `0x4CE390` como callback de entidad. El recorrido de objetos `0x4942D0` llama al slot de actualización en `0x49441D`. El controlador copia la posición previa, lee entrada y rumbo de cámara, e invoca el callback del estado en `0x4CE4D6` con el puntero al jugador. Luego actualiza presentación, contadores y otros contactos. El argumento de ese callback es el jugador. E04–E06.

| Campo relativo al jugador | Interpretación y prueba |
| --- | --- |
| `+0x6C`, `+0x70`, `+0x80` | Callback, indicador de estado y submodo. Las asignaciones y lecturas cruzadas identifican suelo `0x4ED060`, aire `0x4E6770`, modo de superficie especial `0x4F1220` y grind `0x4E6130`. |
| `+0xB8/+0xBC/+0xC0`, `+0xC4/+0xC8/+0xCC` | Posición XYZ y copia anterior. Se consumen al construir matrices y se escriben desde contactos. |
| `+0xDC`, `+0xE4`, `+0xE8/+0xEC` | Rapidez longitudinal con signo, componente vertical y decrementos verticales de dos fases. Se insertan como desplazamientos locales en las matrices de movimiento. |
| `+0x168`, `+0x174`, `+0x188` | Rumbo, ángulo longitudinal del plano y rumbo derivado del contacto. Se verifican siguiendo las conversiones trigonométricas y la resolución de superficie. |
| `+0x18`, `+0x850` | Punteros a entrada lógica y objeto con el rumbo de cámara en `+0xC4`. |
| `+0x88`, `+0x8C` | Parámetros comunes `0x904F18` y registro indexado desde `0x907818`. En `0x4CDBD0` se ve la asignación y la procedencia del índice `+0x7C`. |
| `+0x78`, `+0x17C`, `+0x1D8` | Identificador de presentación, factor de avance de fase y peso direccional de mezcla. Se comprueban leyendo al consumidor `0x4EB830` y su rama de locomoción. |
| `+0x3D0`, `+0x3D4` | Contador de trucos y distancia acumulada hacia el siguiente evento. Se verifican enlazando contacto, evento, reinicio y texto. |

**Adaptación.** Una etapa de entrada puede emitir rumbo, magnitud y flancos para un motor discretizado, seguido de una salida de contacto y señales de presentación. Conservar rapidez longitudinal con signo y posición efectiva permite medir reversión, deslizamiento y pérdidas por contacto. La estructura binaria carece de valor como diseño de clases para C#.

### Controles

**Verificado, confianza alta.** La ruta XInput consulta el control 0. Anula previamente los ejes y guarda el estado anterior. Por eje, exige `|raw| > 7849` en el stick izquierdo y `|raw| > 8689` en el derecho. La conversión horizontal toma `trunc(raw/256)` y la vertical invierte el sentido mediante `-1-trunc(raw/256)`. Cada gatillo digitalizado exige valor crudo mayor que 30. DirectInput aporta teclado y una ruta alternativa para joystick. Los flancos se obtienen comparando el estado actual y previo. E07.

**Verificado, confianza alta.** El adaptador del juego calcula `m = min(1, sqrt(x² + z²)/127)` a partir de los ejes reducidos. Guarda magnitud en un byte y rumbo en el byte alto de un ángulo de 16 bits. Si la magnitud cuantizada queda en cero, las teclas direccionales pueden imponer ocho rumbos de 45° con magnitud completa. El mando produce salto con A y el gatillo derecho activa la bandera de propulsión sostenida. Los valores iniciales de teclado documentados en el binario son Espacio y E para esas acciones y WASD para dirección. `setup.dat` puede cambiar el mapeo de teclado. La respuesta de giro usa el rumbo objetivo de cámara menos el rumbo de entrada en la convención angular original. E07–E09.

**Validación y adaptación.** Repetir estímulos de eje a ambos lados del umbral, diagonales, transiciones de botón y giro de cámara con la entrada fija. En Unity, aplicar la cuantización si es necesaria para reproducir el comportamiento de esta referencia y comprobar la convención de signo antes de convertir mediante `360/65536`. El mapeo activo de una instalación concreta queda desconocido.

## Fase 2 · Modelo matemático

En las ecuaciones, **U** es una unidad de longitud original y **paso** es una actualización del callback de movimiento. La rapidez se expresa en U/paso y su incremento en U/paso². **BAM** designa aquí las unidades de ángulo binario observadas, con 65 536 unidades por revolución. Los números redondeados se muestran con suficientes cifras para identificar los campos `float32`.

### Paso de simulación y escala

**Verificado, confianza alta.** Los integradores estudiados suman incrementos por llamada y sus temporizadores relevantes cuentan pasos. El port mantiene aparte un reloj de `timeGetTime`, con diferencia de muestras multiplicada por `10⁻⁶` tras pasar de milisegundos a microsegundos enteros. En `0x58BA00`, después del envío de la imagen, espera con `Sleep(0)` hasta un mínimo de 16 o 32 ms según una bandera. El constructor del objeto gráfico la inicializa a 1, correspondiente a 32 ms. El intervalo D3D9 se inicializa a 1. Por otra parte, la ruta de gameplay puede hacer una llamada adicional del dispatcher en múltiplos de cinco si `0x98F760` está activo. E04, E10.

**Inferido, confianza alta para la referencia nominal de 30 pasos/s.** Una condición temporizada asociada a aprendizaje acumula `0.033333335` por actualización, y el grind contiene el producto `30 × 0.033333335`. Esto sustenta la convención nominal de 30 Hz para expresar el diseño. La frecuencia temporal efectiva depende de la rama de bucle, los flags y la presentación. Quedan desconocidos los Hz efectivos por modo y hardware. La espera de 16/32 ms corresponde a presentación.

**Desconocido, escala absoluta.** El archivo permite reconstruir avances en U. La correspondencia física de U con un metro permanece abierta. La hipótesis `1 U = 0,1 m` produce números redondos a 30 Hz, por ejemplo `4,6296296 U/paso ≈ 50 km/h`. Esa coincidencia aritmética admite otras escalas. Para Unity, con `s` metros por U y `h` pasos por segundo, usar `longitud = longitud_U × s`, `velocidad = v × s × h` y `aceleración = a × s × h²`. Calibrar `s` con una dimensión de referencia verificable antes de usarla como dato.

### Propulsión, rodaje libre y límite

**Verificado, confianza alta.** En `0x4ED340`, la entrada de magnitud se fuerza a cero por debajo de 0,05 y a uno por encima de 0,9. Hay ramas de objetivo por botón mantenido, condición del jugador y superficie. Para superficie llana, condición base y sin frenado activo, el modelo es el siguiente. E08, E11.

| Magnitud | Valor o regla |
| --- | --- |
| Objetivo con entrada completa, acción de propulsión suelta | `V = 1,8518518 U/paso` |
| Objetivo con entrada completa y propulsión sostenida | `V = 2,5 U/paso` |
| Entrada intermedia en la misma rama | El objetivo de la rama se multiplica por `m`. |
| Ganancia por paso | `k = 0,1388889 / 4,6296296 ≈ 0,03` |
| Avance | `v(n+1) = clamp(v(n) + k × (V − v(n)), −4,6296296, 4,6296296)`. En llano la curva hacia `V` es exponencial. |
| Rodaje libre base | `V = 0`, factor restante ≈ `0,97` por paso. Se fuerza cero si el valor resultante cumple `\|v\| < 0,1388889`. Las ramas de frenado y contacto pueden adelantarse. |
| Límite de la rutina estudiada | `\|v\| ≤ 4,6296296 U/paso`, compartido por los 16 registros distintos leídos. En otras superficies hay límites adicionales. |
| Pulso de aceleración | Una pulsación de propulsión con `m > 0,9`, otras condiciones y temporizador libre arma un contador de 60. Mientras está activo, el incremento positivo elegible se multiplica por 3. La conservación del contador depende de entrada, contacto y estado. |

Dos ramas de condición alternativa en `0x4ED340` usan otros objetivos. Los pares observados incluyen `0,9259259 / 1,3888888` y `1,6666666 / 2,3148148`. Algunos registros usan `0,9259259 / 1,3888888` también en el segundo par. El parámetro entero del llamador puede duplicar la selección base, y la ruta ordinaria sin el caso especial de contacto pasa cero. Una rama modifica la pérdida sin entrada por factor 0,1 cuando la bandera de propulsión sigue activa. E11.

**Derivado, modelo en llano.** Desde reposo, el primer incremento es 0,05556 U/paso sin gatillo, 0,07500 con gatillo sostenido y 0,22500 si el pulso elegible aplica el triplicador al segundo caso. A 30 Hz nominal, las aceleraciones iniciales respectivas son aproximadamente 50, 67,5 y 202,5 U/s². El valor va cayendo a medida que se acerca al objetivo. Con `v = 2,5`, el rodaje libre puro del modelo dura 95 pasos y recorre aproximadamente 76,22 U. Son cálculos de la recurrencia con condiciones fijas. La fuerza en newtons, la masa y un coeficiente de fricción de contacto quedan desconocidos. La ganancia describe el motor discreto.

### Frenado y reversión

**Verificado, confianza alta.** La contramarcha se detecta con magnitud superior a 0,1 y un error de rumbo que supera 25 486 BAM, aproximadamente 140°. La entrada `0x4ED700` fija `b = −v₀/N` y el estado visual. La rama activa suma `b` por paso y cancela ambos valores al cruzar cero. El botón mantenido, los flags de estado y un contacto pueden cambiar cuándo arranca o termina esa rama. Hay ramas adicionales con divisores 6, 15 y 30 en contextos diferentes. E09, E12.

| Rapidez longitudinal inicial en la rama de reversión | Divisor N |
| --- | ---: |
| `v₀ ≤ 0` | 6 |
| `0 < v₀ < 0,9259259` | 15 |
| `0,9259259 ≤ v₀ < 1,8518518` | 18 |
| `1,8518518 ≤ v₀ < 2,7777777` | 21 |
| `2,7777777 ≤ v₀` | 30 |

**Derivado.** Si se desplaza usando la rapidez posterior a cada reducción, la suma ideal de esos N pasos es `|v₀|(N−1)/2`. Desde 2,5 U/paso son 25 U, con 21 decrementos. El recorrido del juego también puede incluir el paso de entrada a la maniobra y las correcciones de contacto. La verificación futura debe registrar ambos instantes. En Unity conviene mantener la reducción capturada al entrar para que cambiar la rapidez no redefina cada paso de frenado.

### Giro, radio y relación con la rapidez

**Verificado, confianza alta.** `0x486750` reduce por el arco más corto hacia el rumbo objetivo con un límite por paso. Para la rama de suelo corriente, el ensamblador reconstruye el tercer argumento que se perdía en la salida de Ghidra. El límite es `trunc(1820 × [a + b × (1 − |v|/4,6296296)])` BAM/paso. Los parámetros dependen de la propulsión y de la categoría de superficie. E09, E13.

| Rama | a | b |
| --- | ---: | ---: |
| Llano corriente, propulsión suelta | 0,2 | 0,8 |
| Llano corriente con propulsión, índice 0 | 0,08 | 0,4 |
| Otra categoría con propulsión suelta | 0,1 | 0,4 |
| Otra categoría con propulsión activa | 0,1 | 0,2 |

Los 16 registros consultados contienen cinco variantes del par de llano con propulsión, desde `0,05 / 0,25` hasta `0,15 / 0,6`. El multiplicador 1820 por sí solo equivale a 9,9976°/paso. En velocidad de equilibrio de llano con propulsión suelta, el límite es aproximadamente 1237 BAM/paso o 6,795°/paso, unos 204°/s a 30 Hz nominal. El modelo de avance y giro constantes da `R = |v| / (2 sin(|Δθ|/2))`, con `Δθ` en radianes. Resultan aproximadamente 15,62 U para ese caso y 54,33 U para el índice 0 en propulsión sostenida a 2,5 U/paso. **Inferido** como cota geométrica de la rama bajo giro saturado, velocidad fija y superficie llana. La dirección efectiva y el radio real dependen del input, el frenado y la geometría.

### Pendientes, suelo y colisión

**Verificado, confianza alta para el cálculo.** El controlador construye consultas de colisión desde posiciones transformadas y recoge contactos de varios segmentos y volúmenes. La rama de soporte escribe posición desde el candidato, toma normal y calcula inclinaciones. Sin candidato compatible, usa la posición de movimiento propuesta y una clasificación alternativa. `0x4D42F0` y `0x4D4950` filtran, agrupan y resuelven empujes horizontales y verticales. La clasificación usa rumbo y rapidez además del material y el contacto. Una rama de suelo reduce la rapidez a la mitad al resolver un obstáculo. El auxiliar `0x544AF0` valida un producto escalar no positivo entre los vectores de los extremos respecto a un punto. Se verificó esa fórmula, con asociación al grind todavía desconocida. E14.

**Verificado, confianza alta.** `0x4ED340` modifica **el objetivo de rapidez** a partir de la inclinación longitudinal, con linealidad por tramos y límites. En el registro 0, los tramos comienzan en ±546 BAM, aproximadamente ±3°. La rama corriente alcanza la saturación de inclinación a 6371 BAM, aproximadamente 35°. En una rama, el máximo ajuste ascendente es una reducción de 1,3888888 al objetivo y el descendente incorpora hasta 5,5555553. Las superficies especiales aplican ajustes propios. El giro también puede tender al rumbo de pendiente con entrada inferior a 0,5. E11, E13–E14.

**Parcial.** La asignación de posición a partir del candidato está identificada. Quedan desconocidas la distancia universal de adquisición de suelo, la geometría exacta de todas las consultas y la regla completa para cada combinación de contactos. Para Unity, verificar por separado el contacto, el ajuste posicional, la proyección sobre la tangente y el resultado contra muros. La fidelidad requiere comparar posición realizada y rapidez interna, porque pueden divergir al resolver colisiones.

### Salto, aire y aterrizaje

**Verificado, confianza alta para el salto normal.** El flanco lógico 1 activa el modo aéreo por la ruta de suelo. En el registro 0, la rama normal carga altura `H = 17 U`, presupuesto `36` y reparto `0,5`. El ensamblador x87 confirma truncamiento de los conteos y el orden de argumentos en `0x4E81D6`. Con `N_subida = N_bajada = 18`, la rutina `0x4E6840` usa los números triangulares `T(N)=N(N+1)/2`. Establece `g_subida=H/T(N_subida)`, `vY_inicial=N_subida×g_subida` y `g_bajada=H/T(N_bajada)`. El integrador utiliza el valor de lanzamiento en la transición y resta por paso en las siguientes actualizaciones. En el caso ideal, `vY_inicial ≈ 1,78947 U/paso` y el decremento base es `0,099415 U/paso²`. E15.

**Verificado, confianza alta.** El salto actualiza una fase de ascenso y selecciona la fase siguiente cuando la componente vertical alcanza cero o menos. Soltar el salto antes de tiempo puede cortar el ascenso tras el umbral de seis pasos en el registro 0. En un descenso sin el botón ni el flag de variante, el decremento se multiplica por 2. La velocidad vertical descendente se limita a `−5,5555553 U/paso` en el registro 0. Hay rutas de salto contextual que dependen de la rapidez, el contacto y la duración de animación, por lo que ese arco describe el caso normal. E15.

**Verificado, confianza alta para el control.** Se conserva la componente longitudinal al iniciar el salto ordinario y luego puede cambiar por entrada o contacto. En `0x4E6E90`, con `m > 0,5`, la rama aérea normal comprueba el error angular de cámara/input respecto al jugador. En el registro 0, dentro de 27 306 BAM (≈150°), puede recuperar rapidez hasta 0,46296296 y corregir rumbo en 182 BAM/paso (≈1°), tras una zona muerta angular de 1820 BAM (≈10°). Fuera de ese cono resta 0,0617284 U/paso por actualización y acota a cero. Otras variantes ajustan el rumbo hacia un objetivo impuesto. E16.

**Verificado, confianza alta para la clasificación.** Las ramas de aterrizaje distinguen caída respecto a altura máxima con umbrales 5, 20 y 40 U. Usan además categoría de contacto y subfase aérea. La rutina puede volver a suelo, seleccionar reacción o entrar a una superficie especial. Algunos contactos reescalan la rapidez, y la ruta normal copia el resultado de resolución a la posición. E14–E16.

**Adaptación.** Una implementación propia puede reproducir el presupuesto de altura, el orden de integración y el corte de salto con un paso discreto. Medir altura, impulso, cambio de fase, pérdida horizontal y frame de aterrizaje antes de ajustar animación. Los casos de techo, rampas en discontinuidad y recuperación de todos los subestados requieren más trazas estáticas de sus ramas y comparaciones futuras.

## Fase 3 · Grind, trucos y transiciones de superficie

| Comportamiento | Evidencia y confianza | Validación y posible adaptación |
| --- | --- | --- |
| Detección y entrada | **Verificado, alta.** Las listas de contactos se comparan con IDs del grupo de superficie `0x9001EC` que incluye 3, 15, 19, 20 y 57–60. Una clasificación produce índice 19 y las tablas de suelo y aire llevan a `0x4E6640`. Ese inicializador elige callback, modo 3, presentación y contadores. E17. | Seguir cada ID desde el contacto hasta el despacho. En Unity, usar un tipo de contacto para rail y evaluar dirección, posición y continuidad antes de transferir el estado. La correspondencia de cada ID con modelos concretos queda abierta. |
| Alineación y lado | **Verificado, alta para la geometría.** `0x4D5270` calcula puntos medios de parejas de vértices del contacto y una dirección horizontal. Usuarios en suelo y aire ajustan rumbo, y la ruta aérea registra el signo de la diferencia angular. La ruta identificada no depende de la cadena de un nivel. E17. | Comprobar con segmentos sintéticos en ambos sentidos, transiciones de aristas y rampas. Una representación propia podría usar tangentes y candidatos orientados. La topología y autoría de todos los rails siguen abiertas. |
| Rapidez, pendiente y pérdida | **Verificado, alta.** `0x4E6220` suma un cambio por paso, corta al cruzar cero y limita a ±3,3333333 U/paso. En el tramo neutro la pérdida base es 0,00648148 si `\|v\| ≥ 0,5555556` y 0,01851852 por debajo, aplicada hacia cero. La rama descendente suma un incremento por pendiente de hasta 0,04629629. La ascendente suma pérdidas según inclinación y rapidez. Los límites de ángulo para interpolar vuelven a ser 546 y 6371 BAM. Antes de entrar se conserva o reconstruye rapidez desde la trayectoria y el contacto. E18. | Usar la rapidez de llegada como entrada de la transición. Verificar rapidez firmada en plano, descenso, subida y tras invertir el sentido de montaje. El cálculo exacto de adquisición y la resolución por cada rail requieren trazar los contactos de cada familia. |
| Eventos y cadenas | **Verificado, alta.** El grind suma `\|v\|` a un acumulador. Cuando supera 35 U llama al selector de trucos, reinicia el acumulador a través de la emisión y en determinados casos reduce otro contador de variante. El módulo de eventos agrupa por familia e ID, actualiza una entrada existente o crea una, incrementa el contador principal salvo la familia 5 y señaliza el umbral 100. La salida explícita de cadena reinicia los dos acumuladores. E19. | Comprobar umbral estricto, repetición, reset y límite de presentación. Mantener eventos de truco independientes de los gráficos y usar nombres y animaciones propios. |
| Salida, salto y encadenamiento de contactos | **Verificado, alta para las rutas observadas.** El flanco de salto en grind va al índice de salto 2. La pérdida del contacto despacha hacia el aire o una nueva clasificación. A rapidez cero se finaliza la cadena, y el contador iniciado en 6 toma la transición 8 al hacerse negativo. La entrada al modo también inicializa un contador de variante con valor 5 si recibe el flag aéreo correspondiente. E18–E19. | Probar fin de rail, salto a otro rail, detención y continuación. Queda sin cerrar qué tolerancias geométricas gobiernan todas las bifurcaciones y uniones entre rails. |
| Wall ride | **Verificado, alta para la ruta localizada.** La clasificación aérea reconoce un caso de contacto con etiqueta 4, prueba la altura respecto a la entrada aérea y un umbral de alineación de entrada de 14 563 BAM (≈80°) y selecciona el modo 4. La continuidad usa una ventana asimétrica de aproximadamente 5° y 30° según el lado. El callback `0x4F1220` decide la continuación. Su rama `0x4F1310` acumula `\|v\|`, emite al superar 10 U y arranca con una cuenta de 15 pasos. El emisor `0x4F11C0` selecciona la familia 6, cuya tabla lleva al nombre de wall ride. Un flanco de salto llama al índice 1. La tabla contiene un destino de grind, aunque su entrada desde el recorrido ordinario de pared quedó sin confirmar. E17–E19, E23. | Modelar un estado de pared con su propia elegibilidad, tiempo y salida. Probar ambos lados, fin de contacto y transición al rail. Queda abierta la clasificación de todas las paredes y entradas alternativas. |

La cadena `GRIND SQUARE` está junto a etiquetas de escenarios. La cadena de UI `TRICKS!` lleva al constructor de texto `0x4F0A00`. Los nombres de familias ayudaron a localizar el flujo, y las reglas se sustentan en los consumidores de las tablas y en los cambios del jugador. E02, E19.

Para implementar la rama de rapidez del grind, usar `p` como la inclinación firmada recuperada del contacto y `c(x) = clamp((x−546)/(6371−546), 0, 1)`. Con los parámetros comunes observados, el incremento de la rama `p < −546` es aproximadamente `0,04629629 × c(|p|)`. Para `p > 546` se resta aproximadamente `0,00648148 + 0,01851852 × c(p)`, con reemplazo del término interpolado por el completo si `v < 0,5555556`. En neutral se usa la pérdida dirigida hacia cero de la tabla. Los sumandos de pérdida que contienen `30 × 0.033333335` se muestran redondeados. El acumulador de distancia se evalúa con la rapidez disponible antes de esta actualización y la comparación es estricta. E12, E18–E19.

## Fase 4 · Representación corporal y cámara

| Comportamiento | Evidencia técnica y confianza | Adaptación y validación |
| --- | --- | --- |
| Estados y mezcla | **Verificado, alta.** `0x4EB830` compara el ID solicitado con el previo. Consulta descriptores de 0x40 bytes con variantes, decide reinicio o continuidad de fase y mezcla poses con pesos por descriptor. En ramas de locomoción se usa el factor de ritmo derivado en `0x4ED340`. E11, E20. | Crear clips propios con fase normalizada y continuidad entre rodaje y empuje. Medir que los cambios de ritmo no reinicien el ciclo al cruzar el mismo umbral repetidamente. |
| Inclinación y transferencia de peso | **Verificado, alta para los pesos.** `0x4CC5E0` cambia un peso firmado en pasos de 0,1001001 con zona muerta aproximada de ±5°. `0x4EA780` y `0x4EAC60` escogen una de dos poses por su signo y mezclan por su magnitud. Una mezcla por rapidez usa `(v−0,9259259)×0,72` entre 0,9259259 y 2,3148148. `0x4EA2C0` aproxima otro peso al objetivo `min(1, \|p\|/6371)` con un paso de 0,06, donde `p` es la inclinación de la superficie en BAM. El desplazamiento final de huesos queda desconocido. E20. | Conducir el balance lateral propio de MAIKOL con el error de rumbo, la velocidad y la normal. Verificar peso y centrado de apoyos en cambios izquierda/derecha. La amplitud ósea y los offsets de pelvis serían decisiones de FLOWSTATE. |
| Empuje alternado de piernas | **Inferido, media** en cuanto a ciclos y eventos de fase. La lógica selecciona candidatos de pose, conserva o reinicia fase y consulta una tabla de marcas cuantizadas. **Desconocido** qué marcas corresponden al pie izquierdo, derecho o a otros eventos. Tampoco se obtuvo duración o trayectoria por hueso. E20. | Diseñar apoyos alternados originales, con extensión y recuperación del pie libre y transferencia al pie de apoyo. Registrar fase, evento de contacto y velocidad del motor en una vista lateral. |
| Frenado, salto, aterrizaje y grind | **Verificado, alta para disparadores.** La reversión escoge distintos IDs por velocidad inicial. El salto normal elige IDs por bandas de `\|v\|` y estado previo. El ápice cambia de ID según subtipo, y la recepción cambia por la caída y el contacto. El grind elige entre seis IDs en la tabla de posturas y ramifica umbrales de presentación a 1,8518518 U/paso. E12, E15, E18, E20. | Emitir señales de fase desde la física propia y medir respuesta de las poses, apoyo, compresión y recuperación. El valor visual de cada pose, el intervalo de contacto y la interpolación final se validan con los clips de MAIKOL. |
| Cámara y encuadre | **Verificado, alta para acoplamiento al steering.** El jugador toma rumbo del objeto `+0x850`, escogido durante el registro. Se verificó una ruta de cámara vinculada al jugador, `0x4D3060 → 0x4D27D0 → 0x4D11B0`, con ramas por estado, correcciones por contacto y mezcla del ojo y punto de mira al 0,3 por actualización en una ruta. **Desconocido** el ajuste completo de la cámara principal, sus prioridades por estado y el FOV efectivo durante patinaje. E09, E21. | Medir por separado la respuesta del control al rumbo y los retardos visuales. Capturar posición, rumbo y punto de mira propios antes de elegir amortiguación en Cinemachine. |

## Adaptación original a FLOWSTATE

La revisión del árbol local coincide con Unity 6000.0.41f1, URP 17.0.4, Input System 1.13.1 y Cinemachine 3.1.7. El árbol ya tenía cambios de trabajo y una rama de patinaje con tabla. El controlador lee la entrada en `Update` y calcula movimiento y contacto mediante `CharacterController.Move`. `LateUpdate` coloca la tabla usando la normal disponible, y su visual puede escribir la pelvis en ollie. BodyFlow se excluye durante patinaje. El Animator de MAIKOL usa estados `SkateRide`, `SkatePush` y `SkateOllie`. El GUID del estado ollie apunta a `MAIKOL_Jump_Quick.anim`. E22.

La especificación sugiere un motor C# evaluable con entradas numeradas por paso y una capa de presentación posterior, en una futura prueba aislada autorizada. Para comparar a diferentes tasas de render, muestrear entrada con flancos en cola, consumirla en pasos definidos por el experimento y reconstruir pose desde estados observados. Usar una autoridad para posición/colisión y una para pelvis y apoyos durante patinaje. Conservar el flujo de presentación y las interrupciones actuales en la escena de prueba. En una comprobación de pendientes, registrar si el hit que alimenta a la tabla se pierde tras `CollisionFlags.Below`. Tras aterrizar, medir cuántos frames la pose de ollie sigue influyendo en la tabla.

| Caso de comparación futura | Medidas |
| --- | --- |
| Plano desde reposo, entrada parcial y completa, liberación y vuelta de 180° | Velocidad por paso, primer incremento, objetivo asintótico, tiempo a cero, distancia a cero, rama de frenado. |
| Curva a rapidez estabilizada, varios rumbos de cámara y transición a pendiente | Límite angular, radio, alineación de cápsula y visual, proyección al contacto y continuidad. |
| Salto mantenido y soltado, caída al vacío, obstáculo y techo | Altura, ápice, decrementos verticales, tiempo de reacción, rapidez de salida y fase de aterrizaje. |
| Grind recto y en pendiente, dos aproximaciones, salto y unión de superficies | Velocidad entrante/saliente, ángulo de adquisición, avance por paso, distancia entre eventos y política de reset. |
| Poses a 30, 60 y 120 FPS de render y vista lateral | Fase, contacto de cada pie, deriva de pelvis, transición de cámara y duplicación de eventos o desplazamientos. |
| Pausa, graffiti, desmontaje, teletransporte y retorno a parkour | Flancos, estados, autoridad del motor y regresiones existentes. |

Los ejemplos numéricos de este informe se recalcularon con las ecuaciones aisladas y datos recuperados. La comprobación aritmética reprodujo el ápice ideal de 17 U, los 95 pasos de rodaje libre desde 2,5 U/paso bajo sus supuestos y los 25 U del frenado ideal en 21 decrementos. Unity y sus pruebas quedan para el ciclo de implementación. La equivalencia perceptual exige observar secuencias con entrada, cámara y escena controladas.

## Cobertura y cuestiones abiertas

| Fase | Estado de la investigación |
| --- | --- |
| 0 · Validación | Completada sobre el archivo identificado. La apertura, la descompilación nativa y el hash se comprobaron por separado. |
| 1 · Movimiento | Identificados el despacho, la entrada, locomoción, frenado, suelo, colisión y ramas aéreas. Parciales la clasificación de todos los materiales, los límites de adquisición de contacto y la cámara principal. |
| 2 · Matemática | Ecuaciones y valores internos de las ramas principales. La escala métrica, la frecuencia efectiva, la fuerza dimensional y el radio medido quedan abiertos. |
| 3 · Grinding y trucos | Verificados contactos por ID, alineación, rapidez, transición de salto y acumulación de distancia. Parciales traspasos concretos entre rails y equivalencia de tags a recursos. |
| 4 · Animación | Verificadas reglas de fase, selección, mezcla y disparadores. Quedan abiertos los contactos por pie, curvas óseas, temporizaciones de todos los clips y parámetros completos de cámara. |
| 5 · Especificación | Entregada como descripción conductual con trazabilidad, fórmulas y condiciones de validación. |

## Índice de evidencia local

Cuando se indica una VA, se puede repetir la consulta sobre el mismo SHA en Ghidra. Las relaciones por puntero y salto a thunk se comprobaron en tablas o instrucciones donde el listado de llamadores directos era vacío. El perfil de REA usado fue `cb7a46390d16939d0aa2f9af62f7ae5404894165c5e4d33a11aa873289028fe5`.

| Ref. | Operación, ubicación y evidencia |
| --- | --- |
| E01 | `procedure_pseudo_code 0x5D7D92` → `ev_9daea5f0748f98fd0133e8a6d2294c8be335fc8f98a0dbd4d29148e34b559d51`. |
| E02 | Búsquedas de procedimientos → `ev_436569b3d7dec084ca52b5a2fc50dfa2a502b44c1b1803c3b9d5ec77846f7e57`, de cadenas → `ev_15760aa7d53e6dd4b32fa6834dbb06fe6dcb16b6ca6048decf4a157bff082b9f`. |
| E03 | `binary_overview` → `ev_f19be45b1b3d82faa952b3438f1d5ca64829d0af02ee86b3d761c0ff4be7b8b4`. |
| E04 | Bucle `0x4BB570/0x4BB480/0x4BB370` → `ev_64919039ff1cda32d83cb045eb6462df5422950c91b90112878d6dc612073300`, `ev_dfd7b6a1ffa15796cc02018cd69bc314456d44e0086c3800f0f8c4c26de04c3d`, `ev_9f4cc9441d99275a9fc0048a353b4d28f7cdc4ec88e9ece897f5e80fdfe80907`. |
| E05 | Registro del jugador `0x4E9120` → `ev_77a47648a42b19e00f615538a17d58c00c11b803106e31ea358325ebf4abc0c1`. Recorrido `0x4942D0` → `ev_ac2c0bac6d8ad29897cc5aef1cd06b110bb924e1d39b76e507197a0ed001cde0`. |
| E06 | Dossier del jugador `0x4CE390` → `ev_a2bf55a76eed75fb5f6aeb23c26a80c05d2a4a793a9ca36016ac6cbb8c4621c0`, llamada indirecta `0x4CE4D6` → `ev_a08ca0911bf7b15f9881752c42bcb558413eedcd34758bfaf1af5c26b001add7`. Inicialización `0x4CDBD0` → `ev_ee0408cd0ac55e2fced44d958ed4144006a574ae63770807abc3bd66baa5399c`. |
| E07 | `0x590DD0` XInput → `ev_d19c99c43a2947383fd8200dc9aa6d8570498ee8d2b4984eec853923d3d50af3`. `0x591590` teclado → `ev_ae75b4f85cd1182992a0bb8e2c0574b7b2c84d130f760610afa39297d9aae41e`. `0x5907D0` carga de preferencias → `ev_2c38da2a758d0fb691ececd421e1ccc58e367343554617ec19769f13d673fb58`. `0x5966B0` máscara y flancos → `ev_1bad4036e9a73c0141c96c18b5be2ecf8f99dceb9fbd3dcdaa541c892d978d56`. |
| E08 | `0x4AD010` normalización → `ev_e95380969b2c009f54502f73676dfd833709216a44f03aa0298843b6308f7a58`. `0x4E91C0` codificación → `ev_db8b4219b063dd5ce1cfc6519e5cedbaf2d68611d15a51724fe70afd6a87e1b7`. Dossier `0x4EEA60` con activación del pulso → `ev_a0257654511e5f9f6e5bd3164132109255ee2c5bbfa3f03fb8a78b16b898481f`. |
| E09 | `0x4EDFF0` → `ev_2084ecc62849b9fee59f1a5a157c2fcb4b912dbeb8d66449da7fdbbf97a7f345`. `0x496570` escala angular → `ev_83ee7c095ad8e553904c879e8db44e45f6629644c7892a58c8038a8d702aab43`. LLVM `0x4EE285–0x4EE31B`. |
| E10 | Reloj `0x578DE0` → `ev_74a27f25c3b09255a80006543a4156eb909917ae8e95de6ae6c7b8cef6750121`. presentación `0x58BA00` → `ev_266fd9dbb29656f504d847017a2da83b5fdcb1949e55f507c684c88f2a08d3e1`. constructor y configuración LLVM `0x589FD2`, `0x58C861`. Contador nominal `0x4ECA60`. |
| E11 | Dossier `0x4ED340` → `ev_085a4b1610511db03a66fdec0191e2da461efe9f51d5607591932ec68cdb0be4`. punteros `0x907818` → `ev_f8f55d4b2969b5f19f070d582e2c6c43759503d8f435f1982742b019bed37ba3`. registro 0 `0x905018` → `ev_ba3d26c10d105aa300c3017e91ca41f396e1cd97677e02e6489d330386cf07e7`. LLVM `0x4EEC90–0x4EEC95`, `0x4EE333–0x4EE334`. |
| E12 | Frenado `0x4ED700` → `ev_0fde12f64f409b2da67fc3edc4bfa8b6a13c0f6b091481417c3a0147a611cbdd`. umbral de contramarcha `0x4CCA60` → `ev_f5e37b34654d1180b8220f3e6a9f2ea42b60cc49dd20805c9f34753b897e4312`. parámetros comunes `0x904F18` → `ev_0ec6582e9612ac82b50f831be1e07f9430d5517ad9af937a574c54b086447b4a`. |
| E13 | `0x486750` aproximación angular → `ev_416bc2f94f0d346423e0e1cbcb2a57e018c4c773ebff9e3501a8d251ca75d275`. llamada `0x4EE315` → `ev_4f1f3fe22b89a7a534f7204c2fa976803a17f96121d9611a5703e5c798b23ed2`. |
| E14 | Suelo `0x4D9960` → `ev_b7352068d51d02f2836e1da3e196a0c1c65d429b402108590f6ad280cd0eac07`. contactos y desplazamiento `0x4D68A0`, `0x4D42F0`, `0x4D4950`. rutina de segmento `0x544AF0` → `ev_273404a4880869efa39e23c80f51fcd472477b56757f67d28c31fd52dc7d5b1d`. |
| E15 | Inicialización de aire `0x4E7B50` → `ev_4d1bf1172636d4dd8451e26c9b66ac236428ace52ab6d97d45c6fc066ca9381c`. dossier del arco `0x4E6840` → `ev_1d528ae0e30248d580a40217062274f67e7e96c2d7e854eb67e9b98882f4e0dc`. argumentos LLVM `0x4E8162–0x4E81D6`. Datos de salto `0x9050D8` → `ev_05fae53013539c1a4efbafa82601767d03d205ba79f1443a3087bccd3dbaead4`. |
| E16 | Control en aire `0x4E6E90` → `ev_ec76473120484c91944ba81d3b5e8b9994dd8892a58df190e0cf109cf5b6888f`. aterrizaje `0x4E6950` → `ev_3705db3c401bd8a00f6454d0b4c10cca07d042a77102040dec8af13e7e235603`. casos de rumbo `0x905128` → `ev_4287d4d144cc71ef12634ccec69e7570fbee8577554f98739d2b42ea7e91a3d1`. |
| E17 | Lista `0x9001EC` → `ev_f952f5bc7905d2e3a9e771c837e4e9b39c8a30775cb07ae4979c2e8cfb3c5a43`. dossier geométrico `0x4D5270` → `ev_abfc504cca1cdae37566719ccdbe839fa912aef15e275107ba5814af320911c8`. contactos aéreos `0x4D9F00`, tablas `0x9080F8` y `0x901738` y entradas `0x4EDCB0`, `0x4E7A70`. |
| E18 | Entrada grind `0x4E6640` → `ev_31596863d2638262200fa998f67649e38112e1385cf7beaf0989f326e21aef9e`. callback `0x4E6130`, avance `0x4E64C0`. dossier de rapidez `0x4E6220` → `ev_6cf7ef46e2cf3f77a7a3b65bbf8c0d973f5ce1f0022490c9b1237bc4f0cc8f31`. |
| E19 | Dossier de evento `0x4F0DC0` → `ev_36c5b089cdec308024eebf7e1c174adabacf90797815b7d4cf1465a9b0d701cc`. fin de cadena `0x4F0C70` → `ev_11124516ac0015862b21a67e578fd740fc3ea368d7d17055f6210631368ed6ec`. estado de superficie `0x4F1310` → `ev_ee92d781966bbd73fd6251fb3bc09754b617c2110782e9cac332132615a8cd0f`. |
| E20 | Presentación `0x4EB830` → `ev_b6b8ec8855dd555635fb198ac933ed0db2053ad75e44da5e201dd5a2635d2de4`. peso de giro `0x4CC5E0` → `ev_94009fdc2ee4f91f47272991be63ca55ebafc29da58bbabf8b1df2a8e50f7edb`. mezcla `0x4EAC60` → `ev_a86bbead35f96f63658a4a171de5835d49b00b22a797f816fa506d67d2c0801e`. |
| E21 | Cámara vinculada `0x4D27D0` → `ev_bf751ca9381acb1a12c52cf0df8d2e6dfbfc618c9fc6399027cb67dbeae4758f`. interpolación `0x4D1680` → `ev_8cd6a8bbb1de743b9be66332cd88c1c9ce32aaba40a1dc5779372ca145462f66`. publicación de matriz `0x4D11B0` → `ev_448c7f42952eab9a6619bfdc44f38b5ec975abb816849c478688b72328f26fc5`. |
| E22 | Inspección del árbol de FLOWSTATE. `FPSController.cs` líneas 353, 391, 694, 743, 835, 919 y 2705. `SkateBoardVisual.cs` línea 55. `MAIKOL.controller` líneas 90, 139, 153, 337 y 1208. `Packages/manifest.json` y `ProjectSettings/ProjectVersion.txt`. |
| E23 | Entrada `0x4D88A0` → `ev_f33c20604a44c33f120ccdea64c7c5631546920d85ecefad65788aab7ed35a40`. Emisión `0x4F11C0` → `ev_afc1b9fee0d94a0c150c75971d00a03464da75e34cd0b23ed56e55e96246daa0`. Bytes `0x9085A4` → `ev_5f83b8696b1199888a2d09aa1bba29432af04bca944879a22afd2f23b11c16a5`. |
