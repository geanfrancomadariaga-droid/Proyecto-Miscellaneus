using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Arte del jugador (T24, T25). Importa las 4 tiras de caminata de Aseprite (frente, espaldas,
/// derecha e izquierda; 4 fotogramas de 16x16 cada una) y pone en el Player de SampleScene el
/// fotograma 0 de frente y las 4 listas de PlayerWalkAnimation. Es idempotente:
/// solo reimporta si un ajuste cambia y conserva los ids de los sprites ya cortados.
/// No toca el collider, la escala ni el color del jugador.
/// </summary>
public static class PlayerArtSetupEditor
{
    private const string Operation = "Integrar arte del jugador";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ArtFolder = "Assets/Art/Custom/";
    // Hoja de cada lista de PlayerWalkAnimation (frente = abajo; Atras = de espaldas, arriba).
    private static readonly (string field, string sheet)[] Sheets =
    {
        ("front", "Jugador_Caminata"),
        ("up", "Jugador_Caminata_Atras"),
        ("right", "Jugador_Caminata_Derecha"),
        ("left", "Jugador_Caminata_Izquierda"),
    };
    private const int FrameSize = 16, FrameCount = 4;

    [MenuItem("Tools/Miscellaneus/Integrar arte del jugador")]
    public static void IntegratePlayerArt()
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
            ConfigurePlayer(scene, ConfigureAllSheets());
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Arte del jugador integrado. Revisa SampleScene y guárdala.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{Operation}: {e.Message}");
        }
    }

    /// <summary>Entrada para -executeMethod: importa, integra y guarda SampleScene. Lanza si falla.</summary>
    public static void IntegratePlayerArtInBatch()
    {
        var sheets = ConfigureAllSheets();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ConfigurePlayer(scene, sheets);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{Operation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{Operation}: {ScenePath} guardada.");
    }

    private static string FrameName(string sheet, int index) => $"{sheet}_{index}";

    // ---------- Ingredientes (T26): un sprite de 16x16 por elemento ----------

    private const string IngredientsOperation = "Integrar arte de ingredientes";
    // Escala de los puntos de recogida y tamano de su zona de recogida en el mundo (la de antes:
    // collider de 1 x 1 a escala 0,4).
    private const float PickupScale = .75f;
    private const float PickupColliderWorldSize = .4f;
    private static readonly (PotionEffect effect, string file)[] IngredientArt =
    {
        (PotionEffect.Fuego, "Baya_de_fuego"),
        (PotionEffect.Escarcha, "Baya_de_escarcha"),
        (PotionEffect.Savia, "Savia"),
    };

    [MenuItem("Tools/Miscellaneus/Integrar arte de ingredientes")]
    public static void IntegrateIngredientArt()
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
            ConfigurePickups(scene, ConfigureIngredientSprites());
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Arte de ingredientes integrado. Revisa SampleScene y guárdala.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{IngredientsOperation}: {e.Message}");
        }
    }

    /// <summary>Entrada para -executeMethod: importa, integra y guarda SampleScene. Lanza si falla.</summary>
    public static void IntegrateIngredientArtInBatch()
    {
        var sprites = ConfigureIngredientSprites();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ConfigurePickups(scene, sprites);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{IngredientsOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{IngredientsOperation}: {ScenePath} guardada.");
    }

    // Sprite Single, 16 PPU (1 unidad), Point, sin compresion, sin mipmaps, pivote centrado.
    private static Dictionary<PotionEffect, Sprite> ConfigureIngredientSprites()
    {
        var result = new Dictionary<PotionEffect, Sprite>();
        foreach (var (effect, file) in IngredientArt)
        {
            string path = ArtFolder + file + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
                throw new InvalidOperationException($"Falta {path}.");
            bool changed = false;
            void Set<T>(T current, T desired, Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, desired)) return;
                apply(desired);
                changed = true;
            }
            Set(importer.textureType, TextureImporterType.Sprite, v => importer.textureType = v);
            Set(importer.spriteImportMode, SpriteImportMode.Single, v => importer.spriteImportMode = v);
            Set(importer.spritePixelsPerUnit, (float)FrameSize, v => importer.spritePixelsPerUnit = v);
            Set(importer.filterMode, FilterMode.Point, v => importer.filterMode = v);
            Set(importer.textureCompression, TextureImporterCompression.Uncompressed, v => importer.textureCompression = v);
            Set(importer.mipmapEnabled, false, v => importer.mipmapEnabled = v);
            Set(importer.wrapMode, TextureWrapMode.Clamp, v => importer.wrapMode = v);
            Set(importer.alphaIsTransparency, true, v => importer.alphaIsTransparency = v);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Center)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);
                changed = true;
            }
            if (changed)
                importer.SaveAndReimport();
            result[effect] = AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
                throw new InvalidOperationException($"{path} no se importo como Sprite.");
        }
        return result;
    }

    // Los 9 puntos de recogida (Pickup_<elemento>_NN): el sprite de su elemento y color blanco
    // (sin tinte), escala 0,75 y collider con la misma zona en el mundo. No toca el trigger.
    // "Distribuir el bosque" crea las copias
    // _02 y _03 a partir de _01, asi que tambien heredan este sprite.
    private static void ConfigurePickups(Scene scene, Dictionary<PotionEffect, Sprite> sprites)
    {
        int count = 0;
        foreach (var go in scene.GetRootGameObjects().Where(g => g.name.StartsWith("Pickup_")))
        {
            if (!go.TryGetComponent(out IngredientPickup pickup))
                throw new InvalidOperationException($"Falta IngredientPickup en {go.name}.");
            if (!go.name.StartsWith($"Pickup_{pickup.Ingredient}_"))
                throw new InvalidOperationException($"{go.name} no coincide con su ingrediente {pickup.Ingredient}.");
            if (!go.TryGetComponent(out SpriteRenderer renderer))
                throw new InvalidOperationException($"Falta SpriteRenderer en {go.name}.");
            Undo.RecordObject(renderer, IngredientsOperation);
            renderer.sprite = sprites[pickup.Ingredient];
            renderer.color = Color.white;

            // Sprite mas grande (escala 0,75) con la MISMA zona de recogida en el mundo (0,4 x 0,4):
            // el collider local se reduce en la misma proporcion (0,4 / 0,75).
            if (!go.TryGetComponent(out BoxCollider2D box))
                throw new InvalidOperationException($"Falta BoxCollider2D en {go.name}.");
            Undo.RecordObject(go.transform, IngredientsOperation);
            go.transform.localScale = new Vector3(PickupScale, PickupScale, 1f);
            Undo.RecordObject(box, IngredientsOperation);
            box.size = Vector2.one * (PickupColliderWorldSize / PickupScale);
            box.offset = Vector2.zero;
            count++;
        }
        if (count != 9)
            throw new InvalidOperationException($"Se esperaban 9 puntos de recogida, encontrados {count}.");
    }

    // Las 4 hojas, con la lista de PlayerWalkAnimation a la que va cada una.
    private static Dictionary<string, Sprite[]> ConfigureAllSheets() =>
        Sheets.ToDictionary(s => s.field, s => ConfigureWalkSheet(s.sheet));

    // Sprite Multiple, cortado en 4 de 16x16, 16 PPU (1 fotograma = 1 unidad), Point, sin
    // compresion, sin mipmaps y pivote centrado: pixel art nitido y del mismo tamano que antes.
    private static Sprite[] ConfigureWalkSheet(string sheet)
    {
        string path = ArtFolder + sheet + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
            throw new InvalidOperationException($"Falta {path}.");

        bool changed = false;
        void Set<T>(T current, T desired, Action<T> apply)
        {
            if (EqualityComparer<T>.Default.Equals(current, desired)) return;
            apply(desired);
            changed = true;
        }
        Set(importer.textureType, TextureImporterType.Sprite, v => importer.textureType = v);
        Set(importer.spriteImportMode, SpriteImportMode.Multiple, v => importer.spriteImportMode = v);
        Set(importer.spritePixelsPerUnit, (float)FrameSize, v => importer.spritePixelsPerUnit = v);
        Set(importer.filterMode, FilterMode.Point, v => importer.filterMode = v);
        Set(importer.textureCompression, TextureImporterCompression.Uncompressed, v => importer.textureCompression = v);
        Set(importer.mipmapEnabled, false, v => importer.mipmapEnabled = v);
        Set(importer.wrapMode, TextureWrapMode.Clamp, v => importer.wrapMode = v);
        Set(importer.alphaIsTransparency, true, v => importer.alphaIsTransparency = v);
        if (changed)
            importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var current = provider.GetSpriteRects();
        var desired = Enumerable.Range(0, FrameCount).Select(i =>
        {
            var rect = new Rect(i * FrameSize, 0, FrameSize, FrameSize);
            // Conservar el id si ya existe ese corte: las referencias de la escena no se rompen.
            var existing = current.FirstOrDefault(c => c.name == FrameName(sheet, i) && c.rect == rect);
            return new SpriteRect
            {
                name = FrameName(sheet, i),
                rect = rect,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(.5f, .5f),
                spriteID = existing != null ? existing.spriteID : GUID.Generate()
            };
        }).ToArray();
        bool sliced = current.Length == desired.Length && desired.All(d => current.Any(c =>
            c.name == d.name && c.rect == d.rect && c.alignment == SpriteAlignment.Center &&
            c.spriteID == d.spriteID));
        if (!sliced)
        {
            provider.SetSpriteRects(desired);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                .SetNameFileIdPairs(desired.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        return Enumerable.Range(0, FrameCount).Select(i => sprites.TryGetValue(FrameName(sheet, i), out var s) ? s :
            throw new InvalidOperationException($"Falta el sprite {FrameName(sheet, i)} en {path}.")).ToArray();
    }

    // Solo cambia el sprite del Player y su animacion: pone las 4 listas (frente, arriba, derecha,
    // izquierda). Respeta la velocidad, el margen de direccion y el sprite de reposo opcional.
    private static void ConfigurePlayer(Scene scene, Dictionary<string, Sprite[]> sheets)
    {
        var players = scene.GetRootGameObjects().Where(go => go.name == "Player").ToArray();
        if (players.Length != 1)
            throw new InvalidOperationException($"Se esperaba un Player en {scene.name}, encontrados {players.Length}.");
        var player = players[0];
        // TryGetComponent evita el "falso null" del Editor, que el operador ?? no detecta.
        if (!player.TryGetComponent(out SpriteRenderer renderer))
            throw new InvalidOperationException("Falta SpriteRenderer en Player.");
        if (!player.TryGetComponent(out PlayerController controller))
            throw new InvalidOperationException("Falta PlayerController en Player.");

        Undo.RecordObject(renderer, Operation);
        // Al empezar el juego mira al frente.
        renderer.sprite = sheets["front"][0];

        var animation = player.TryGetComponent(out PlayerWalkAnimation existing)
            ? existing : Undo.AddComponent<PlayerWalkAnimation>(player);
        var data = new SerializedObject(animation);
        data.FindProperty("target").objectReferenceValue = renderer;
        data.FindProperty("controller").objectReferenceValue = controller;
        foreach (var pair in sheets)
        {
            var list = data.FindProperty(pair.Key) ??
                throw new InvalidOperationException($"No existe PlayerWalkAnimation.{pair.Key}.");
            list.arraySize = pair.Value.Length;
            for (int i = 0; i < pair.Value.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = pair.Value[i];
        }
        data.ApplyModifiedProperties();
    }
}
