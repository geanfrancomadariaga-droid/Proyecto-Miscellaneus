# Inventario de arte

Este documento lista todo el arte que usa el juego: de dónde sale cada imagen, quién la asigna y qué pasa si vuelves a ejecutar la herramienta después de cambiarla a mano. Está pensado para quien vaya a sustituir los provisionales por arte final.

**Convenciones:**
- **PPU** son los píxeles por unidad. 1 unidad = 1 celda del mapa = el tamaño del jugador.
- **«Herramienta»** es un menú de `Tools/Miscellaneus/` (código en `Assets/Editor/`).
- **«¿Pisa cambios manuales?»** indica qué pasa con un cambio hecho a mano en el Inspector si vuelves a ejecutar esa herramienta.

## Recursos (archivos)

| Archivo | Tamaño | Importación | Uso |
|---|---|---|---|
| `Assets/Art/Custom/Jugador_Caminata.png`, `_Atras.png`, `_Derecha.png`, `_Izquierda.png` (arte del autor, exportado de Aseprite) | 64×16 cada una (4 fotogramas de 16×16: `Jugador_Caminata_0..3`, `Jugador_Caminata_Atras_0..3`, etc.) | Sprite Multiple cortado en 16×16, 16 PPU (1 unidad), **Point**, sin compresión, sin mipmaps, Clamp, pivote centrado | Jugador: caminata de frente (abajo), de espaldas (arriba), derecha e izquierda; reposo con el fotograma 0 de la última dirección |
| `Assets/Art/Custom/Baya_de_fuego.png`, `Baya_de_escarcha.png`, `Savia.png` (arte del autor) | 16×16 cada uno, con color propio | Sprite Single, 16 PPU (1 unidad), **Point**, sin compresión, sin mipmaps, Clamp, pivote centrado | Puntos de recogida de Fuego, Escarcha y Savia |
| `Packages/com.unity.2d.sprite/.../Textures/v2/Square.png` (paquete de Unity) | 256×256 | Sprite, 256 PPU (1 unidad), Bilinear, compresión por defecto | **Provisional** de rivales, marcas y bomba |
| `Packages/com.unity.2d.sprite/.../Textures/v2/Circle.png` (paquete de Unity) | 256×256 | Igual que Square | Marcador de aterrizaje del apuntado |
| `Assets/Art/ThirdParty/Kenney_MonochromeRPG/tilemap_packed.png` | 272×128 (17×8 tiles de 16 px) | Sprite Multiple, 16 PPU, **Point**, sin compresión, sin mipmaps, Clamp, Full Rect | Tiles del mapa y sprite de la bruja |
| `Assets/Art/Shop/Shop temp 1.png` | 632×317 | Sprite Single, **Bilinear**, sin compresión, sin mipmaps, Clamp, tamaño máximo 1024, sin ajustes propios de Android | Fondo nítido de la Tienda (generado con IA) |
| `Assets/Art/Shop/Shop temp 2.png` | 632×317 | Igual que Shop temp 1 | Fondo difuminado de la Tienda |
| `Assets/Prefabs/FireBomb.prefab` | — | Usa `Square.png` | Bomba del jugador y aspecto del proyectil del rival |

- **El tileset:** lo configura «Integrar mapa del bosque» (`ForestMapSetupEditor.ConfigureTileset`) en cada ejecución. Si cambias su importación a mano, la herramienta la vuelve a dejar como en la tabla.
- **Los fondos de la Tienda:** lo mismo, con «Integrar diálogo de la bruja» (`ConfigureShopBackground`).
- **Los ingredientes:** los configura «Integrar arte de ingredientes» (en `PlayerArtSetupEditor`) en cada ejecución.
- **La caminata del jugador:** la configura «Integrar arte del jugador» (`PlayerArtSetupEditor`) en cada ejecución. Conserva los ids de los sprites ya cortados para no romper las referencias de la escena.

## Bosque (`SampleScene`)

