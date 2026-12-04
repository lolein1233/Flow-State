# Los muros hablan

## Probar Pisar el cielo

Abre `Assets/02_Escenas/CiudadNueva_L01.unity` en Unity 6000.0.41f1 y pulsa Play. Cada vez que entras en Play, Maikol empieza en el taller y Lata vuelve a ofrecerle el encargo. Al parar Play se descartan el progreso y los trazos del capítulo de esa sesión. Los checkpoints siguen funcionando mientras juegas. Para reiniciar manualmente durante Play, abre **FLOWSTATE → Ciudad Nueva → Inspeccionar misión y rutas** y usa **Reiniciar capítulo y borrar sus obras**.

Acércate a Lata en el taller, encuádralo y pulsa **E** para escucharle. Vuelve a pulsar **E** para aceptar. La mesa repone latas y **J** abre el encargo y el croquis en la libreta existente. La salida lateral del taller da a la calle. La fuente y el quiosco orientan hacia la escalera norte. Al volver a la plaza después del conflicto, busca el mural junto al puente y regresa al taller para contarle a Lata lo ocurrido.

En el cartel, **Q** activa el graffiti y el clic izquierdo deposita pintura. Sal con **Esc**, mira el puesto «Firmar la obra» y lee la consecuencia antes de pulsar **E**. Gana el panel con más celdas intervenidas y, a igualdad, el último que recibió una celda nueva. El umbral inicial son cuatro celdas de 0,12 m. Los chorreos se conservan visualmente y el disparo al aire carece de efecto narrativo. La obra y su decisión sobreviven al reintento.

Durante el encuentro, usa clic derecho para fijar objetivo, clic izquierdo para empujar, G para cubrirte y Alt más dirección para esquivar. También puedes interrumpir la pelea y tomar el descenso. RIEL tiene que perder el rastro para resolver una huida.

## Espacio y autoría

![Mapa de los puntos registrados en la escena](Mapa.png)

La referencia espacial es una instancia del modelo importado `Assets/06_Modelos/Map/Scenario/Scenario_MejoradoFase1.fbx`. En Gameplay la raíz se llama `Scenario_MejoradoFase1`. En la variante tiene el nombre español del encargo y mantiene el enlace al FBX. Antes del montaje conté 1.500 transformaciones incluida la raíz, 1.493 renderers y cero colliders propios. La variante incorpora 1.364 MeshCollider en las mallas y añade las superficies de juego como grupos separados. La fuente corresponde a `Parque_Pileta_Faroles_Monumento`, el quiosco a `Parque_Glorieta` y el panel ocre a `Torre_Heaven`.

| Zona | Referencia física | Contenido |
|---|---|---|
| Base | Fachada sur del local bajo Cube.098 | Taller cubierto, Lata, Nina, mesa, muro libre y mapa |
| Plaza | Fuente, glorieta y gradas | Quiosquero, vecina, dos murales con historias diferentes |
| Azoteas | E1.001 y su depósito de agua | Escala marcada, cornisas, recepción y panel de Tilo |
| Vía hundida | Borde occidental del canal, puente norte y puente sur | Andén, firma intervenida, caja, pestillo interior y dos retornos |
| Torre | Fachada del edificio E7.005 | Escala de doce tramos, apoyos de escalada, galería de inspección |
| Cartel | Panel ocre bajo el panel magenta | Tres paños, puesto de firma, pasarela de encuentro y salida de servicio |

Las rutas se descubren por proximidad. La plaza permite subir por escaleras continuas. Las azoteas añaden una firma libre, una orden de limpieza y un retorno a la calle. La vía hundida conduce a la caja del quiosco y vuelve a la cota de la calle mediante una segunda escalera. Los recorridos comparten el ascenso final. El inventario contiene los pivotes medidos de la variante, los identificadores y el tipo de activación. [Inventario de escena](Inventario.md)

La jerarquía de autoría está bajo `FLOWSTATE_CiudadNueva_L01`, con sistemas de nivel, seis zonas, RIEL, Ciudad Clara, cámaras y checkpoints. El menú de arquitectura reconoce la raíz existente. El menú de conexión enlaza referencias serializadas. En la ventana de inspección se pueden validar las referencias, ver la ruta de RIEL y ensayar los eventos en una copia de la progresión.

## Eventos y consecuencias

| Acto | Acción que abre el paso | Estado que se conserva |
|---|---|---|
| I. Ganarse el respeto | Escuchar a Lata, aceptar y salir del taller | Encargo y suministros |
| II. El barrio tiene vida | Alcanzar el perímetro de la torre | Rutas, opcionales, caja y pistas |
| III. Llegar al lugar imposible | Alcanzar la pasarela superior | Descanso, atajo y acceso al panel |
| IV. El cartel de la decisión | Depositar pintura válida y firmar | Obra, decisión, reputación y relaciones |
| V. RIEL aparece | Hacer que se retiren los rivales o perder a los perseguidores | Resolución y atención local |
| VI. La ciudad se está borrando | Volver a la plaza, ver la cuadrilla y hablar con Lata | Mural cubierto, reacción de la crew y libre exploración |

