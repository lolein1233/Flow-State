# FLOW STATE: qué falta respecto al GDD

Fecha: 27 de diciembre de 2026.

**Cómo se revisó:** GDD completo de Google Docs, sus diagramas (vistos en la copia local del 6 de octubre), el código de `Assets/01_Scripts` y las escenas. La escena `Obra_L01` se inspeccionó abierta en Unity. No se jugó una partida completa, no se corrieron pruebas y no se midió rendimiento.

**Estados**

- **Falta:** no hay nada en el juego.
- **Parcial:** existe una parte, o existe solo como guion fijo de una misión.
- **Desconectado:** está construido, pero el jugador no llega a verlo.

**Prioridad:** P0 cierra el vertical slice. P1 son los sistemas que sostienen el juego. P2 es contenido de campaña. P3 es pulido y lanzamiento.

---

## 1. Lo que el jugador tiene hoy

JUGAR carga `Obra_L01`: una misión lineal con tutorial, sigilo, ascenso, cartel, fuga, encuentro con la crew, detención en el callejón, subida por cornisas y tres carteles en la azotea. Termina con una invitación y vuelve al menú.

Hay además un segundo capítulo, `CiudadNueva_L01` («Pisar el cielo»), que **no está en Build Settings y ningún script lo carga**. Contiene buena parte de lo que el GDD pide y a la misión actual le falta:

- decisión con tres salidas (pisar, respetar o exponer) y diálogos que cambian según lo elegido;
- crew rival (RIEL) con pelea no letal o huida;
- guardado de progreso y de la pintura;
- encargos secundarios, vecina, quiosquero, libreta con objetivos, croquis y pistas;
- cuadrilla de Ciudad Clara que tapa un mural.

Sus personajes y parte del escenario son provisionales, y usa una versión anterior de la ciudad. Qué hacer con este capítulo es la decisión que más trabajo ahorra o cuesta (ver sección 13).

---

## 2. Vertical slice: el GDD contra el juego

| Elemento del GDD | Estado | Qué falta |
| --- | --- | --- |
| 10 a 15 minutos | Sin medir | Cronometrar partidas de personas que no conozcan el juego |
| Callejón, azotea | Hecho | Nada |
| Local cerrado, paso bajo nivel | Parcial | Hay quiosco y un paso nivel elevado; no hay paso bajo nivel jugable |
| Muro comunitario | Falta | Un mural vecinal que se pueda respetar o dañar |
| Pintar sobre la campaña de Ciudad Clara | Hecho | Nada |
| «Sin destruir un mural vecinal cercano» | Falta | El conflicto central del slice no existe |
| Movimiento, trepa, sigilo, caps, menú diegético, escape | Hecho | Nada |
| Ruido de spray | Falta | Los guardias solo oyen los pasos; pintar es silencioso para ellos |
| Flow State | Falta | Solo cambia la paleta al sacar la lata (ver MEC-01) |
| Guardia y miembro de crew | Hecho | Nada |
| Vecino | Parcial | Nueve vecinos que caminan, pero no hablan ni reaccionan |
| Rival que deja marca | Desconectado | Existe en `CiudadNueva_L01` |
| Noticia posterior | Hecho | Portada de prensa con titulares según la pieza |
| Cambio visual del muro | Parcial | Ocurre en cinemática; falta que quede en el mundo |
| Variación de reputación | Desconectado | Se suma, pero el jugador nunca la ve |
| Decisión final: fama o barrio | Falta | La misión termina siempre igual |

---

## 3. Mecánicas