| Elemento | Objeto | Sprite | Color y escala | Herramienta | ¿Pisa cambios manuales? |
|---|---|---|---|---|---|
| Jugador | `Player` (SpriteRenderer + `PlayerWalkAnimation`) | `Jugador_Caminata_0` al empezar (mira al frente). En ejecución, `PlayerWalkAnimation` elige la hoja por el eje dominante (empate = lateral, con margen de 0,15 para no parpadear) y recorre sus 4 fotogramas a 8/s; quieto, fotograma 0 de la última dirección | Blanco, 1×1 (1 unidad). Collider BoxCollider2D de 1×1, sin cambios. Sin volteo: cada lado tiene su hoja | «Integrar arte del jugador» pone el fotograma 0 de frente y las 4 listas (frente, arriba, derecha, izquierda) | **Sí:** el sprite del SpriteRenderer y las 4 listas se reescriben. **No** toca el sprite de reposo opcional, la velocidad ni el margen de dirección. El color no lo asigna nadie: lo controla `SlowTint` (azul claro mientras está ralentizado) |
| Rival 1 | `MeleeTestTarget` | `Square.png` | Gris (0,4), 0,6×0,6 | Ninguna asigna el sprite | No |
| Rivales 2 y 3 | `MeleeTestTarget_Duelo2` y `_Duelo3` | `Square.png` | Igual que el rival 1 | «Integrar tres duelos» los **clona** del rival 1 la primera vez | No: el clon solo se crea si no existe. Cambiar el rival 1 después no cambia los otros dos |
| Marca del rival | `Lugar del duelo/Marca del rival` | Copia la del rival 1 | Copia el color y la escala del rival 1 | «Integrar reto al rival» | **Sí:** en cada ejecución vuelve a copiar el sprite, el color, el material y el orden del rival 1. Cámbialo en el rival 1 |
| Puerta de la tienda | `Entrada a la tienda/Marca de la tienda` | Copia la del rival 1 | Gris del rival, 0,8×1,4 | «Integrar entrada a la tienda» | **Sí:** vuelve a copiar el sprite y el color del rival 1, y la escala 0,8×1,4 |
| Ingredientes | `Pickup_Fuego_01..03`, `Pickup_Escarcha_01..03`, `Pickup_Savia_01..03` | `Baya_de_fuego`, `Baya_de_escarcha` y `Savia`, según el elemento | Blanco (sin tinte), escala 0,75×0,75. Collider trigger de 0,533×0,533 local, para que la zona de recogida en el mundo siga siendo de 0,4×0,4. Mientras espera para reaparecer, el punto **se oculta** (SpriteRenderer y colliders apagados) | «Integrar arte de ingredientes» pone el sprite de su elemento, el color blanco, la escala y el tamaño del collider en los 9 puntos. «Distribuir el bosque» crea `_02` y `_03` copiando `_01` (solo la primera vez), así que heredan el sprite | **Sí:** el sprite, el color, la escala y el collider de los 9 puntos se reescriben. Para cambiar el arte, sustituye los PNG con el mismo nombre y vuelve a ejecutarla |
| Bomba del jugador | Instancias de `FireBomb.prefab` | `Square.png` | Gris (0,745), 0,25×0,25 | Ninguna asigna el sprite | No |
| Proyectil del rival | Objeto en ejecución «Enemy potion projectile (runtime)» | Sprite de `FireBomb.prefab` | Color y escala del prefab; tinte cian con Escarcha | «Integrar IA de pociones» copia el sprite, el color y la escala del prefab a cada rival | **Sí:** se vuelven a copiar del prefab. Cambia el prefab |
| Marcador de pociones del rival | Objeto en ejecución «Enemy potion marker (runtime)» | Textura generada en código: anillo de 32×32, discontinuo o sólido | Naranja (Fuego), cian (Escarcha), verde (Savia); escala = diámetro del área | `EnemyPotionCaster` en ejecución | No aplica: los colores están en el Inspector del caster, y la herramienta no los pisa |
| Zona de golpe del rival | Objeto en ejecución «Enemy melee danger zone (runtime)» | Textura generada en código: 16×16 con borde negro y blanco | — | `EnemyMeleeTelegraph` en ejecución | No aplica |
| Aterrizaje del apuntado | `PotionLandingMarker` | `Circle.png` | Lila semitransparente (0,81 / 0,67 / 1 / 0,65), 1×1 | Ninguna | No |

### Mapa

El Grid «Mapa» tiene tres Tilemaps: `Suelo` (orden −20, sin colisión), `Obstáculos` (−10) y `Bordes` (−10). Los dos últimos tienen colisión compuesta.

| Tile (`Assets/Art/Tiles/`) | Sprite del tileset | Colisión | Uso |
|---|---|---|---|
| `Suelo.asset` | `tilemap_packed_0` | No | Hierba |
| `Camino.asset` | `tilemap_packed_22` | No | Camino de tierra |
| `Arbol.asset` | `tilemap_packed_13` | Grid | Arboledas interiores |
| `Pino.asset` | `tilemap_packed_16` | Grid | Pinos sueltos |
| `Roca.asset` | `tilemap_packed_91` | Grid | Rocas |
| `ArbolBorde.asset` | `tilemap_packed_28` | Grid | Ya no se pinta: se conserva por si se quiere volver atrás |
| `ArbolBordeRegla.asset` (RuleTile) | 10/11/12 (fila superior), 27/29 (lados), 44/45/46 (fila inferior); centro 28 por defecto | Grid | Borde del mapa con contorno redondeado, más un anillo de 1 celda por fuera del mapa |

