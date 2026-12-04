# Validación en Unity

Editor 6000.0.41f1. La línea base del menú pasó 3 de 3 antes de editar. La ejecución EditMode posterior pasó 104 de 104, con 0 fallos y 0 omitidas.

| Suite EditMode | Pruebas aprobadas |
|---|---:|
| CiudadNuevaPaintTests | 6 |
| CiudadNuevaProgressionTests | 21 |
| CiudadNuevaRielTests | 5 |
| GraffitiInteractionTests | 40 |
| ParkourDetectionTests | 19 |
| QuickGraffitiTests | 10 |
| FlowState.Menu.Tests.GraffitiPlacementTests | 3 |

## Matriz de progresión

Cada celda corresponde a una prueba parametrizada ejecutada que restaura el estado en los checkpoints. Se ensaya la progresión hasta el regreso a Lata.

| Ruta | Pisar y defenderse | Pisar y huir | Respetar y defenderse | Respetar y huir | Exponer y defenderse | Exponer y huir |
|---|---|---|---|---|---|---|
| Azoteas | Pasó | Pasó | Pasó | Pasó | Pasó | Pasó |
| Plaza | Pasó | Pasó | Pasó | Pasó | Pasó | Pasó |
| Vía hundida | Pasó | Pasó | Pasó | Pasó | Pasó | Pasó |

## Pruebas físicas y capturas

En la variante de Unity se recorrieron con un CharacterController de las dimensiones de Maikol la salida del taller, el acceso a la plaza, las doce escaleras de la fachada, el andén bajo con sus dos accesos y el descenso lateral del cartel. Se corrigieron un cierre delante del taller, el solapamiento de los descansos con las rampas y una intersección entre la salida de servicio y el edificio. El recorrido ascendente desde las gradas terminó sobre la pasarela a Y = 183,35. También se verificó por raycast el apoyo de los siete puntos de retorno.

Las sesiones humanas, la medición de duración, el descubrimiento espontáneo y la comprensión narrativa quedan pendientes. No hay mediciones de rendimiento en Player.

## Play Mode en CiudadNueva_L01

Diez pruebas aprobadas en la escena, sin fallos ni omisiones. Unity registró 99,63 segundos de ejecución automatizada. [Resultados de ambas suites, caso por caso](Resultados-Unity.json)

| Casos | Qué se comprobó |
|---:|---|
| 1 | Maikol aparece sobre suelo firme, escucha la oferta de Lata, la acepta con una segunda interacción y sale físicamente del taller. |
| 1 | Desde el taller, el controlador recorre la plaza, sube los doce tramos de la fachada y alcanza el cartel sin teletransportes. La prueba dirige el movimiento por código. |
| 1 | La escala junto al aljibe admite la cápsula de Maikol y el sistema de escalada encuentra una recepción por encima de Y = 65. |
| 1 | Las tres tareas opcionales se pueden resolver antes de aceptar el encargo principal. La oferta de Lata sigue disponible. |
| 6 | Desde el acto IV, cada uno de los tres paneles recibe impactos y trazos reales de Pintando. Se comprueban la decisión previa a la firma, la obra archivada, la aparición de RIEL, la defensa o la huida, el blanqueo del mural y la conversación final con Lata. |

Los seis casos que parten del cartel usan los puntos de retorno a la plaza y al taller para abreviar los desplazamientos después del encuentro. La pintura se guarda en un directorio temporal. Las mediciones por tramos de los dos saltos de azotea, la galería extendida, su salida pública y los accesos al canal figuran en el [inventario físico](Inventario.md).

La validación de referencias en la escena dio cero scripts faltantes, 26 componentes de interacción o volumen y siete superficies vinculadas al graffiti.

## Reinicio al volver a pulsar Play

Se verificaron dos entradas consecutivas en Play en la escena CiudadNueva_L01. En la primera, Maikol empezó en el taller, aceptó el encargo de Lata y se desplazó 1,50 m. Al parar Play se comprobó que el guardado temporal estaba vacío. Al entrar de nuevo apareció sobre `CN_A01_Checkpoint`, en el estado `Offer`, con la aceptación en falso.