### Graffiti

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| MEC-01 | **Flow State**: medidor o condición por ritmo, precisión y riesgo; efectos de trazo estable, sonido comprimido y rutas resaltadas; salida y enfriamiento | Falta | Paleta «Flujo creativo» al entrar en modo graffiti | P0 |
| MEC-02 | **Capas de pieza**: boceto, relleno, outline, sombra, brillo, detalles y tag final, con piezas incompletas o perfectas | Falta | Pintura libre y 14 diseños que se revelan al mantener clic | P1 |
| MEC-03 | Evaluación de calidad de la pieza | Parcial | El cartel distingue tamaño y cobertura para el titular y la recompensa | P1 |
| MEC-04 | **Selector de intención**: tag, mural, denuncia o respuesta a rival | Falta | Solo la decisión de tres paneles en Ciudad Nueva | P0 |
| MEC-05 | Plantillas / stencil | Falta | Nada | P1 |
| MEC-06 | Stickers que se pegan | Falta | Hay arte de stickers en la libreta | P2 |
| MEC-07 | Caps dañadas y desgaste | Falta | Cinco boquillas en buen estado | P2 |
| MEC-08 | **Superficies con efecto**: concreto, metal, ladrillo, madera, vidrio, cartel, tren y muro húmedo | Falta | Toda pared pintable se comporta igual | P1 |
| MEC-09 | Cromado y marcador como acabados | Parcial | Hay plumón; no hay pintura cromada | P2 |
| MEC-10 | Alfabetos y estilos desbloqueables | Falta | Los 14 diseños están disponibles desde el inicio | P2 |
| MEC-11 | Menú de pintura que gotea, vibra o aparece incompleto en persecución | Falta | Menú diegético estable | P3 |

### Persistencia y ciudad que recuerda

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| MEC-12 | **Guardar las obras** en la misión principal | Desconectado | El archivo de pintura funciona en Ciudad Nueva; `Obra_L01` no lo usa | P0 |
| MEC-13 | Registro por obra: ID, estilo, autor, estado de limpieza y respuesta social | Falta | Se guardan trazos por superficie, no una ficha de obra | P1 |
| MEC-14 | Limpieza municipal, desgaste y repintado rival fuera de cinemáticas | Falta | Limpieza guionizada | P1 |
| MEC-15 | Restaurar murales | Falta | Nada | P2 |

### Parkour

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| MEC-16 | Cruzar cables | Falta | Los cables son decoración | P2 |
| MEC-17 | Bajar por canaletas | Parcial | Escalada continua y descenso por muro; falta un descenso propio | P2 |
| MEC-18 | Caída controlada y mejoras de trepa desbloqueables | Falta | Pirueta aérea y todo el movimiento desde el inicio | P2 |

Hecho: correr, vault, trepar, colgarse, cornisas, salto entre bordes, wall jump y pintar colgado.

### Sigilo, escape y combate

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| MEC-19 | **Ruido del aerosol** que atraiga guardias | Falta | El radio de ruido depende solo de la velocidad al caminar | P0 |
| MEC-20 | Luz y sombra como escondite | Parcial | Las cámaras detectan dentro de su haz; los guardias ignoran la iluminación | P1 |
| MEC-21 | IA completa: patrulla, sospecha, búsqueda, persecución, pérdida y retorno | Parcial | La patrulla se detiene y mira; la persecución existe solo en el tramo del andamio | P1 |
| MEC-22 | Vecinos que alertan o encubren según confianza | Falta | Vecinos que caminan | P1 |
| MEC-23 | Patrullas policiales, perros, hora y ropa | Falta | Nada | P2 |
| MEC-24 | **Herramientas de escape**: cegar con spray, distraer, cerrar rejas, usar la mochila y mezclarse con la gente | Falta | Correr, vallas que hacen tropezar a los guardias | P1 |
| MEC-25 | Combate no letal en la misión principal | Desconectado | Empujar, cubrirse y esquivar, solo contra RIEL | P2 |

### Economía, crew y progresión

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| MEC-26 | **Economía**: latas limitadas, dinero, favores, información | Falta | Suministro infinito; existe el código para latas contadas | P1 |
| MEC-27 | Límite de inventario y elección de equipo antes de salir | Falta | Mochila con aerosol, rodillo, plumón y libreta | P1 |
| MEC-28 | **Reputación de cinco ejes** | Parcial | Hay tres: reconocimiento, respeto de crew e impacto. Faltan heat, distorsión mediática e integridad; la confianza barrial no tiene eje propio | P0 |
| MEC-29 | Que la reputación cambie algo | Falta | Ningún sistema lee sus valores salvo su propio menú | P1 |
| MEC-30 | Crew jugable: rumores, distracciones, acceso, debates | Falta | Feña y Toño hablan en cinemáticas | P2 |
| MEC-31 | **Cinco ramas de progresión** | Falta | Nada | P1 |
| MEC-32 | Requisitos para abrir zonas | Falta | Nada | P2 |

