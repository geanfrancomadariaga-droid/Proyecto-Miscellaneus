using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Conecta instancias de la escena mediante propiedades serializadas y una operación Undo.</summary>
public static class DuelSceneSetupEditor
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string Operation = "Integrar tres duelos";

    [MenuItem("Tools/Miscellaneus/Integrar efectos mágicos")]
    public static void IntegrateMagic()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        try
        {
            var player = Root(scene, "Player");
            var canvas = Root(scene, "Canvas");
            var sequence = Require<DuelSequenceController>(canvas);
            var combat = ReadRef<GameObject>(Require<DuelFlowUI>(canvas), "combatControls");
            var aim = Require<PotionAimInput>(Child(combat, "PotionAimControl"));
            var selector = Require<PotionSelectionButton>(Child(combat, "PotionSelectionButtonUI"));
            var charges = Require<EquippedPotionCharges>(player);
            var health = Require<Health>(player);
            CheckRef(selector, "charges", charges);
            CheckClick(Require<Button>(selector.gameObject), selector, nameof(selector.SelectNext));
            ConnectMagicLaunchers(scene, player, health, charges, sequence, aim);
            ConfigureVialControls(combat, selector, charges, sequence, aim);

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.SetCurrentGroupName("Integrar efectos mágicos");
            Undo.CollapseUndoOperations(group);
            Debug.Log("Efectos vinculados al jugador y a tres rivales. Revisa SampleScene antes de guardarla.", canvas);
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            Debug.LogError($"Integrar efectos mágicos: {e.Message}");
        }
    }

    private static void ConnectMagicLaunchers(Scene scene, GameObject player, Health health,
        EquippedPotionCharges charges, DuelSequenceController sequence, PotionAimInput aim)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FireBomb.prefab");
        if (prefab == null) throw new InvalidOperationException("Falta Assets/Prefabs/FireBomb.prefab.");
        var projectile = Require<BombProjectile>(prefab);
        Require<FireExplosion>(prefab);

        var rivals = new SerializedObject(sequence).FindProperty("rivals");
        if (rivals.arraySize != 3)
            throw new InvalidOperationException("Revisa los tres rivales de DuelSequenceController.");
        var launchers = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PotionThrowController>(true)).ToArray();
        if (launchers.Length != 3)
            throw new InvalidOperationException($"Se esperaban tres lanzadores, encontrados {launchers.Length}.");

        Link(Ensure<PotionCombatEffects>(player), "sequence", sequence);
        var assigned = new HashSet<EnemyVictoryController>();
        for (int i = 0; i < rivals.arraySize; i++)
        {
            var rival = rivals.GetArrayElementAtIndex(i).objectReferenceValue as EnemyVictoryController;
            if (rival == null || rival.gameObject.scene != scene || !assigned.Add(rival))
                throw new InvalidOperationException($"Revisa el rival {i + 1} de la secuencia.");
            var host = i == 0 ? player : rival.gameObject;
            var launcher = Require<PotionThrowController>(host);
            if (i == 0) CheckRef(sequence, "firstLauncher", launcher);
            Require<EnemyChaseMovement>(rival.gameObject);
            Link(Ensure<PotionCombatEffects>(rival.gameObject), "sequence", sequence);
            Link(launcher, "sequence", sequence);
            Link(launcher, "charges", charges);
            Link(launcher, "aimInput", aim);
            Link(launcher, "playerHealth", health);
            Link(launcher, "enemyHealth", Require<Health>(rival.gameObject));
            Link(launcher, "projectilePrefab", projectile);
        }
    }

    private static void ConfigureVialControls(GameObject combat, PotionSelectionButton selector,
        EquippedPotionCharges charges, DuelSequenceController sequence, PotionAimInput aim)
    {
        var vial = NewButton(combat, "Usar vial", "USAR VIAL", 0, 0, 1, 1);
        if (vial.onClick.GetPersistentEventCount() != 0)
            throw new InvalidOperationException("USAR VIAL recibe el clic en tiempo de juego. Revisa su lista On Click.");
        var aimRect = Require<RectTransform>(aim.gameObject);
        var vialRect = Require<RectTransform>(vial.gameObject);
        Undo.RecordObject(vialRect, "Colocar botón de vial");
        vialRect.anchorMin = aimRect.anchorMin;
        vialRect.anchorMax = aimRect.anchorMax;
        vialRect.pivot = aimRect.pivot;
        vialRect.sizeDelta = aimRect.sizeDelta;
        vialRect.anchoredPosition = aimRect.anchoredPosition;
        var selectorRect = Require<RectTransform>(selector.gameObject);
        Undo.RecordObject(selectorRect, "Mostrar la fórmula equipada");
        selectorRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 172f);
        var status = NewLabel(combat, "Estado de efectos", 20, .02f, .71f, .72f, .85f);
        var controls = Ensure<PotionCombatControls>(combat);
        Link(controls, "sequence", sequence);
        Link(controls, "charges", charges);
        Link(controls, "aimInput", aim);
        Link(controls, "useVial", vial);
        Link(controls, "status", status);
    }

    [MenuItem("Tools/Miscellaneus/Integrar tres duelos")]
    public static void Integrate()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryIntegrate(scene, out string error))
            Debug.Log("Tres duelos vinculados. Revisa SampleScene y guárdala antes de probar el reintento.");
        else
            Debug.LogError($"{Operation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, integra y guarda. Lanza si falla.</summary>
    public static void IntegrateInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrate(scene, out string error))
            throw new InvalidOperationException($"{Operation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{Operation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{Operation}: {ScenePath} guardada.");
    }

    private static bool TryIntegrate(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Operation);
        try
        {
            var player = Root(scene, "Player");
            var canvas = Root(scene, "Canvas");
            Require<Canvas>(canvas);
            var defeat = Require<PlayerDefeatController>(player);
            var crafting = Require<PotionCraftingController>(canvas);
            var sequence = Ensure<DuelSequenceController>(canvas);
            var first = Root(scene, "MeleeTestTarget");
            var rivals = new EnemyVictoryController[3];
            var launcher = Require<PotionThrowController>(player);
            CheckRef(launcher, "aimInput", Require<PotionAimInput>(Child(canvas, "PotionAimControl")));
            CheckRef(launcher, "playerHealth", Require<Health>(player));
            CheckRef(launcher, "charges", Require<EquippedPotionCharges>(player));
            CheckRef(launcher, "enemyHealth", Require<Health>(first));
            var projectile = ReadRef<BombProjectile>(launcher, "projectilePrefab");
            Require<FireExplosion>(projectile.gameObject);
            int[] hp = { 100, 120, 150 };
            for (int i = 0; i < rivals.Length; i++)
            {
                var enemy = i == 0 ? first : Variant(scene, first, i + 1);
                rivals[i] = ConnectEnemy(enemy, player, hp[i]);
                if (i > 0)
                {
                    // Cada copia usa el lanzador existente solo mientras su rival está activo.
                    var copy = Ensure<PotionThrowController>(enemy);
                    Link(copy, "aimInput", ReadRef<PotionAimInput>(launcher, "aimInput"));
                    Link(copy, "playerHealth", Require<Health>(player));
                    Link(copy, "charges", Require<EquippedPotionCharges>(player));
                    Link(copy, "projectilePrefab", projectile);
                    Link(copy, "enemyHealth", Require<Health>(enemy));
                    var data = new SerializedObject(copy);
                    data.FindProperty("flightDuration").floatValue =
                        new SerializedObject(launcher).FindProperty("flightDuration").floatValue;
                    data.ApplyModifiedProperties();
                }
                Active(enemy, false);
            }
            var serialized = new SerializedObject(sequence);
            var list = serialized.FindProperty("rivals");
            list.arraySize = rivals.Length;
            for (int i = 0; i < rivals.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = rivals[i];
            serialized.ApplyModifiedProperties();
            ConnectEnemyPotions(player, sequence, rivals);

            // El Bosque elabora sin UI (T16): la elaboracion visible esta en Alquimia.
            CheckRef(crafting, "inventory", Require<PlayerIngredientInventory>(player));
            CheckRef(crafting, "equipment", Require<EquippedPotionCharges>(player));
            CheckRef(defeat, "playerHealth", Require<Health>(player));
            CheckRef(defeat, "playerMovement", Require<PlayerController>(player));
            CheckRef(defeat, "playerBody", Require<Rigidbody2D>(player));
            CheckRef(defeat, "playerAttack", Require<PlayerMeleeAttack>(player));
            CheckRef(defeat, "potionAimInput", ReadRef<PotionAimInput>(launcher, "aimInput"));
            Link(sequence, "defeat", defeat);
            Link(sequence, "crafting", crafting);
            Link(sequence, "firstLauncher", launcher);
            Undo.RecordObject(launcher, Operation);
            launcher.enabled = false;
            Link(crafting, "sequence", sequence);
            for (int i = 0; i < 3; i++)
            {
                // Todos los puntos del ingrediente (Pickup_Fuego_01, _02...); Savia empieza oculta.
                var effect = (PotionEffect)i;
                var pickups = scene.GetRootGameObjects().Where(go => go.name.StartsWith($"Pickup_{effect}_"))
                    .OrderBy(go => go.name, StringComparer.Ordinal).Select(Require<IngredientPickup>).ToArray();
                if (pickups.Length == 0)
                    throw new InvalidOperationException($"Falta Pickup_{effect}_01.");
                foreach (var pickup in pickups)
                {
                    if (pickup.Ingredient != effect || !Require<Collider2D>(pickup.gameObject).isTrigger)
                        throw new InvalidOperationException($"Revisa ingrediente y trigger de {pickup.name}.");
                    var data = new SerializedObject(pickup);
                    data.FindProperty("renewable").boolValue = true;
                    data.ApplyModifiedProperties();
                    Active(pickup.gameObject, effect != PotionEffect.Savia);
                }
                if (effect == PotionEffect.Savia) LinkAll(sequence, "sapPickups", pickups);
            }
            ConfigureUI(canvas, player, sequence);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    private const string JoystickOperation = "Ajustar recuperación del joystick";

    // Valores de recuperacion del joystick (Tarea C): mas tolerantes para el J6+.
    private const float JoystickRecoverySeconds = .25f;
    private const float JoystickRecoveryRadiusPixels = 40f;
    private const float JoystickRecoveryRadiusCentimeters = .8f;

    [MenuItem("Tools/Miscellaneus/Ajustar recuperación del joystick")]
    public static void AdjustJoystickRecovery()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        try
        {
            ConfigureJoystickRecovery(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Recuperación del joystick ajustada. Revisa SampleScene y guárdala.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{JoystickOperation}: {e.Message}");
        }
    }

    /// <summary>Entrada para -executeMethod: ajusta el joystick y guarda SampleScene. Lanza si falla.</summary>
    public static void AdjustJoystickRecoveryInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ConfigureJoystickRecovery(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{JoystickOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{JoystickOperation}: {ScenePath} guardada.");
    }

    // Solo escribe los tres valores de recuperacion del unico joystick de la escena.
    private static void ConfigureJoystickRecovery(Scene scene)
    {
        var sticks = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<RecoverableOnScreenStick>(true)).ToArray();
        if (sticks.Length != 1)
            throw new InvalidOperationException($"Se esperaba un RecoverableOnScreenStick, encontrados {sticks.Length}.");
        var data = new SerializedObject(sticks[0]);
        data.FindProperty("recoverySeconds").floatValue = JoystickRecoverySeconds;
        data.FindProperty("recoveryRadiusPixels").floatValue = JoystickRecoveryRadiusPixels;
        data.FindProperty("recoveryRadiusCentimeters").floatValue = JoystickRecoveryRadiusCentimeters;
        data.ApplyModifiedProperties();
    }

    private const string PotionAIOperation = "Integrar IA de pociones";

    [MenuItem("Tools/Miscellaneus/Integrar IA de pociones")]
    public static void IntegrateEnemyPotions()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryIntegrateEnemyPotions(scene, out string error))
            Debug.Log("IA de pociones integrada en los tres rivales. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{PotionAIOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, integra y guarda. Lanza si falla.</summary>
    public static void IntegrateEnemyPotionsInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrateEnemyPotions(scene, out string error))
            throw new InvalidOperationException($"{PotionAIOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{PotionAIOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{PotionAIOperation}: {ScenePath} guardada.");
    }

    private static bool TryIntegrateEnemyPotions(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(PotionAIOperation);
        try
        {
            var player = Root(scene, "Player");
            var sequence = Require<DuelSequenceController>(Root(scene, "Canvas"));
            var list = new SerializedObject(sequence).FindProperty("rivals");
            if (list.arraySize != 3)
                throw new InvalidOperationException("Revisa los tres rivales de DuelSequenceController.");
            var rivals = new EnemyVictoryController[3];
            for (int i = 0; i < 3; i++)
                rivals[i] = list.GetArrayElementAtIndex(i).objectReferenceValue as EnemyVictoryController ??
                    throw new InvalidOperationException($"Revisa el rival {i + 1} de la secuencia.");
            ConnectEnemyPotions(player, sequence, rivals);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    // Cada rival lanza pociones con los valores de su duelo (EnemyDuelSettings.ForDuel).
    // El proyectil usa el sprite, el color y la escala de la bomba del jugador.
    private static void ConnectEnemyPotions(GameObject player, DuelSequenceController sequence,
        EnemyVictoryController[] rivals)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FireBomb.prefab") ??
            throw new InvalidOperationException("Falta Assets/Prefabs/FireBomb.prefab.");
        var bombSprite = Require<SpriteRenderer>(prefab);
        // Tinte azul claro del jugador mientras esta ralentizado.
        var tint = Ensure<SlowTint>(player);
        Link(tint, "target", Require<SpriteRenderer>(player));
        Link(tint, "effects", Require<PotionCombatEffects>(player));
        for (int i = 0; i < rivals.Length; i++)
        {
            var caster = Ensure<EnemyPotionCaster>(rivals[i].gameObject);
            Link(caster, "player", player.transform);
            Link(caster, "playerHealth", Require<Health>(player));
            Link(caster, "sequence", sequence);
            Link(caster, "projectileSprite", bombSprite.sprite);
            var data = new SerializedObject(caster);
            data.FindProperty("projectileColor").colorValue = bombSprite.color;
            data.FindProperty("projectileScale").floatValue = prefab.transform.localScale.x;
            WriteSettings(data.FindProperty("settings"), EnemyDuelSettings.ForDuel(i + 1));
            data.ApplyModifiedProperties();
        }
    }

    // Copia todos los campos publicos de los ajustes (float, int y bool) al componente.
    private static void WriteSettings(SerializedProperty target, EnemyDuelSettings values)
    {
        foreach (var field in typeof(EnemyDuelSettings).GetFields(
                     System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
        {
            var property = target.FindPropertyRelative(field.Name) ??
                throw new InvalidOperationException($"No existe EnemyDuelSettings.{field.Name}.");
            object value = field.GetValue(values);
            if (value is float f) property.floatValue = f;
            else if (value is int n) property.intValue = n;
            else if (value is bool b) property.boolValue = b;
            else throw new InvalidOperationException($"Tipo no soportado en EnemyDuelSettings.{field.Name}.");
        }
    }

    private static GameObject Variant(Scene scene, GameObject source, int duel)
    {
        string name = $"MeleeTestTarget_Duelo{duel}";
        var existing = Root(scene, name, false);
        if (existing != null) return existing;
        var clone = Object.Instantiate(source);
        clone.name = name;
        Undo.RegisterCreatedObjectUndo(clone, Operation);
        return clone;
    }

    private static EnemyVictoryController ConnectEnemy(GameObject enemy, GameObject player, int hp)
    {
        var body = Require<Rigidbody2D>(enemy);
        if (body.bodyType != RigidbodyType2D.Dynamic || body.gravityScale != 0f ||
            body.linearDamping != 8f || body.constraints != RigidbodyConstraints2D.FreezeRotation ||
            !body.simulated || !Require<Collider2D>(enemy).enabled)
            throw new InvalidOperationException($"Revisa en {enemy.name} el collider y Rigidbody2D (Dynamic, gravedad 0, amortiguación 8, Freeze Rotation).");
        var health = Require<Health>(enemy);
        var data = new SerializedObject(health);
        data.FindProperty("maxHealth").intValue = hp;
        data.ApplyModifiedProperties();
        var combat = Require<EnemyCombatState>(enemy);
        var telegraph = Require<EnemyMeleeTelegraph>(enemy);
        var strike = Require<EnemyMeleeStrike>(enemy);
        var victory = Require<EnemyVictoryController>(enemy);
        Link(combat, "playerAttack", Require<PlayerMeleeAttack>(player));
        Link(telegraph, "player", player.transform);
        Link(strike, "playerHealth", Require<Health>(player));
        Link(Require<EnemyChaseMovement>(enemy), "player", player.transform);
        Link(victory, "enemyHealth", health);
        Link(victory, "enemyCombatState", combat);
        Link(victory, "enemyTelegraph", telegraph);
        Link(victory, "enemyStrike", strike);
        return victory;
    }

    private const string RivalOperation = "Integrar reto al rival";

    [MenuItem("Tools/Miscellaneus/Integrar reto al rival")]
    public static void IntegrateRivalChallenge()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryIntegrateRivalChallenge(scene, out string error))
            Debug.Log("Reto al rival integrado en el Bosque. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{RivalOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, integra y guarda. Lanza si falla.</summary>
    public static void IntegrateRivalChallengeInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrateRivalChallenge(scene, out string error))
            throw new InvalidOperationException($"{RivalOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{RivalOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{RivalOperation}: {ScenePath} guardada.");
    }

    // Idempotente: reutiliza los objetos por nombre y solo escribe sus valores.
    // Lee al rival 1 (posición y aspecto) sin modificar ningún rival.
    private static bool TryIntegrateRivalChallenge(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(RivalOperation);
        try
        {
            var canvas = Root(scene, "Canvas");
            var sequence = Require<DuelSequenceController>(canvas);
            var rivals = new SerializedObject(sequence).FindProperty("rivals");
            if (rivals.arraySize != 3)
                throw new InvalidOperationException("Revisa los tres rivales de DuelSequenceController.");
            var first = rivals.GetArrayElementAtIndex(0).objectReferenceValue as EnemyVictoryController;
            if (first == null || first.gameObject.scene != scene)
                throw new InvalidOperationException("Revisa el rival 1 de la secuencia.");
            var rivalSprite = Require<SpriteRenderer>(first.gameObject);

            // Lugar del duelo: zona compartida en el sitio de los rivales. La posición del
            // rival 1 solo se usa al crearlo; después se respeta la que tenga en el Editor.
            var place = Root(scene, "Lugar del duelo", false) ??
                CreateWorldRoot(scene, "Lugar del duelo", first.transform.position, RivalOperation);
            var area = Ensure<BoxCollider2D>(place);
            Undo.RecordObject(area, RivalOperation);
            area.isTrigger = true;
            // La zona de RETAR queda 2,5 por encima del rival: al empezar el duelo, el jugador
            // (1 x 1) y el rival (0,6 x 0,6) no se solapan.
            area.offset = new Vector2(0f, 2.5f);
            area.size = new Vector2(2f, 1.2f);
            var zone = Ensure<PlayerProximityZone>(place);

            var points = new RivalInteractionPoint[3];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = Ensure<RivalInteractionPoint>(WorldNode(place, $"Reto duelo {i + 1}"));
                Link(points[i], "zone", zone);
                Link(points[i], "sequence", sequence);
                var data = new SerializedObject(points[i]);
                data.FindProperty("duel").intValue = i + 1;
                data.ApplyModifiedProperties();
            }

            // Marca única: mismo sprite, color y escala que el rival, sin colores nuevos.
            var markerObject = WorldNode(place, "Marca del rival");
            Undo.RecordObject(markerObject.transform, RivalOperation);
            markerObject.transform.localScale = first.transform.lossyScale;
            var markerSprite = Ensure<SpriteRenderer>(markerObject);
            Undo.RecordObject(markerSprite, RivalOperation);
            markerSprite.sprite = rivalSprite.sprite;
            markerSprite.color = rivalSprite.color;
            markerSprite.sharedMaterial = rivalSprite.sharedMaterial;
            markerSprite.sortingLayerID = rivalSprite.sortingLayerID;
            markerSprite.sortingOrder = rivalSprite.sortingOrder;
            Link(Ensure<RivalMarker>(markerObject), "sequence", sequence);

            // Botón contextual: centro inferior, libre del joystick y del área de puntería.
            var prompt = Rect(canvas, "Interacción contextual");
            Layout(prompt, 0, 0, 1, 1);
            var promptUI = Ensure<InteractionPromptUI>(prompt);
            var button = NewButton(prompt, "Botón de interacción", "RETAR AL RIVAL 1/3",
                .385f, .157f, .615f, .306f);
            // Los tres retos van primero; se conservan los demás puntos (por ejemplo, la Tienda).
            var list = new SerializedObject(promptUI);
            var entries = list.FindProperty("points");
            var others = new List<Object>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i).objectReferenceValue;
                if (entry != null && Array.IndexOf(points, entry as RivalInteractionPoint) < 0)
                    others.Add(entry);
            }
            entries.arraySize = points.Length + others.Count;
            for (int i = 0; i < points.Length; i++)
                entries.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            for (int i = 0; i < others.Count; i++)
                entries.GetArrayElementAtIndex(points.Length + i).objectReferenceValue = others[i];
            list.ApplyModifiedProperties();
            Link(promptUI, "button", button);
            Link(promptUI, "label", button.GetComponentInChildren<Text>(true));
            Active(button.gameObject, false);
            // Justo debajo del modal: el modal y el panel de derrota quedan por encima.
            var modal = Child(canvas, "Pantalla de partida");
            int current = prompt.transform.GetSiblingIndex(), modalIndex = modal.transform.GetSiblingIndex();
            int target = current < modalIndex ? modalIndex - 1 : modalIndex;
            if (current != target) Undo.SetSiblingIndex(prompt.transform, target, RivalOperation);

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    private const string ShopOperation = "Integrar entrada a la tienda";

    [MenuItem("Tools/Miscellaneus/Integrar entrada a la tienda")]
    public static void IntegrateShopEntrance()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryIntegrateShopEntrance(scene, out string error))
            Debug.Log("Entrada a la Tienda integrada en el Bosque. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{ShopOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, integra y guarda. Lanza si falla.</summary>
    public static void IntegrateShopEntranceInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrateShopEntrance(scene, out string error))
            throw new InvalidOperationException($"{ShopOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{ShopOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{ShopOperation}: {ScenePath} guardada.");
    }

    // Idempotente. "Entrada a la tienda" y "Retorno de la tienda" solo reciben su posición al
    // crearse, para poder moverlos en el Editor. No mueve rivales, ingredientes ni al jugador.
    private static bool TryIntegrateShopEntrance(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(ShopOperation);
        try
        {
            var canvas = Root(scene, "Canvas");
            var sequence = Require<DuelSequenceController>(canvas);
            var player = Root(scene, "Player");
            var body = Require<Rigidbody2D>(player);
            Require<Health>(player);
            var promptObject = canvas.transform.Find("Interacción contextual");
            if (promptObject == null)
                throw new InvalidOperationException("Falta el botón contextual. Ejecuta antes Integrar reto al rival.");
            var promptUI = Require<InteractionPromptUI>(promptObject.gameObject);
            var rivals = new SerializedObject(sequence).FindProperty("rivals");
            var first = rivals.arraySize == 3
                ? rivals.GetArrayElementAtIndex(0).objectReferenceValue as EnemyVictoryController : null;
            if (first == null)
                throw new InvalidOperationException("Revisa los tres rivales de DuelSequenceController.");
            var rivalSprite = Require<SpriteRenderer>(first.gameObject);

            // Un único SceneNavigator en la escena.
            var navigator = Ensure<SceneNavigator>(Root(scene, "Navegador", false) ??
                CreateWorldRoot(scene, "Navegador", Vector3.zero, ShopOperation));
            int navigators = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<SceneNavigator>(true).Length);
            if (navigators != 1)
                throw new InvalidOperationException($"SampleScene debe tener un único SceneNavigator; tiene {navigators}.");

            var entrance = Root(scene, "Entrada a la tienda", false) ??
                CreateWorldRoot(scene, "Entrada a la tienda", new Vector3(5.5f, 1.5f, 0f), ShopOperation);
            var area = Ensure<BoxCollider2D>(entrance);
            Undo.RecordObject(area, ShopOperation);
            area.isTrigger = true;
            area.offset = Vector2.zero;
            area.size = new Vector2(2f, 2f);
            var zone = Ensure<PlayerProximityZone>(entrance);

            // Puerta: sprite y gris del rival, más alta; sin colores nuevos.
            var door = WorldNode(entrance, "Marca de la tienda");
            Undo.RecordObject(door.transform, ShopOperation);
            door.transform.localScale = new Vector3(.8f, 1.4f, 1f);
            var doorSprite = Ensure<SpriteRenderer>(door);
            Undo.RecordObject(doorSprite, ShopOperation);
            doorSprite.sprite = rivalSprite.sprite;
            doorSprite.color = rivalSprite.color;
            doorSprite.sharedMaterial = rivalSprite.sharedMaterial;
            doorSprite.sortingLayerID = rivalSprite.sortingLayerID;
            doorSprite.sortingOrder = rivalSprite.sortingOrder;

            // Fuera de la zona (borde izquierdo en x = -1 local): el jugador de 1x1 ocupa -2.5..-1.5.
            var back = WorldNode(entrance, "Retorno de la tienda", keepPosition: true,
                initialLocal: new Vector3(-2f, 0f, 0f));

            var point = Ensure<ShopEntrancePoint>(entrance);
            Link(point, "zone", zone);
            Link(point, "sequence", sequence);
            Link(point, "navigator", navigator);
            Link(point, "returnPoint", back.transform);
            Link(point, "marker", doorSprite);

            var arrival = Ensure<BosqueEntryPoint>(Root(scene, "Llegada al Bosque", false) ??
                CreateWorldRoot(scene, "Llegada al Bosque", Vector3.zero, ShopOperation));
            Link(arrival, "player", body);
            Ensure<PlayerHealthSessionSync>(player);

            // Con partida, CONTINUAR (derrota y juego completado) viaja a Resultado con este navegador.
            Link(Require<DuelFlowUI>(canvas), "navigator", navigator);
            Link(Require<DefeatScreenUI>(Child(canvas, "DefeatScreenController")), "navigator", navigator);

            // Se añade al final de la lista del botón contextual, sin quitar los retos.
            var list = new SerializedObject(promptUI);
            var entries = list.FindProperty("points");
            bool listed = false;
            for (int i = 0; i < entries.arraySize; i++)
                listed |= entries.GetArrayElementAtIndex(i).objectReferenceValue == point;
            if (!listed)
            {
                entries.arraySize++;
                entries.GetArrayElementAtIndex(entries.arraySize - 1).objectReferenceValue = point;
                list.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    private const string CameraOperation = "Integrar cámara que sigue";

    [MenuItem("Tools/Miscellaneus/Integrar cámara que sigue")]
    public static void IntegrateCameraFollow()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryIntegrateCameraFollow(scene, out string error))
            Debug.Log("Cámara que sigue integrada en el Bosque. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{CameraOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, integra y guarda. Lanza si falla.</summary>
    public static void IntegrateCameraFollowInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrateCameraFollow(scene, out string error))
            throw new InvalidOperationException($"{CameraOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{CameraOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{CameraOperation}: {ScenePath} guardada.");
    }

    // Idempotente. "Límites del mapa" solo recibe posición y tamaño al crearse (el tamaño es el
    // valor por defecto de MapBounds2D, 24 x 14), para poder ajustarlo en el Editor.
    // No mueve la cámara, ni rivales, ingredientes o al jugador.
    private static bool TryIntegrateCameraFollow(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(CameraOperation);
        try
        {
            var cameraObject = Root(scene, "Main Camera");
            // TryGetComponent evita el "falso null" del Editor.
            if (!cameraObject.TryGetComponent(out Camera view))
                throw new InvalidOperationException("Falta Camera en Main Camera.");
            if (!view.orthographic)
                throw new InvalidOperationException("La cámara de SampleScene debe ser ortográfica.");
            var player = Root(scene, "Player");

            var limits = Root(scene, "Límites del mapa", false) ??
                CreateWorldRoot(scene, "Límites del mapa", Vector3.zero, CameraOperation);
            var mapBounds = Ensure<MapBounds2D>(limits);

            // smoothTime no se escribe: conserva el ajuste del Inspector.
            var follow = Ensure<CameraFollow2D>(cameraObject);
            Link(follow, "target", player.transform);
            Link(follow, "bounds", mapBounds);

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    private const string RetireOperation = "Retirar mesa de la bruja";

    [MenuItem("Tools/Miscellaneus/Retirar mesa de la bruja")]
    public static void RetireWitchTable()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryRetireWitchTable(scene, out string error))
            Debug.Log("Mesa de la bruja retirada del Bosque y pausa con II. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{RetireOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, retira y guarda. Lanza si falla.</summary>
    public static void RetireWitchTableInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryRetireWitchTable(scene, out string error))
            throw new InvalidOperationException($"{RetireOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{RetireOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{RetireOperation}: {ScenePath} guardada.");
    }

    // Idempotente (T16): se elabora en Alquimia y el duelo empieza con RETAR AL RIVAL.
    // Primero se limpian las referencias y después se borran los objetos, para no dejar
    // referencias rotas. No toca rivales, ingredientes, jugador, cámara, retos ni la Tienda.
    private static bool TryRetireWitchTable(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(RetireOperation);
        try
        {
            var canvas = Root(scene, "Canvas");
            var ui = Require<DuelFlowUI>(canvas);
            var crafting = Require<PotionCraftingController>(canvas);
            var bar = ReadRef<GameObject>(ui, "fieldBar");

            Link(ui, "pauseButton", PauseButton(bar));
            // El Bosque mantiene el controlador sin UI: sus textos estaban en la mesa.
            Link(crafting, "resultText", null);
            Link(crafting, "selectionText", null);

            foreach (string name in new[] { "Mesa de la bruja", "Acción de campo" })
            {
                var retired = Unique(canvas.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == name).Select(t => t.gameObject).ToArray(), name, false);
                if (retired != null)
                    Undo.DestroyObjectImmediate(retired);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            return true;
        }
        catch (Exception e)
        {
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            error = e.Message;
            return false;
        }
    }

    // Objeto raíz colocable: su posición solo se fija al crearlo.
    private static GameObject CreateWorldRoot(Scene scene, string name, Vector3 position, string operation)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        Undo.RegisterCreatedObjectUndo(go, operation);
        return go;
    }

    // Hijo de mundo (Transform normal, no RectTransform), reutilizado por nombre.
    // Sin posición propia se recoloca en el origen de su padre en cada ejecución; un hijo
    // colocable (keepPosition) solo recibe initialLocal al crearse.
    private static GameObject WorldNode(GameObject parent, string name,
        bool keepPosition = false, Vector3 initialLocal = default)
    {
        var existing = parent.transform.Find(name);
        var go = existing != null ? existing.gameObject : null;
        bool created = go == null;
        if (created)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, RivalOperation);
            Undo.SetTransformParent(go.transform, parent.transform, false, RivalOperation);
        }
        if (created || !keepPosition)
        {
            Undo.RecordObject(go.transform, RivalOperation);
            go.transform.localPosition = created ? initialLocal : Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
        }
        return go;
    }

    private static void ConfigureUI(GameObject canvas, GameObject player, DuelSequenceController sequence)
    {
        var ui = Ensure<DuelFlowUI>(canvas);
        var attack = Require<PlayerMeleeAttack>(player);
        var defeatUI = Require<DefeatScreenUI>(Child(canvas, "DefeatScreenController"));
        var defeatPanel = ReadRef<GameObject>(defeatUI, "defeatPanel");
        var retry = ReadRef<Button>(defeatUI, "retryButton");
        if (!retry.transform.IsChildOf(defeatPanel.transform) || defeatPanel.transform.parent != canvas.transform)
            throw new InvalidOperationException("Revisa la jerarquía de DefeatPanel y RetryButton.");
        var retryCaption = retry.GetComponentInChildren<Text>(true);
        if (retryCaption == null) throw new InvalidOperationException("Falta el texto de RetryButton.");
        Undo.RecordObject(retryCaption, Operation);
        retryCaption.text = "REINTENTAR PARTIDA";
        CheckRef(defeatUI, "defeatController", Require<PlayerDefeatController>(player));
        var banner = Require<VictoryBannerUI>(Child(canvas, "VictoryUIController"));
        Undo.RecordObject(banner, Operation);
        banner.enabled = false;
        Active(ReadRef<GameObject>(banner, "victoryBanner"), false);

        var move = Group(canvas, "Movimiento táctil");
        var combat = Group(canvas, "Controles de combate");
        foreach (string name in new[] { "Joystick", "JoystickRecoveryTest" }) Move(Child(canvas, name), move);
        foreach (string name in new[] { "MeleeButtonX", "PotionAimControl", "PotionSelectionButtonUI" })
            Move(Child(canvas, name), combat);
        var bar = Group(canvas, "Cabecera de duelo");
        // El HUD de campo deja libres los controles táctiles inferiores.
        Layout(bar, 0, .85f, 1, 1);
        Background(bar, .88f);
        var status = Require<Text>(Child(canvas, "TargetHealth"));
        Move(status.gameObject, bar);
        StyleText(status, 20);
        Layout(status.gameObject, .02f, .05f, .76f, .95f);
        Link(attack, "testTarget", null);
        Link(attack, "targetHealthLabel", null);
        // La mesa de la bruja y "Acción de campo" se retiraron en T16: se elabora en Alquimia.
        var pause = PauseButton(bar);

        var inventoryRow = Group(canvas, "Ingredientes recogidos");
        Layout(inventoryRow, .04f, .71f, .96f, .80f);
        Background(inventoryRow, .85f);
        inventoryRow.GetComponent<Image>().raycastTarget = false;
        string[] stocks = { "TextIngredienteFuego", "TextIngredienteEscarcha", "TextIngredienteSavia" };
        string[] fields = { "fireText", "frostText", "sapText" };
        var inventoryHUD = Require<IngredientInventoryHUD>(canvas);
        CheckRef(inventoryHUD, "inventory", Require<PlayerIngredientInventory>(player));
        for (int i = 0; i < stocks.Length; i++)
        {
            CheckRef(inventoryHUD, fields[i], Require<Text>(Child(canvas, stocks[i])));
            PlaceText(canvas, inventoryRow, stocks[i], i / 3f, 0f, (i + 1) / 3f, 1f);
        }

        var modal = Group(canvas, "Pantalla de partida");
        Background(modal, .96f);
        var message = NewLabel(modal, "Mensaje", 36, .07f, .48f, .93f, .79f);
        var action = NewButton(modal, "Acción de partida", "INICIAR PARTIDA", .28f, .23f, .72f, .39f);
        Link(ui, "sequence", sequence);
        Link(ui, "movement", Require<PlayerController>(player));
        Link(ui, "attack", attack);
        Link(ui, "movementControls", move);
        Link(ui, "combatControls", combat);
        Link(ui, "fieldBar", bar);
        Link(ui, "inventoryRow", Require<RectTransform>(inventoryRow));
        Link(ui, "modal", modal);
        Link(ui, "fieldText", status);
        Link(ui, "modalText", message);
        Link(ui, "pauseButton", pause);
        Link(ui, "modalAction", action);
        Active(move, false);
        Active(combat, false);
        Active(bar, false);
        Active(inventoryRow, false);
        Active(modal, true);
        Active(defeatPanel, false);
        Undo.SetSiblingIndex(defeatPanel.transform, canvas.transform.childCount - 1, Operation);
        Undo.RecordObject(message, Operation);
        message.text = "Proyecto Miscellaneus\nTres duelos con el mago hongo";
    }

    private static GameObject Root(Scene scene, string name, bool required = true) =>
        Unique(scene.GetRootGameObjects().Where(go => go.name == name).ToArray(), name, required);

    private static GameObject Child(GameObject parent, string name) =>
        Unique(parent.GetComponentsInChildren<Transform>(true).Where(t => t.name == name)
            .Select(t => t.gameObject).ToArray(), name, true);

    private static GameObject Unique(GameObject[] matches, string name, bool required)
    {
        if (matches.Length == 0 && !required) return null;
        if (matches.Length != 1)
            throw new InvalidOperationException($"Se esperaba un objeto '{name}', encontrados {matches.Length}.");
        return matches[0];
    }

    private static T Require<T>(GameObject go) where T : Component =>
        go.GetComponent<T>() ?? throw new InvalidOperationException($"Falta {typeof(T).Name} en {go.name}.");

    // TryGetComponent evita el "falso null" del Editor, que el operador ?? no detecta.
    private static T Ensure<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T existing) ? existing : Undo.AddComponent<T>(go);

    private static T ReadRef<T>(Object owner, string field) where T : Object =>
        new SerializedObject(owner).FindProperty(field)?.objectReferenceValue as T ??
        throw new InvalidOperationException($"Falta {owner.name}.{field}.");

    private static void CheckRef(Object owner, string field, Object expected)
    {
        if (ReadRef<Object>(owner, field) != expected)
            throw new InvalidOperationException($"Revisa {owner.name}.{field}. Se esperaba {expected.name}.");
    }

    private static void Link(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner);
        var property = data.FindProperty(field) ??
            throw new InvalidOperationException($"No existe {owner.GetType().Name}.{field}.");
        property.objectReferenceValue = value;
        data.ApplyModifiedProperties();
    }

    private static void LinkAll(Object owner, string field, Object[] values)
    {
        var data = new SerializedObject(owner);
        var property = data.FindProperty(field) ??
            throw new InvalidOperationException($"No existe {owner.GetType().Name}.{field}.");
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        data.ApplyModifiedProperties();
    }

    private static void Active(GameObject go, bool active)
    {
        if (go.activeSelf == active) return;
        Undo.RecordObject(go, Operation);
        go.SetActive(active);
    }

    private static GameObject Rect(GameObject parent, string name)
    {
        var existing = parent.transform.Find(name);
        if (existing != null) return existing.gameObject;
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.layer;
        Undo.RegisterCreatedObjectUndo(go, Operation);
        Undo.SetTransformParent(go.transform, parent.transform, false, Operation);
        return go;
    }

    private static GameObject Group(GameObject parent, string name)
    {
        var go = Rect(parent, name);
        Layout(go, 0, 0, 1, 1);
        return go;
    }

    private static void Move(GameObject go, GameObject parent)
    {
        if (go.transform.parent != parent.transform)
            Undo.SetTransformParent(go.transform, parent.transform, false, Operation);
    }

    private static void Layout(GameObject go, float left, float bottom, float right, float top)
    {
        var rect = Require<RectTransform>(go);
        Undo.RecordObject(rect, Operation);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Background(GameObject go, float alpha)
    {
        var image = Ensure<Image>(go);
        Undo.RecordObject(image, Operation);
        image.color = new Color(.09f, .08f, .10f, alpha);
        image.raycastTarget = true;
    }

    private static void StyleText(Text label, int size)
    {
        Undo.RecordObject(label, Operation);
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private static Text NewLabel(GameObject parent, string name, int size,
        float left, float bottom, float right, float top)
    {
        var go = Rect(parent, name);
        Layout(go, left, bottom, right, top);
        var label = Ensure<Text>(go);
        StyleText(label, size);
        return label;
    }

    private static void PlaceText(GameObject canvas, GameObject parent, string name,
        float left, float bottom, float right, float top)
    {
        var go = Child(canvas, name);
        Move(go, parent);
        Layout(go, left, bottom, right, top);
        StyleText(Require<Text>(go), 20);
    }

    private static Button NewButton(GameObject parent, string name, string caption,
        float left, float bottom, float right, float top)
    {
        var go = Rect(parent, name);
        Layout(go, left, bottom, right, top);
        var image = Ensure<Image>(go);
        Undo.RecordObject(image, Operation);
        image.color = new Color(.30f, .28f, .32f);
        var button = Ensure<Button>(go);
        Undo.RecordObject(button, Operation);
        button.targetGraphic = image;
        var label = NewLabel(go, "Texto", 20, .02f, .02f, .98f, .98f);
        label.text = caption;
        return button;
    }

    // Botón II de pausa (T16): 60 x 60 en el borde derecho de la cabecera, sin arte nuevo.
    // No tiene On Click persistente: DuelFlowUI lo muestra solo en combate y llama a Pause.
    private static Button PauseButton(GameObject bar)
    {
        var button = NewButton(bar, "Pausa", "II", 0, 0, 1, 1);
        var rect = Require<RectTransform>(button.gameObject);
        Undo.RecordObject(rect, Operation);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
        rect.pivot = new Vector2(1f, .5f);
        rect.sizeDelta = new Vector2(60f, 60f);
        rect.anchoredPosition = new Vector2(-12f, 0f);
        StyleText(button.GetComponentInChildren<Text>(true), 28);
        if (button.onClick.GetPersistentEventCount() != 0)
            throw new InvalidOperationException("Pausa recibe el clic en tiempo de juego. Revisa su lista On Click.");
        return button;
    }

    private static void CheckClick(Button button, Object target, string method)
    {
        var click = button.onClick;
        if (click.GetPersistentEventCount() != 1 || click.GetPersistentTarget(0) != target ||
            click.GetPersistentMethodName(0) != method ||
            click.GetPersistentListenerState(0) == UnityEngine.Events.UnityEventCallState.Off)
            throw new InvalidOperationException($"Revisa On Click de {button.name}: debe llamar una vez a {method}.");
    }
}