Cada tile mide 16×16 px, es decir, 1 unidad.

**Herramientas:** «Integrar mapa del bosque» y «Redondear borde de árboles».
- **El sprite de cada Tile** se asigna solo al crear el asset. Si lo cambias en el `.asset`, se respeta.
- **Los Tilemaps** solo se pintan si están vacíos, así que lo que repintes a mano se respeta. **Excepción:** «Redondear borde de árboles» cambia cualquier `ArbolBorde` de `Bordes` por la regla y completa el anillo exterior en las celdas vacías.
- **Las reglas de `ArbolBordeRegla`** se reescriben en cada ejecución. **Un cambio manual en sus reglas se pisa:** cámbialas en el código (`BorderRules`).

## Tienda (`Tienda`)

| Elemento | Objeto | Sprite | Tamaño y ajustes | Herramienta | ¿Pisa cambios manuales? |
|---|---|---|---|---|---|
| Fondo nítido | `Canvas/FondoNitido` | `Shop temp 1` | Pantalla completa sin deformar (AspectRatioFitter, Envelope Parent) | «Integrar diálogo de la bruja» | **Sí:** el sprite, el color y el ajuste se reescriben |
| Fondo difuminado y sombra | `Canvas/FondoDifuminado`, `Canvas/Sombra` | `Shop temp 2`; la sombra no tiene sprite (negro) | El alfa lo anima `ShopIntro` (sombra hasta 0,55) | La misma | **Sí** |
| Bruja | `Canvas/PrimerPlano/Bruja` | `tilemap_packed_120` (16×16, Point) | 320×320 px de UI (20×, escala entera a 960×540) | La misma | **Sí:** el sprite, el tamaño, la posición y el color se reescriben |
| Globo y cola | `Canvas/PrimerPlano/Globo`, `.../Cola` | Sin sprite (rectángulos de color) | Morado oscuro (0,086 / 0,059 / 0,122 / 0,92); la cola es un cuadrado de 28 px girado 45° | La misma | **Sí** |
| Texto e indicador | `.../Diálogo`, `.../Avance` («>>») | Fuente LegacyRuntime | Rich text activado | La misma | **Sí** |

## UI (todas las escenas)

- **Textos:** `UnityEngine.UI.Text` con la fuente integrada **LegacyRuntime**, en blanco.
- **Botones y paneles:** `Image` **sin sprite** (rectángulos de color). Botones en gris (0,30 / 0,28 / 0,32) y fondo en (0,09 / 0,08 / 0,10).
- **Joystick:** usa los sprites integrados de uGUI («UISprite» y «Background»).
- **Canvas:** Screen Space Overlay, con Canvas Scaler *Scale With Screen Size* a 960×540 y Match 0,5. Es el mismo en todas las escenas, copiado de `SampleScene` por «Crear escenas de juego».
- **MainMenu, Alquimia y Resultado** no tienen sprites propios: solo texto y botones.
- **¿Pisa cambios manuales?** «Crear escenas de juego», «Crear escena Resultado», «Integrar mesa de alquimia» e «Integrar diálogo de la bruja» reescriben los textos, colores y anclas de los objetos que crean. Un cambio de estilo hecho a mano en esos objetos se pierde al volver a ejecutarlas: hazlo en `GameScenesSetupEditor.cs` (`StyleText`, `ButtonColor`, `BackgroundColor`).

## Provisionales que conviene sustituir

1. **Rivales, puerta de la tienda, marca del rival y bomba** usan todos el cuadrado blanco o gris de Unity. El jugador y los ingredientes ya usan arte propio. Para usar arte final:
   - cambia el sprite de cada rival en el Inspector;
   - cambia el sprite de `FireBomb.prefab`.
   - Las marcas del rival y de la tienda copian el sprite del rival 1 al volver a ejecutar sus herramientas. **Ninguna herramienta copia el sprite del jugador a otro objeto.**
   - El jugador ya tiene las 4 direcciones. Para cambiarlas, sustituye las hojas `Jugador_Caminata*.png` con el mismo nombre y vuelve a ejecutar «Integrar arte del jugador». El sprite de reposo opcional, la velocidad y el margen se ajustan en el Inspector y la herramienta no los pisa.
2. **Fondo de la Tienda:** los archivos se llaman «temp». Sustitúyelos por la versión final con el mismo nombre, o cambia las rutas en `GameScenesSetupEditor.cs` (`ShopSharpPath` y `ShopBlurredPath`).