---

## 4. Historia y narrativa

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| HIS-01 | **Prólogo en Nueva York** | Falta | Nada | P2 |
| HIS-02 | Regreso a Santiago y motivo del personaje | Falta | La misión empieza sin contar quién es Maikol | P0 |
| HIS-03 | **Nadir**: tutorial, amistad y muerte o desaparición | Falta | Nada | P1 |
| HIS-04 | Pillo | Falta | Nada | P2 |
| HIS-05 | Vela y el conflicto sobre escuchar los muros | Falta | Nada | P1 |
| HIS-06 | Borja, rival principal | Falta | RIEL cumple una función parecida en Ciudad Nueva | P1 |
| HIS-07 | Director Valdivia | Falta | Hay un «Valdés» en Ciudad Nueva y una voz de altavoz municipal | P1 |
| HIS-08 | Acto I completo | Parcial | La misión de la obra cubre primer contacto con ciudad y crew | P1 |
| HIS-09 | Actos II, III, IV y V | Falta | Ciudad Nueva tiene material útil para el II | P2 |
| HIS-10 | **Cinco finales** y sus condiciones | Falta | Un solo cierre | P2 |
| HIS-11 | Diálogos con opciones | Falta | Diálogos lineales con subtítulos | P1 |
| HIS-12 | Historia ambiental: rumores, murales borrados, documentos | Parcial | Afiches y anuncios de Ciudad Clara | P1 |
| HIS-13 | Manipulación de medios e intereses inmobiliarios | Parcial | Portada de *La Calle* y orden de borrado | P2 |
| HIS-14 | Voces de personajes | Falta | Altavoz municipal; las voces de patrulla solo están en Ciudad Nueva | P2 |

Los personajes del GDD (Nadir, Pillo, Vela, Borja, Valdivia) no aparecen en ningún script ni dato. En su lugar hay Feña, Toño, Lata, Nina, Eliana, Pipa y RIEL, que el GDD no menciona.

---

## 5. Misiones

| Tipo del GDD | Estado | Nota | P |
| --- | --- | --- | --- |
| Rooftop legendario | Hecho | Cartel de la obra y tres carteles de azotea | |
| Bombing rápido | Parcial | 20 muros libres opcionales; falta la presión de tiempo o heat | P1 |
| Mural comunitario | Falta | | P1 |
| Tren o transporte | Falta | No hay trenes jugables | P2 |
| Stencil narrativo | Falta | Depende de MEC-05 | P2 |
| Duelo de crew | Desconectado | Encuentro con RIEL en Ciudad Nueva; es pelea, no competencia de estilo | P2 |
| Restauración | Falta | Depende de MEC-15 | P2 |

También faltan: selección de misión, brief, pantalla de preparación, pantalla de resultado y rejugabilidad.

---

## 6. Niveles

| ID | Lugar del GDD | Estado | P |
| --- | --- | --- | --- |
| NIV-01 | Recuerdo de Nueva York | Falta | P2 |
| NIV-02 | Barrio San Cristóbal Bajo | Parcial: la ciudad actual podría cumplir ese papel, pero no lleva ese nombre ni identidad | P1 |
| NIV-03 | Block Aurora | Falta | P1 |
| NIV-04 | Patio de trenes La Maestranza | Falta | P2 |
| NIV-05 | Cerro Cartel | Falta | P2 |
| NIV-06 | Oficina Ciudad Clara | Falta | P2 |
| NIV-07 | Paso bajo nivel Los Copihues | Falta | P2 |

- **NIV-08.** El mapa del GDD muestra cinco zonas y la tabla nombra siete lugares. No dice qué lugar va en qué zona.
- **NIV-09.** Falta un modelo semiabierto. La obra está escrita paso a paso y no deja elegir misión ni orden.
- **NIV-10.** Falta conectar escenas. El único destino de JUGAR es la obra, y al terminar se vuelve al menú.
- **NIV-11.** `Gameplay` sigue incluida en la build, pero ningún menú lleva a ella.

---