```mermaid
flowchart LR
  L[Lata] --> E[Exploración]
  E --> A[Azoteas]
  E --> B[Plaza]
  E --> C[Canal]
  A --> T[Ascenso]
  B --> T
  C --> T
  T --> O[Graffiti libre]
  O --> F[Confirmación]
  F --> R[RIEL]
  R --> D[Defensa]
  R --> H[Huida]
  D --> P[Operativo en la plaza]
  H --> P
  P --> V[Regreso a Lata]
```

La definición editable `Assets/Resources/CiudadNueva/PisarElCielo.asset` contiene condiciones, checkpoints y deltas. La misión reconstruye el estado desde eventos ordenados con IDs estables. La reputación utiliza el perfil existente, con recibos de recompensa para impedir repeticiones. La atención local y las relaciones de facción son magnitudes independientes. La pintura se archiva por superficie con su geometría de trazo, color y perfil de aerosol.

## Sistemas y archivos

| Área | Elementos |
|---|---|
| Proyecto | Unity 6000.0.41f1, URP 17.0.4, Input System 1.13.1, Cinemachine 3.1.7, Test Framework 1.4.6 |
| Reutilizados | FPSController, CharacterController, ClimbableSurface, Pintando, GraffitiSurfaceCanvas, GraffitiRaycastUI, SprayResourceSystem, QuickGraffitiBook, CombatLockOnController, CombatTarget y ReputationSystem |
| Extendidos | GraffitiRaycastUI, GraffitiSurfaceCanvas, Pintando, SprayResourceSystem, QuickGraffitiBook, PauseMenuController y ReputationSystem |
| Nuevos sistemas | Assets/01_Scripts/CiudadNueva/Progression y Paint, CiudadNuevaWorld, CiudadNuevaPoint, CiudadNuevaRielEncounter y CiudadNuevaRielRival |
| Autoría | Assets/01_Scripts/CiudadNueva/Editor, escena CiudadNueva_L01, mallas compartidas en CiudadNueva_Geometria |
| Pruebas | Assets/Editor/CiudadNuevaProgressionTests.cs, CiudadNuevaPaintTests.cs, CiudadNuevaRielTests.cs y CiudadNueva/Tests/PlayMode/CiudadNuevaScenePlayTests.cs |

La cápsula de Maikol en la escena mide aproximadamente 3,02 m de alto y 1,51 m de diámetro. El controlador configura 3 m/s de marcha, 6 m/s de sprint y 2,02 m de altura de salto. La escalada exige un marcador ClimbableSurface. Para la IA se emplean puntos de navegación sobre las pasarelas, con comprobación de suelo y visibilidad. Los secundarios usan el modelo de personaje existente como placeholder. RIEL viste azul y las cuadrillas llevan ropa de faena. Los materiales del FBX del barrio diferencian los grupos, y los nombres se orientan hacia Maikol al acercarse. El furgón, los utensilios, los puestos y las pasarelas están en blockout. El operativo anima rodillos y cubre el mural por etapas. Hay subtítulos provisionales. El plano final usa una cámara dedicada. Nina comenta la presencia de testigos y el escritor del canal recuerda qué hizo Maikol en el cartel.

## Evidencia y pendientes

Las capturas son de la escena local en Unity. [Ciudad original](Ciudad-antes.jpg) · [Taller](Taller.jpg) · [Cartel](Cartel.jpg) · [Vista de la plaza y la torre](Plaza-y-torre.jpg) · [Operativo de Ciudad Clara en Play Mode](Operativo.jpg)

La matriz de 18 combinaciones prueba las reglas de progresión y los checkpoints del modelo. Cada una de las tres rutas se cruza con pisar, respetar o exponer y con defenderse o escapar. Las pruebas de escena tienen un alcance distinto. Los ensayos físicos con CharacterController cubren la salida lateral, la conexión por la plaza, los doce tramos al cartel, el andén con ambos retornos y la salida lateral de la pasarela. Se verificó soporte bajo los siete checkpoints. Una sonda del tamaño de Maikol permite detectar bloqueos geométricos, pero no mide legibilidad o satisfacción del recorrido.

Falta el playtest continuo por las tres rutas con teclado y ratón, incluyendo agarre y salida a la azotea, recuperación de caídas y visibilidad del dibujo a distancia. También faltan la dirección de actores definitiva y las sesiones con jugadores nuevos. Las duraciones de 20–25 y 45–60 minutos y las metas de orientación, descubrimiento y comprensión del conflicto siguen abiertas. No se ha perfilado rendimiento en hardware objetivo.


[Resultados EditMode y PlayMode y matriz de las 18 ramas](Pruebas.md) · [Encuadre del cierre en Unity](Encuadre-final.jpg)
