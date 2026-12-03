# Miscellaneus

Juego móvil 2D de **fantasía oscura**, con **alquimia** y **combate cenital**. Eres un aprendiz de alquimista: recoges ingredientes en el bosque, elaboras pociones en la mesa de alquimia y te enfrentas a tres rivales que también saben usarlas.

**Objetivo:** ganar los tres duelos seguidos. Si caes en cualquiera de ellos, la partida empieza de cero.

▶️ **[Ver el video demo en YouTube](https://youtu.be/K9FnldNl8c4)** · 📦 **[Descargar el APK](https://github.com/geanfrancomadariaga-droid/Proyecto-Miscellaneus/releases)**

**Arte propio:** el jugador, con caminata animada en 4 direcciones, y los ingredientes (baya de fuego, baya de escarcha y savia) son pixel art de Geanfranco Madariaga, hecho con Aseprite. Los rivales y la bomba siguen usando arte provisional. El mapa y la bruja usan el tileset de Kenney. El inventario completo está en [`docs/ARTE.md`](docs/ARTE.md).

## Capturas

Capturas tomadas en un Samsung Galaxy J6+ (1480×720).

| Bosque | Recolección |
|---|---|
| ![Bosque](docs/capturas/bosque.png) | ![Recolección](docs/capturas/recoleccion.png) |
| El bosque al empezar: el objetivo del duelo arriba y el inventario de ingredientes abajo. | Recogiendo bayas: el contador de Fuego y Escarcha sube. |

| Combate | Duelo |
|---|---|
| ![Combate](docs/capturas/combate.png) | ![Duelo](docs/capturas/duelo.png) |
| El rival lanza una bomba de Fuego: el círculo naranja marca dónde caerá. | Duelo contra el rival 1, con el botón **X** de ataque cercano y la bomba equipada. |

| Tienda | Alquimia | Derrota |
|---|---|---|
| ![Tienda](docs/capturas/tienda.png) | ![Alquimia](docs/capturas/alquimia.png) | ![Derrota](docs/capturas/derrota.png) |
| La bruja explica la gramática de las pociones. | La mesa de alquimia elaborando una Bomba de Fuego. | Al caer en un duelo, la partida termina y empieza de cero. |

- **Video demo (YouTube):** https://youtu.be/K9FnldNl8c4
- **Descarga del APK:** en [GitHub Releases](https://github.com/geanfrancomadariaga-droid/Proyecto-Miscellaneus/releases)

## Cómo se juega

1. **Bosque:** recoge ingredientes (Fuego al noreste, Escarcha al noroeste y, más adelante, Savia al sureste). Cada punto reaparece a los 30 s.
2. **Tienda:** la bruja te da pistas según tu progreso. Es una pantalla fija, estilo novela visual.
3. **Mesa de alquimia:** elabora pociones con la gramática **BASE → EFECTO → MODIFICADOR**:
   - bases: **Vial** (se bebe) o **Bomba** (se lanza);
   - efectos: **Fuego**, **Escarcha** y **Savia**;
   - modificador: **Doble** (alarga el efecto; solo con Escarcha o con Vial + Fuego).
4. **Duelo:** acércate al rival y pulsa **RETAR AL RIVAL**. Hay tres duelos y cada rival es más duro que el anterior (100, 120 y 150 PV).
5. **Progresión:**
   - al ganar el duelo 1 se desbloquea la **Savia**;
   - al ganar el duelo 2, el modificador **Doble**;
   - antes de cada duelo hay que elaborar la poción recién desbloqueada.
6. **Derrota:** la pantalla de Resultado ofrece **Reintentar** (partida nueva desde cero) o **Menú**.

### Los rivales

- **Ataque con pociones** (modo inicial): mientras estés dentro de su radio exterior, te lanza pociones.
  - El círculo te sigue un instante, se fija y avisa antes de caer.
  - Si sales del círculo a tiempo, la esquivas.
  - Fuego hace daño. Escarcha te ralentiza. En el duelo 3, el rival además se cura con Savia cuando le queda la mitad de vida.
- **Duelo cercano:** empieza con tu primer golpe efectivo. Deja de lanzar, te persigue y te ataca cuerpo a cuerpo.
- **Persecución frenética:** desde su 5.º ataque cercano. Va más rápido y ataca más seguido.
- **Vuelta a las pociones:** si te alejas del alcance cercano durante 4,5 s seguidos, vuelve a lanzar pociones.

### Controles táctiles

| Control | Acción |
|---|---|
| Joystick (mitad izquierda) | Moverse |
| Botón **X** | Ataque cercano |
| Arrastrar en el control de apuntado | Apuntar y lanzar la bomba seleccionada |
| Botón de fórmula | Cambiar la poción equipada |
| **USAR VIAL** | Beber el vial equipado |
| **RETAR AL RIVAL** / **ENTRAR A LA TIENDA** | Aparecen al acercarte |
| Pausa | Pausar y reanudar el duelo |
| Toque en la Tienda | Completar la frase de la bruja y pasar a la siguiente |

## Tecnología

- Unity **6000.3.27f1**, **URP 2D**
- **C#**
- **Input System** 1.20 (joystick táctil propio, `RecoverableOnScreenStick`)
- uGUI y Tilemap con Tilemap Extras (RuleTile)
- Unity Test Framework (pruebas PlayMode)
- Plataforma: **Android** (API mínima 25)

## Arquitectura

### Escenas

| Índice | Escena | Contenido |
|---|---|---|
| 0 | `MainMenu` | Título, JUGAR, música y efectos de sonido (persisten entre escenas) |
| 1 | `SampleScene` | El **Bosque**: mapa, ingredientes, tienda (entrada) y los tres duelos |
| 2 | `Tienda` | La bruja, su diálogo y los viajes a la mesa y al bosque |
| 3 | `Alquimia` | Mesa de alquimia |
| 4 | `Resultado` | Derrota o victoria final, con Reintentar y Menú |

### Estado de la partida y navegación

- **`GameSession` / `GameSessionData`:** la partida es una clase C# normal, sin `MonoBehaviour` ni `DontDestroyOnLoad`. Guarda la fase, el duelo actual, la vida, el inventario, las cargas y los desbloqueos. `GameSession` es estática (`Current`, `StartNew()`, `End()`) y se reinicia con `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`, porque el Domain Reload está desactivado.
- **`NavigationRule`:** es una función pura que decide si se puede viajar de una escena a otra. Solo se viaja en la fase de preparación y por las rutas permitidas. Las rutas de final (Bosque → Resultado y Resultado → Menú) solo valen con la partida terminada.
- **`SceneNavigator`:** aplica la regla y carga la escena.

Las escenas las construyen y conectan **herramientas de editor idempotentes** (`Tools/Miscellaneus/...`), que también tienen entrada para ejecución en batch. Las reglas del juego están en clases C# puras, y los `MonoBehaviour` son adaptadores finos que se comunican por eventos.

### Scripts principales

| Script | Responsabilidad |
|---|---|
| `GameSession`, `GameSessionData` | Partida actual y sus datos entre escenas |
| `NavigationRule`, `SceneNavigator` | Qué viajes están permitidos y la carga de escenas |
| `DuelSequenceController` | Máquina de estados de los duelos (preparación, combate, recompensa, pausa, derrota, victoria) |
| `DuelProgressionGate` | Desbloqueos (Savia tras el duelo 1, Doble tras el duelo 2) |
| `PotionFormula`, `PotionCraftingService` | Gramática de pociones y elaboración transaccional |
| `EquippedPotionCharges`, `ElementPotionSlot` | Cargas equipadas por elemento |
| `PotionThrowController`, `BombProjectile`, `FireExplosion` | Lanzamiento, vuelo e impacto de las bombas del jugador |
| `PotionCombatEffects`, `PotionEffectTimers` | Quemadura, protección, ralentización y curación |
| `PlayerController`, `PlayerMeleeAttack`, `RecoverableOnScreenStick` | Movimiento, golpe cercano y joystick táctil |
| `EnemyCombatState`, `EnemyAggression` | Modos del rival y agresividad |
| `EnemyMeleeTelegraph`, `EnemyMeleeStrike`, `EnemyChaseMovement` | Aviso, golpe y persecución del rival |
| `EnemyPotionCaster`, `EnemyThrowCycle`, `EnemyPotionDecision`, `EnemyDuelSettings` | Pociones del rival: decisión, fases y valores por duelo |
| `IngredientPickup` | Recogida de ingredientes y reaparición a los 30 s |
| `WitchDialogue`, `WitchDialogueUI`, `ShopIntro`, `TypewriterReveal` | Diálogo de la bruja según el progreso, entrada de la Tienda y máquina de escribir |
| `ResultScreenUI` | Pantalla de Resultado |
| `MusicPlayer`, `SoundEffects` | Música continua y efectos de sonido |

## Pruebas

Hay **1259 pruebas PlayMode**, en 73 archivos de `Assets/Tests/PlayMode`. Cubren:
- las reglas puras (fórmulas, progresión, navegación, decisión del rival, agresividad);
- los componentes;
- las escenas guardadas por las herramientas.

**Ejecutarlas:**
- En el Editor: *Window → General → Test Runner → PlayMode → Run All*.
- Por línea de comandos, con el Editor cerrado:

```
"C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe" -batchmode -projectPath "<ruta del proyecto>" -runTests -testPlatform PlayMode -testResults resultados.xml -logFile unity.log
```

**Las 70 que fallan en batch:** en modo batch fallan siempre las mismas **70**, todas de entrada táctil:
- 47 de `MovementTouchRegressionTests` (incluidas las 6 de la recuperación del joystick al pulsar otro botón);
- 23 de `PotionAimInputTests`.

Simulan dedos sobre la pantalla y necesitan una ventana de juego con foco, que en modo batch no existe. Por eso se validaron en el Test Runner del Editor, con la ventana con foco. No son fallos nuevos: en cada cambio se comprueba que fallan exactamente esas 70, comparadas por nombre, y que todas las demás pasan.

## Decisiones de diseño respecto al GDD

- **Persecución en Duelo cercano:** el GDD dejaba al rival quieto en el duelo cercano. En la prueba manual, un rival quieto se sentía como un fallo, así que ahora te persigue a velocidad normal. La persecución frenética lo acelera ×1,5.
- **Escarcha enemiga:** usa valores propios (mitad de velocidad durante 2,5 s), más fuertes que la bomba de Escarcha del jugador (75 %, 1,5 s), para que se note.
- **Tienda sin economía:** las «entregas» de la bruja (las bases y la runa Doble) son solo narrativas. La progresión real la decide `DuelProgressionGate`.
- **Derrota:** reinicia la partida completa, siempre con `GameSession.StartNew()`.
- **Sin guardado en disco** en esta versión.
- **Cooldowns del rival:** cuentan de un lanzamiento al siguiente. La Savia enemiga tiene una preparación de 0,8 s que un golpe del jugador interrumpe.

## Compilar el APK

1. Instala el módulo **Android Build Support** (con OpenJDK y Android SDK/NDK) para Unity 6000.3.27f1 desde Unity Hub.
2. Abre el proyecto y ve a *File → Build Profiles*. Elige **Android** y pulsa *Switch Platform*.
3. Comprueba que la lista de escenas tiene, en este orden, MainMenu, SampleScene, Tienda, Alquimia y Resultado.
4. Pulsa *Build* y elige la carpeta de salida. El `.apk` no se sube al repositorio, sino a GitHub Releases.
5. Para instalarlo en el móvil: activa la depuración USB y ejecuta `adb install Miscellaneus.apk`, o copia el archivo al teléfono.

## Créditos

- **Arte del jugador e ingredientes:** Geanfranco Madariaga (Aseprite).
- **Tiles del mapa y bruja:** [Kenney — Monochrome RPG](https://kenney.nl/assets/monochrome-rpg) (CC0).
- **Fondo de la Tienda:** generado con inteligencia artificial ([HERRAMIENTA]).
- **Música:** «005 By Your Side.» de Pedro Silva ([YouTube](https://www.youtube.com/watch?v=7GIWV__qx4M)).
- **Efectos de sonido:** hechos por el autor.

## Autor

**Geanfranco Madariaga**: TECSUP, Programación en Móviles, 2026.