## 7. Arte y apartado visual

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| ART-01 | Modelos de Nadir, Pillo, Vela, Borja y Valdivia | Falta | Maikol, Feña, Toño, Basti, Nico, Pato, guardia y tres vecinos | P1 |
| ART-02 | Crews rivales con identidad propia | Falta | El GDD tiene concept de una crew «Sombra» sin modelar | P2 |
| ART-03 | Reemplazar los personajes provisionales de Ciudad Nueva | Falta | | P1 |
| ART-04 | Más variedad de vecinos | Parcial | Tres modelos para nueve personas | P2 |
| ART-05 | Cambios de ropa | Falta | | P3 |
| ART-06 | Animaciones propias de pintar, hablar, discutir y ser atrapado en juego | Parcial | Movimiento completo y poses de cinemática | P1 |
| ART-07 | Identidad santiaguina: cerros, blocks, micros y pasajes reconocibles | Parcial | Ciudad propia con comercio, rejas, cables y una micro | P1 |
| ART-08 | Y2K en el mundo: cibercafé, teléfonos, plásticos y cromo | Parcial | Presente en menús y reproductor | P2 |
| ART-09 | Pavimento mojado, charcos y humedad | Falta | No encontré lluvia ni superficies húmedas | P2 |
| ART-10 | VHS, scanlines y glitches de medios | Parcial | Grano y aberración cromática; faltan scanlines y glitch | P2 |
| ART-11 | Viento en altura y vapor | Falta | Polvo, spray y niebla de salida | P3 |
| ART-12 | Distorsión de cámara en Flow | Falta | FOV al correr ya existe | P1 |
| ART-13 | Muralismo chileno y capas de crews rivales en los muros | Parcial | Graffiti en la libreta y algunos muros | P1 |

Hecho: cel-shading, contornos, halftone, paletas emocionales, iluminación nocturna, neones, faroles, interiores en ventanas, niebla y tránsito.

---

## 8. Sonido

El audio es el apartado más atrasado respecto al GDD.

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| SON-01 | **Sonido del aerosol al pintar** | Desconectado | El sistema lo genera, pero viene silenciado por defecto y nada lo activa | P0 |
| SON-02 | Pasos, salto, caída, agarre y respiración de Maikol | Falta | Solo se oyen los pasos de las patrullas | P0 |
| SON-03 | **Música por estado**: exploración, infiltración, pintura, flow, persecución y consecuencia | Falta | Un solo tema en bucle; baja de volumen en cinemáticas | P0 |
| SON-04 | Mezclador con grupos y snapshots | Falta | No hay ningún AudioMixer en el proyecto | P0 |
| SON-05 | Ambiente de ciudad: tránsito, perros, radios, zumbido, viento | Falta | Nada continuo | P1 |
| SON-06 | Sirenas y capa de persecución | Falta | Un silbato de guardia | P1 |
| SON-07 | Radio pirata, noticieros y rumores | Falta | Nada | P2 |
| SON-08 | Banda sonora suficiente | Parcial | Tres pistas para todo el juego | P2 |
| SON-09 | Sonido por superficie y cambio de cap | Falta | Fricción de rodillo y plumón | P2 |

---

## 9. Interfaz y accesibilidad

| ID | Falta | Estado | Lo que ya hay | P |
| --- | --- | --- | --- | --- |
| UI-01 | **Ver la reputación** | Desconectado | El menú está hecho, pero no hay tecla ni botón que lo abra | P0 |
| UI-02 | **Mapa fanzine** | Falta | Croquis en Ciudad Nueva; rastro con V en la obra | P1 |
| UI-03 | Brief, preparación y resultado de misión | Falta | | P1 |
| UI-04 | Continuar y nueva partida | Falta | El menú tiene JUGAR, GALERÍA, CONFIG y SALIR | P0 |
| UI-05 | Mensajes por teléfono, radio y notas | Falta | Papel entregado por la crew | P2 |
| UI-06 | Opciones completas: sensibilidad, invertir eje, resolución, calidad, pantalla y volúmenes separados | Falta | Volumen general y movimiento reducido | P0 |
| UI-07 | Opciones y mapa dentro de la pausa | Falta | Volver, botones, menú principal y salir | P1 |
| UI-08 | **Mando en el juego** | Falta | Funciona en el menú y el skate; el movimiento y la pintura leen teclado y mouse | P1 |
| UI-09 | Reasignar teclas | Falta | Lista de botones con B | P2 |
| UI-10 | Tamaño de subtítulos, daltonismo, alto contraste y alternativas a mantener pulsado | Falta | Movimiento reducido | P2 |
| UI-11 | Idiomas | Falta | Textos en español dentro del código | P3 |
| UI-12 | HUD que se limpia en Flow | Falta | Depende de MEC-01 | P1 |
| UI-13 | Créditos | Falta | Hay créditos de imágenes en un archivo, no en pantalla | P2 |

