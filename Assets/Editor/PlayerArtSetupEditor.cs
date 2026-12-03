using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Arte del jugador (T24). Importa la tira de caminata de Aseprite (4 fotogramas de 16x16) y
/// pone en el Player de SampleScene el fotograma 0 y PlayerWalkAnimation. Es idempotente:
/// solo reimporta si un ajuste cambia y conserva los ids de los sprites ya cortados.
/// No toca el collider, la escala ni el color del jugador.
/// </summary>
public static class PlayerArtSetupEditor
{
    private const string Operation = "Integrar arte del jugador";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string WalkPath = "Assets/Art/Custom/Jugador_Caminata.png";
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
            ConfigurePlayer(scene, ConfigureWalkSheet());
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
        var frames = ConfigureWalkSheet();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ConfigurePlayer(scene, frames);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{Operation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{Operation}: {ScenePath} guardada.");
    }

    private static string FrameName(int index) => $"Jugador_Caminata_{index}";

    // Sprite Multiple, cortado en 4 de 16x16, 16 PPU (1 fotograma = 1 unidad), Point, sin
    // compresion, sin mipmaps y pivote centrado: pixel art nitido y del mismo tamano que antes.
    private static Sprite[] ConfigureWalkSheet()
    {
        var importer = AssetImporter.GetAtPath(WalkPath) as TextureImporter ??
            throw new InvalidOperationException($"Falta {WalkPath}.");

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
            var existing = current.FirstOrDefault(c => c.name == FrameName(i) && c.rect == rect);
            return new SpriteRect
            {
                name = FrameName(i),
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

        var sprites = AssetDatabase.LoadAllAssetsAtPath(WalkPath).OfType<Sprite>().ToDictionary(s => s.name);
        return Enumerable.Range(0, FrameCount).Select(i => sprites.TryGetValue(FrameName(i), out var s) ? s :
            throw new InvalidOperationException($"Falta el sprite {FrameName(i)} en {WalkPath}.")).ToArray();
    }

    // Solo cambia el sprite del Player y su animacion. Las listas opcionales y el reposo
    // ajustados a mano se respetan.
    private static void ConfigurePlayer(Scene scene, Sprite[] frames)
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
        renderer.sprite = frames[0];

        var animation = player.TryGetComponent(out PlayerWalkAnimation existing)
            ? existing : Undo.AddComponent<PlayerWalkAnimation>(player);
        var data = new SerializedObject(animation);
        data.FindProperty("target").objectReferenceValue = renderer;
        data.FindProperty("controller").objectReferenceValue = controller;
        var front = data.FindProperty("front");
        front.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++)
            front.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        data.ApplyModifiedProperties();
    }
}
