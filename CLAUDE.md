# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Rules and status

**Read `AGENTS.md` for background, but it is partly outdated.** Where it conflicts with this file, **this file wins**, in particular the Git policy below. Never change Unity packages, `ProjectSettings/`, `Packages/`, `EditorBuildSettings.asset` or Android build settings without explicit approval.

The "Current verified status" section of `AGENTS.md` may be outdated and is **not** evidence of the project's current state, in either direction. The repository contains code for duels, alchemy and potion combat, but the existence of scripts, scenes or tests does not prove that a feature works. Determine the functional state by inspecting the code, the scenes and the available tests, and only describe something as tested when you have current evidence (a test run or manual check performed in this task, or results reported by the developer).

When reporting, always keep these categories separate, as `AGENTS.md` requires:
- **Implemented**: code exists for it.
- **Tested in Unity**: actually run in the Editor or by the Test Runner, with results seen.
- **Tested on Android**: actually run on a device.
- **Pending**
- **Errors or risks**

Do not state pass counts, test totals or verified features without current evidence.

## Communication and language

- Communicate with the developer in Spanish. The developer is a beginner student who must defend the C# in an academic presentation, so explain changes clearly.
- Do not translate existing C# identifiers, class, method, variable or namespace names, existing comments, log messages or UI text. Follow the conventions already present in the repository (for example, most type and member names are in English, while enum values such as `Fuego`/`Escarcha`/`Savia`, editor menu items and many messages are in Spanish). Give new identifiers and texts names consistent with the surrounding code.

## Environment

- Unity 6000.3.27f1 (installed at `C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe`), URP 2D, Input System 1.20, Unity Test Framework 1.6, uGUI (`UnityEngine.UI.Text`, not TextMeshPro).
- Single build scene: `Assets/Scenes/SampleScene.unity`. Input actions: `Assets/Settings/InputSystem_Actions.inputactions`.
- `.csproj`/`.slnx` files are Unity-generated and git-ignored; do not edit them.

## Tests

Test files are **PlayMode** tests in `Assets/Tests/PlayMode` (assembly `Miscellaneus.PlayModeTests`, Editor-only via `excludePlatforms`). `Assets/Tests/EditMode` contains only an asmdef, no tests. The existence of a test file says nothing about whether it currently passes.

Usual way: Unity Editor → Window → General → Test Runner → PlayMode.

Command line (only works when the project is **not** open in the Editor; ):

```
"C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe" -batchmode -projectPath "C:\Unity\Projects\Miscellaneus" -runTests -testPlatform PlayMode -testResults "<scratch>\results.xml" -logFile "<scratch>\unity.log"
```

Add `-testFilter <ClassName>` (or a full `Class.Method` name / regex) to run a single fixture or test. Results are NUnit XML. Never claim tests passed without running them and reading the results.

`PotionDuelIntegrationTests` uses `IPrebuildSetup` to open `SampleScene`, run the `Integrar efectos mágicos` editor menu, and save a temporary scene copy under `Assets/Tests/PlayMode/`, which it deletes afterwards. A leftover `IntegratedPotionTest*.unity` means a run was aborted.

## Architecture

This section describes how the code is structured, not whether each feature has been verified to work.

All gameplay code is in `Assets/Scripts` (assembly `Miscellaneus.Game`, global namespace). Components are wired via `[SerializeField]` references in the scene and communicate through C# events (`Health.Died`, `DuelSequenceController.Changed`, `PotionAimInput.AimFinished`, …), not singletons or `FindObjectOfType`. Components validate references in `OnEnable`, log a `Debug.LogError` and disable themselves when misconfigured, and carefully unsubscribe in `OnDisable` (many handle re-enable / "died while disabled" edge cases; preserve those).

Pure C# classes (no `MonoBehaviour`) contain the testable rules; MonoBehaviours are thin adapters:
- `PotionFormula`: immutable value object for the BASE → EFFECT → MODIFIER grammar (`PotionBase {Vial, Bomba}`, `PotionEffect {Fuego, Escarcha, Savia}`, `PotionModifier {Ninguno, Doble}`). The constructor enforces GDD rules (`Doble` only for Escarcha or Vial+Fuego) and throws on invalid combinations. Compare formulas by value (`==` is overloaded).
- `PotionCraftingService`: consumes one ingredient and adds one charge transactionally (it rolls back on failure). `PotionFormulaSelection` holds the UI's in-progress selection.
- `ElementPotionSlot`: one charge reserve per element, locked to a single formula while it has charges. `EquippedPotionCharges` (MonoBehaviour) owns three slots and the selected element.
- `DuelProgressionGate`: unlock rules. Savia unlocks after duel 1 and Doble after duel 2. Each preparation phase requires crafting the newly unlocked kind before fighting.
- `PotionEffectTimers` / `PotionEffectDuration`: timed status effects (Doble doubles the duration only). `PotionAimCalculator`: aim math.