---

## 10. Técnica y producción

| ID | Falta | Estado | P |
| --- | --- | --- | --- |
| TEC-01 | **Guardado general**: misión, obras, reputación y equipo | Falta en la obra: cerrar el juego reinicia la misión, pero conserva la reputación | P0 |
| TEC-02 | Reiniciar partida | Falta: las recompensas ya cobradas no vuelven a entregarse y el jugador no puede borrarlas | P0 |
| TEC-03 | Reputación inicial | Un jugador nuevo parte con 35, 20 y 45 puntos, marcados en el código como valores de desarrollo | P0 |
| TEC-04 | Evitar repetir recompensa | Cada diseño rápido suma 5 de impacto, sin límite por lugar | P1 |
| TEC-05 | Build actualizada | La última en `Builds` es del 25 de octubre | P0 |
| TEC-06 | Medición de rendimiento | Sin datos. La escena tiene 465 luces activas, 6 con sombra, y 4.806 mallas activas | P0 |
| TEC-07 | Partidas de prueba con personas | No encontré registros | P0 |
| TEC-08 | Datos de publicación | La empresa figura como «DefaultCompany», versión 0.1.0 | P1 |
| TEC-09 | Limpieza | Dos escenas `InitTestScene` sueltas y ciudades antiguas desactivadas dentro de la obra | P2 |
| TEC-10 | Tráiler final, página de Steam y press kit | Hay material de tráiler en prototipo | P3 |

### Riesgo legal que conviene resolver pronto

El GDD dice «inspirarse sin reproducir». La libreta incluye logos de Korn, Limp Bizkit, Slipknot, Mudvayne, Staind, Run-DMC, (hed)p.e. y MTV, además de fotos de graffiti de terceros. El propio `CREDITOS.txt` avisa que hay que revisar permisos antes de publicar. También hay que confirmar la licencia del audio `FlowState_MadeYouLook_TrailerEdit_PREVIEW.mp3`.

---

## 11. Lo que hay que corregir en el GDD

### Contradicciones

| ID | Problema | Decisión necesaria |
| --- | --- | --- |
| GDD-01 | El protagonista aparece como Maikol, Maicol y Maik | Un nombre y un apodo |
| GDD-02 | Resuelto el 27-dic-2026: la historia va de 1998 a 2000. El diario del juego dice 6 de abril de 1999 y Ciudad Nueva dice 1999. Quedan imágenes de la libreta posteriores a 2000 | Reemplazar esas imágenes |
| GDD-03 | Nadir «muere o desaparece» | Elegir una y ubicarla en un acto; la tabla de actos no lo menciona |
| GDD-04 | Maikol crea su crew, pero el diagrama ya la da formada por Nadir, Pillo y Vela | Contar cómo se forma |
| GDD-05 | Hay que «derrotar al jefe de la crew», pero el combate es solo escape | Definir si es duelo de graffiti o pelea |
| GDD-06 | Cinco ejes de reputación en el diseño y tres en el prototipo | Definir los ejes finales |
| GDD-07 | Los personajes del GDD y los del juego no coinciden | Renombrar, reemplazar o sumar |
| GDD-08 | Siete ambientes contra cinco zonas | Asignar cada lugar |
| GDD-09 | El diagrama de controles dice Shift para sigilo y Tab para modo; en el juego son correr y boquilla, y el sigilo es Ctrl | Rehacer el diagrama |

### Datos vencidos en la sección 13

- Build Settings tiene tres escenas, no dos, y JUGAR carga `Obra_L01`, no `Gameplay`.
- Los consumos de lata son 2,2 de pintura, 4,2 de mezcla al pintar y 0,06 en reposo. El GDD dice 4, 7,5 y 0,12.
- Las paletas son Cómic, Neutral, Rabia y Flujo creativo. «Duda» y «Claridad» ya no existen.
- En el reproductor, las flechas cambian canción y volumen. Ya no hay BPM ni teclas numéricas.
- El índice anuncia 13.14 y 13.15, pero esas secciones no están en el documento.
- La ficha técnica todavía dice «preproducción con placeholders».