**Game flow**: `DuelSequenceController` is the central state machine (`DuelPhase`: Menu → Preparation → Combat → Reward → … → Completed, plus Paused and Defeated). It owns exactly three rivals (`EnemyVictoryController`), activates one per duel, listens to `PlayerDefeatController.Defeated` and `PotionCraftingController.Crafted`, pauses via `Time.timeScale`, and raises `Changed`. UI (`DuelFlowUI`, `DefeatScreenUI`, `VictoryBannerUI`, `IngredientInventoryHUD`) and combat components react to `Changed`/`Phase`. Combat components gate actions on `sequence.Phase == DuelPhase.Combat`, but `sequence` is optional, so components still work in scenes without it, and tests rely on that.

**Combat**: `PlayerController` (Rigidbody2D movement, gravity 0, clones its `InputActionReference` action) is separate from input UI. `PotionAimInput` turns a UI drag gesture into aim events; `PotionThrowController` captures the selected Bomba formula, consumes a charge and spawns `BombProjectile` + `FireExplosion` (`Assets/Prefabs/FireBomb.prefab`). `PotionCombatEffects` applies effects to a `Health`. The player's launcher is used in duel 1, and rivals 2 and 3 carry their own launchers. Enemy AI is split into `EnemyChaseMovement`, `EnemyCombatState`, `EnemyMeleeTelegraph` and `EnemyMeleeStrike`. `RecoverableOnScreenStick` is a custom on-screen joystick intended to handle touch-loss on Android; `MovementTouchRegressionTests` targets it in the Editor, which is not the same as being tested on an Android device.

**Scene wiring is done by editor tooling**: `Assets/Editor/DuelSceneSetupEditor.cs` adds menu items `Tools/Miscellaneus/Integrar tres duelos` and `Tools/Miscellaneus/Integrar efectos mágicos`. They build and link UI/objects in `SampleScene` through `SerializedObject` with Undo, and are meant to be idempotent (tests run them twice). When adding a serialized reference that the scene needs, update this editor script instead of expecting manual Inspector wiring. Field names passed as strings must match the `[SerializeField]` names.

## Git policy (overrides AGENTS.md)

- Allowed without asking: `git status`, `git diff`, `git log`, staging **explicit file paths** and committing, once the task's tests pass.
- Never use `git add .`, `git add -A` or wildcards. Never stage these local files: `Assets/Resources.meta`, `Assets/Scripts/TouchInputDiagnostics.cs`(`.meta`), `ProjectSettings/SceneTemplateSettings.json`, `.claude/settings.local.json`.
- Ask before `git push`. Never: force push, reset --hard, clean, rebase, checkout/switch branches, or rewrite history.
- Do not delete, move or edit the four local files above.
- Commit messages in Spanish, conventional style (`feat(...)`, `fix(...)`, `test(...)`), one task per commit.

## Running Unity