### Cosas del juego que el GDD no cuenta

- La misión de la obra, sus personajes y su final.
- Agacharse, escuchar con X, cámaras con foco y persecución.
- Cornisas y pintar colgado.
- Mochila, rodillo, plumón y libreta.
- Rastro y máscaras que marcan muros opcionales.
- Prensa, detención e invitación como cinemáticas.
- Vecinos, tránsito y semáforos.
- El capítulo Ciudad Nueva y la crew RIEL.
- **El skate:** hay un sistema extenso con trucos y rieles, está apagado en la obra y el GDD no lo nombra.

---

## 12. Lo que le falta al GDD como documento

| ID | Sección ausente | Para qué se necesita |
| --- | --- | --- |
| DOC-01 | Condiciones de victoria, derrota y reintento | Hoy no se define qué pasa al ser atrapado |
| DOC-02 | Reglas y números del Flow State | Sin esto no se puede programar |
| DOC-03 | Tabla de reputación: qué acción mueve qué eje y qué umbral abre cada final | Los finales solo dicen «alta» o «baja» |
| DOC-04 | Economía: precios, fuentes y gastos | Solo se listan recursos |
| DOC-05 | Árbol de progresión con costos y orden | Solo hay ramas generales |
| DOC-06 | Ficha por misión: objetivo, pasos, rutas, fallos, recompensa y consecuencia | No hay ninguna |
| DOC-07 | Ficha por nivel: plano, entradas, salidas, spots, vigilancia y duración | Solo hay función general |
| DOC-08 | Escaleta y guion por acto, con diálogos | Solo hay premisa y giros |
| DOC-09 | Biografía, voz, relaciones y arco de cada personaje | Una línea por personaje |
| DOC-10 | Comportamiento de cada enemigo: visión, oído, tiempos y reacciones | Solo se listan estados |
| DOC-11 | Tutorial y curva de dificultad | No existe |
| DOC-12 | Diseño de guardado y puntos de control | No existe |
| DOC-13 | Controles de mando y accesibilidad | No existe |
| DOC-14 | Lista de assets de arte, animación y sonido con responsable y estado | No existe |
| DOC-15 | Guía de estilo: paleta con códigos, tipografías, proporciones y presupuesto de polígonos y texturas | Solo hay descripción |
| DOC-16 | Requisitos de PC, resolución y FPS objetivo | No existe |
| DOC-17 | Plan de pruebas con criterios de éxito | No existe |
| DOC-18 | Propuesta comercial: competencia, precio, público y alcance mínimo | Solo hay público objetivo |
| DOC-19 | Alcance realista | 8 a 12 horas, siete lugares y cinco finales para cuatro personas; falta decir qué se corta primero |
| DOC-20 | Clasificación por edad, derechos y licencias | Solo se menciona como riesgo |
| DOC-21 | Historial de versiones del documento | No existe |

---

## 13. Orden de trabajo propuesto

1. **Decidir lo que bloquea** (equipo): año, nombre, reparto, futuro de Ciudad Nueva y si el skate entra.
2. **Reparar lo desconectado:** SON-01, UI-01, TEC-02 y TEC-03. Son los cambios más pequeños.
3. **Cerrar el vertical slice:** MEC-01, MEC-04, MEC-12, MEC-19, MEC-28, HIS-02, SON-02 a SON-04, UI-04, UI-06, TEC-01 y el mural vecinal con su decisión final.
4. **Probarlo:** TEC-05, TEC-06 y TEC-07.
5. **Construir los sistemas P1:** capas, superficies, IA, escape, economía, progresión, mapa y mando.
6. **Producir contenido P2:** personajes, barrios, misiones, actos y finales.

**Sobre Ciudad Nueva:** recomiendo llevar sus sistemas a la obra (decisión, guardado de pintura, libreta) y usar su historia como segunda misión, adaptada a la ciudad actual. Reconstruirlos desde cero repetiría trabajo hecho.