- You may run PlayMode tests from the command line without asking, using `C:\Unity\TestResults\` as the scratch folder. If the Editor has the project open, the command fails: tell the developer to close it instead of retrying.
- Report real totals from the XML. Previous totals (e.g. "701") are historical.

## Progress (updated 03/12/2026)

Reported by the developer; re-verify before relying on it. Everything below is on `main` and `wip/sprint48-efectos-incompletos` (both at `addbe2b`).

- Done and verified: tasks T1–T16, camera (T12b), Alchemy table (T13, T14), forest map (M1 `88bd17e`, M2 `8356921`, M3 `f90dd0b`).
- Done and manually tested (Editor; items marked J6+ also on the Samsung J6+):
  - `Resultado` screen with defeat, victory and restart (T18 `55ffa4e`).
  - Witch dialogue in the Shop: stage-based hints, visual-novel layout, typewriter, intro sequence (T15 `867cfad`, T15b `ede84f7`, T15c `4eaa4b7`).
  - Background music (T20 `56d2ad0`) and sound effects (T23 `c31a940`; developer-made SFX in `Assets/Audio/SFX`).
  - Enemy AI per GDD 7.1/7.2: Fire, Frost (own slow 0.5 × 2.5 s, blue tint), Sap, aggression and frenzy; chase in DueloCercano as a deliberate deviation (T21a–c, `fcd0961`..`2153d03`).
  - Rounded forest border with a RuleTile (T22 `059be6f`).
  - Joystick recovery when pressing another button (`1d77662`, J6+).
  - Player walk animation in 4 directions and ingredient sprites, developer art (T24–T26 `769486e`, `b6dda98`, `2f60776`, `addbe2b`, J6+).
  - README and art inventory `docs/ARTE.md` (`826a92b`, `bd7ca3a`).
- Batch test reference: **70** known failures (47 `MovementTouchRegressionTests` + 23 `PotionAimInputTests`), listed by name in `C:\Unity\TestResults\baseline-failed.txt` (previous 64 in `baseline-failed-64.txt`). They need a focused window; run them in the Editor Test Runner.
- Pending: README placeholders (video link, AI tool, music title/author/license) and screenshots in `docs/capturas/`; APK in GitHub Releases; video. Still provisional art: rivals, shop door, rival marker and bombs (Unity `Square.png`).

## Current plan: multi-scene migration (decided 29/11/2026)

- Target scenes: `MainMenu`, `Bosque`, `Tienda`, `Alquimia`, `Resultado`. Pause stays an overlay. `SampleScene` stays playable until the final rename.
- Navigation: Bosque→Tienda (button inside a trigger zone), Tienda→Alquimia, Alquimia→Tienda, Tienda→Bosque. All three duels happen in the Bosque.
- State: `GameSessionData` (plain C# class holding data) + `static GameSession` (lifecycle: `Current`, `StartNew()`, `End()`, reset with `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`, needed because Domain Reload is disabled). No `MonoBehaviour`, no `DontDestroyOnLoad`, no references to scene objects. No disk saving in the MVP.
- Phase stored in the session; `DuelActive` is derived (`Combat` or `Paused`). Travel only when phase is `Preparation` and the (current scene, destination) pair is in the table, via one pure function `NavigationRule.Evaluate`. Starting a new game (`TryStartNewGame`) is a separate operation that does not require an existing session.
- Duels start by pressing an interaction button near the rival, never by entering an area. Player health is preserved across scenes. Return point: a hand-placed `Transform` next to the shop entrance, consumed once.
- Shop (decided 29/11/2026): not walkable. It is a static visual-novel-style screen: the witch with dialogue giving tips and help, plus the navigation buttons.
- Witch (decided 29/11/2026, GDD §2.2, §8, §9): hints adapt to progress (no ingredients → asks the player to gather; a rival pending → asks the player to defeat it; explains Savia and the Doble rune). Dialogue can be advanced or skipped.
- Witch deliveries (decided 29/11/2026): the Vial/Bomba bases at the start and the Doble rune after duel 2 are **narrative only**. She announces them in dialogue, but no rule changes; real progression stays in `DuelProgressionGate`.
- No economy or currency: "acquiring items" in the shop is resolved as those narrative deliveries.
- Defeat (decided 29/11/2026): the whole game restarts from scratch, always through `GameSession.StartNew()`. The `Resultado` scene shows two buttons: "Reintentar" calls `GameSession.StartNew()` and goes to the Bosque; "Menú" goes to MainMenu.
- Ingredient respawn (decided 30/11/2026): each pickup respawns after 30 s; timers live in the session and keep running while the player is in the Shop or Alchemy (GDD §3.1). To be implemented in the map task.
- Map layout (decided 30/11/2026): 54×30, start at the top, duel at the bottom, shop on the left edge, Fuego top-right, Escarcha top-left, Savia bottom-right (3 points each). Keep the area around the start (y 8–12, to the right of the start) free of obstacles: several tests place rivals there.
- Delivery date: 3/12/2026.
- Persecución en DueloCercano (desviación del GDD tras la prueba manual: un rival quieto se sentía como un fallo); el frenesí la acelera ×1,5.
- Open decisions (do not invent rules): initial charges, whether challenging a rival requires crafting first.
- Work in small tasks (max 45 min). Do not start a new task until the developer approves the previous one.
