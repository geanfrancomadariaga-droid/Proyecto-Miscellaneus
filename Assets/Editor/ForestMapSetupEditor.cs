using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Mapa del Bosque (SampleScene). Importa el tileset de Kenney, crea los Tiles propios y el Grid
/// "Mapa" con tres Tilemaps. Pinta el mapa base SOLO en los Tilemaps vacíos: si ya tienen tiles
/// (por ejemplo, repintados a mano), no los toca. Es idempotente.
/// </summary>
public static class ForestMapSetupEditor
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string TilesetPath = "Assets/Art/ThirdParty/Kenney_MonochromeRPG/tilemap_packed.png";
    private const string TilesFolder = "Assets/Art/Tiles";
    private const string MapOperation = "Integrar mapa del bosque";
    private const int TileSize = 16, Columns = 17, Rows = 8;

    // 1 celda = 1 unidad = el tamaño del jugador. Celdas x -27..26, y -15..14 (54 x 30).
    private static readonly RectInt MapCells = new RectInt(-27, -15, 54, 30);

    // Tiles por función. El sprite y la colisión solo se asignan al crear el Tile:
    // para cambiar el arte basta con cambiar el sprite del Tile.
    private static readonly (string name, int index, Tile.ColliderType collider)[] TileSpecs =
    {
        ("Suelo", 0, Tile.ColliderType.None),
        ("Camino", 22, Tile.ColliderType.None),
        ("Arbol", 13, Tile.ColliderType.Grid),
        ("Pino", 16, Tile.ColliderType.Grid),
        ("ArbolBorde", 28, Tile.ColliderType.Grid),
        ("Roca", 91, Tile.ColliderType.Grid),
    };

    [MenuItem("Tools/Miscellaneus/Integrar mapa del bosque")]
    public static void IntegrateForestMap()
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
            var tiles = ConfigureAssets();
            if (TryIntegrateMap(scene, tiles, out string error))
                Debug.Log("Mapa del bosque integrado. Revisa SampleScene y guárdala.");
            else
                Debug.LogError($"{MapOperation}: {error}");
        }
        catch (Exception e)
        {
            Debug.LogError($"{MapOperation}: {e.Message}");
        }
    }

    /// <summary>Entrada para -executeMethod: configura el arte, integra el mapa y guarda. Lanza si falla.</summary>
    public static void IntegrateForestMapInBatch()
    {
        var tiles = ConfigureAssets();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryIntegrateMap(scene, tiles, out string error))
            throw new InvalidOperationException($"{MapOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{MapOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{MapOperation}: {ScenePath} guardada.");
    }

    // ---------- Arte: importación del tileset y Tiles propios ----------

    private static Dictionary<string, Tile> ConfigureAssets()
    {
        ConfigureTileset();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(TilesetPath).OfType<Sprite>()
            .ToDictionary(sprite => sprite.name);
        if (!AssetDatabase.IsValidFolder(TilesFolder))
            AssetDatabase.CreateFolder("Assets/Art", "Tiles");

        var tiles = new Dictionary<string, Tile>();
        foreach (var (name, index, collider) in TileSpecs)
        {
            string path = $"{TilesFolder}/{name}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                if (!sprites.TryGetValue(SpriteName(index), out Sprite sprite))
                    throw new InvalidOperationException($"Falta el sprite {SpriteName(index)} en {TilesetPath}.");
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprite;
                tile.colliderType = collider;
                AssetDatabase.CreateAsset(tile, path);
            }
            tiles[name] = tile;
        }
        AssetDatabase.SaveAssets();
        return tiles;
    }

    private static string SpriteName(int index) => $"tilemap_packed_{index}";

    // Sprite Multiple a 16 PPU (un tile = una unidad), filtro Point y sin compresión: pixel art nítido.
    // Corta 17 x 8 tiles de 16 px solo si el corte actual no coincide, para no cambiar los ids
    // de los sprites a los que apuntan los Tiles.
    private static void ConfigureTileset()
    {
        var importer = AssetImporter.GetAtPath(TilesetPath) as TextureImporter;
        if (importer == null)
            throw new InvalidOperationException($"Falta {TilesetPath}.");

        bool changed = false;
        void Set<T>(T current, T desired, Action<T> apply)
        {
            if (EqualityComparer<T>.Default.Equals(current, desired)) return;
            apply(desired);
            changed = true;
        }
        Set(importer.textureType, TextureImporterType.Sprite, v => importer.textureType = v);
        Set(importer.spriteImportMode, SpriteImportMode.Multiple, v => importer.spriteImportMode = v);
        Set(importer.spritePixelsPerUnit, (float)TileSize, v => importer.spritePixelsPerUnit = v);
        Set(importer.filterMode, FilterMode.Point, v => importer.filterMode = v);
        Set(importer.textureCompression, TextureImporterCompression.Uncompressed, v => importer.textureCompression = v);
        Set(importer.mipmapEnabled, false, v => importer.mipmapEnabled = v);
        Set(importer.wrapMode, TextureWrapMode.Clamp, v => importer.wrapMode = v);
        Set(importer.alphaIsTransparency, true, v => importer.alphaIsTransparency = v);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (settings.spriteMeshType != SpriteMeshType.FullRect)
        {
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var desiredRects = Enumerable.Range(0, Columns * Rows).Select(index => new SpriteRect
        {
            name = SpriteName(index),
            // Unity mide y desde abajo; el índice cuenta filas desde arriba.
            rect = new Rect(index % Columns * TileSize, (Rows - 1 - index / Columns) * TileSize, TileSize, TileSize),
            alignment = SpriteAlignment.Center,
            pivot = new Vector2(.5f, .5f),
            spriteID = GUID.Generate()
        }).ToArray();
        var current = provider.GetSpriteRects();
        bool sliced = current.Length == desiredRects.Length &&
            desiredRects.All(d => current.Any(c => c.name == d.name && c.rect == d.rect));
        if (sliced)
            return;

        provider.SetSpriteRects(desiredRects);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
            .SetNameFileIdPairs(desiredRects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();
    }

    // ---------- Escena: Grid "Mapa" con Suelo, Obstáculos y Bordes ----------

    private static bool TryIntegrateMap(Scene scene, Dictionary<string, Tile> tiles, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(MapOperation);
        try
        {
            var limits = Root(scene, "Límites del mapa");
            if (limits == null || !limits.TryGetComponent(out MapBounds2D bounds))
                throw new InvalidOperationException("Faltan los límites del mapa. Ejecuta antes Integrar cámara que sigue.");

            var map = Root(scene, "Mapa");
            bool created = map == null;
            if (created)
            {
                map = new GameObject("Mapa");
                SceneManager.MoveGameObjectToScene(map, scene);
                Undo.RegisterCreatedObjectUndo(map, MapOperation);
            }
            var grid = Ensure<Grid>(map);
            Undo.RecordObject(grid, MapOperation);
            grid.cellSize = new Vector3(1f, 1f, 0f);

            // Los tiles se dibujan por debajo de los sprites (jugador y rivales 0, ingredientes 10).
            var ground = Layer(map, "Suelo", -20, solid: false);
            var obstacles = Layer(map, "Obstáculos", -10, solid: true);
            var borders = Layer(map, "Bordes", -10, solid: true);

            // Solo se pinta un Tilemap vacío: lo pintado a mano se respeta.
            if (ground.GetUsedTilesCount() == 0)
                Paint(ground, Cells(MapCells).Select(c => (c, IsPath(c) ? tiles["Camino"] : tiles["Suelo"])));
            if (borders.GetUsedTilesCount() == 0)
                Paint(borders, Cells(MapCells).Where(IsBorder).Select(c => (c, tiles["ArbolBorde"])));
            if (obstacles.GetUsedTilesCount() == 0)
                Paint(obstacles, Obstacles(tiles));

            // Los límites de la cámara se ajustan al mapa una sola vez: al crearlo.
            if (created)
            {
                Undo.RecordObject(limits.transform, MapOperation);
                limits.transform.position = Vector3.zero;
                var size = new SerializedObject(bounds);
                size.FindProperty("size").vector2Value = new Vector2(MapCells.width, MapCells.height);
                size.ApplyModifiedProperties();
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

    // Tilemap hijo de "Mapa". Los sólidos chocan como una sola forma por capa (Composite).
    private static Tilemap Layer(GameObject map, string name, int order, bool solid)
    {
        var existing = map.transform.Find(name);
        GameObject go;
        if (existing != null) go = existing.gameObject;
        else
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, MapOperation);
            Undo.SetTransformParent(go.transform, map.transform, false, MapOperation);
        }
        Undo.RecordObject(go.transform, MapOperation);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var tilemap = Ensure<Tilemap>(go);
        var renderer = Ensure<TilemapRenderer>(go);
        Undo.RecordObject(renderer, MapOperation);
        renderer.mode = TilemapRenderer.Mode.Chunk;
        renderer.sortingLayerID = 0;
        renderer.sortingOrder = order;
        if (!solid)
            return tilemap;

        var tileCollider = Ensure<TilemapCollider2D>(go);
        Undo.RecordObject(tileCollider, MapOperation);
        tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        var body = Ensure<Rigidbody2D>(go);
        Undo.RecordObject(body, MapOperation);
        body.bodyType = RigidbodyType2D.Static;
        var composite = Ensure<CompositeCollider2D>(go);
        Undo.RecordObject(composite, MapOperation);
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
        return tilemap;
    }

    private static void Paint(Tilemap tilemap, IEnumerable<(Vector3Int cell, Tile tile)> content)
    {
        var list = content.ToArray();
        Undo.RegisterCompleteObjectUndo(tilemap, MapOperation);
        tilemap.SetTiles(list.Select(p => p.cell).ToArray(), list.Select(p => (TileBase)p.tile).ToArray());
        tilemap.CompressBounds();
        if (tilemap.TryGetComponent(out TilemapCollider2D tileCollider))
            tileCollider.ProcessTilemapChanges();
        if (tilemap.TryGetComponent(out CompositeCollider2D composite))
            composite.GenerateGeometry();
    }

    // ---------- Diseño del mapa base (en celdas, rangos inclusivos) ----------
    // Zonas que se dejan libres: alrededor del inicio (y 8..11 desde x -6 hasta 22), la arena del
    // duelo (x -10..10, y -13..-3), el corredor de la puerta (y -2..2) y 2 celdas alrededor de cada
    // ingrediente. También se respeta la franja y -1..0 de la distribución anterior, que usan pruebas.

    private static RectInt R(int x0, int x1, int y0, int y1) => new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);

    private static IEnumerable<Vector3Int> Cells(RectInt rect)
    {
        for (int y = rect.yMin; y < rect.yMax; y++)
            for (int x = rect.xMin; x < rect.xMax; x++)
                yield return new Vector3Int(x, y, 0);
    }

    private static bool Inside(Vector3Int c, RectInt r) => c.x >= r.xMin && c.x < r.xMax && c.y >= r.yMin && c.y < r.yMax;

    // Camino de tierra (solo dibujo): del inicio al duelo y hasta la puerta de la tienda.
    private static readonly RectInt[] Paths = { R(-1, 0, -6, 11), R(-24, -2, -1, 0) };

    private static bool IsPath(Vector3Int c) => Paths.Any(r => Inside(c, r));

    // Masa de árboles de 2 celdas en el borde, con salientes.
    private static readonly RectInt[] BorderBulges =
    {
        R(-25, -23, 11, 12), R(23, 24, 10, 12), R(-25, -24, -13, -11), R(22, 24, -13, -12),
        R(-25, -25, 5, 8), R(24, 24, -6, -4), R(-12, -8, 12, 12),
    };

    private static bool IsBorder(Vector3Int c) =>
        c.x <= MapCells.xMin + 1 || c.x >= MapCells.xMax - 2 || c.y <= MapCells.yMin + 1 || c.y >= MapCells.yMax - 2 ||
        BorderBulges.Any(r => Inside(c, r));

    private static IEnumerable<(Vector3Int, Tile)> Obstacles(Dictionary<string, Tile> tiles)
    {
        RectInt[] groves = { R(5, 7, 4, 6), R(-9, -7, 3, 5), R(22, 23, -3, -2), R(-19, -17, -11, -9),
            R(11, 13, -4, -3), R(-16, -14, -6, -4) };
        Vector2Int[] pines = { new Vector2Int(-21, 10), new Vector2Int(23, 8), new Vector2Int(10, 5), new Vector2Int(-3, 5) };
        Vector2Int[] rocks = { new Vector2Int(16, 2), new Vector2Int(-11, -4), new Vector2Int(12, -11),
            new Vector2Int(13, -11), new Vector2Int(-13, -12), new Vector2Int(-20, 3) };
        foreach (var grove in groves)
            foreach (var cell in Cells(grove))
                yield return (cell, tiles["Arbol"]);
        foreach (var p in pines) yield return (new Vector3Int(p.x, p.y, 0), tiles["Pino"]);
        foreach (var p in rocks) yield return (new Vector3Int(p.x, p.y, 0), tiles["Roca"]);
    }

    // ---------- Distribución: inicio, tienda, duelo y zonas de ingredientes ----------

    private const string LayoutOperation = "Distribuir el bosque";
    private const float RespawnSeconds = 30f;                                     // CLAUDE.md, Ingredient respawn
    private static readonly Vector2 PlayerStart = new Vector2(0f, 10f);          // arriba
    private static readonly Vector2 DuelSpot = new Vector2(0f, -9f);             // abajo
    private static readonly Vector2 ShopEntrance = new Vector2(-23.5f, 0f);      // borde izquierdo
    private static readonly Vector2 ShopReturnLocal = new Vector2(2.5f, 0f);     // hacia dentro del mapa
    private static readonly (PotionEffect effect, Vector2[] points)[] Zones =
    {
        (PotionEffect.Fuego, new[] { new Vector2(14.5f, 5.5f), new Vector2(17.5f, 7.5f), new Vector2(19.5f, 4.5f) }),
        (PotionEffect.Escarcha, new[] { new Vector2(-14.5f, 8.5f), new Vector2(-17.5f, 6.5f), new Vector2(-12.5f, 5.5f) }),
        (PotionEffect.Savia, new[] { new Vector2(14.5f, -7.5f), new Vector2(17.5f, -9.5f), new Vector2(19.5f, -6.5f) }),
    };

    [MenuItem("Tools/Miscellaneus/Distribuir el bosque")]
    public static void DistributeForest()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath ||
            PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Abre SampleScene como escena activa, fuera de Play y del modo Prefab.");
            return;
        }
        if (TryDistribute(scene, out string error))
            Debug.Log("Bosque distribuido. Revisa SampleScene y guárdala.");
        else
            Debug.LogError($"{LayoutOperation}: {error}");
    }

    /// <summary>Entrada para -executeMethod: abre SampleScene, distribuye y guarda. Lanza si falla.</summary>
    public static void DistributeForestInBatch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!TryDistribute(scene, out string error))
            throw new InvalidOperationException($"{LayoutOperation}: {error}");
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException($"{LayoutOperation}: no se pudo guardar {ScenePath}.");
        Debug.Log($"{LayoutOperation}: {ScenePath} guardada.");
    }

    // Idempotente. La distribución es un cambio único de diseño: se aplica SOLO en la ejecución
    // que crea las zonas (cuando aún no existen los puntos _02). Entonces se colocan el jugador,
    // los rivales, el lugar del duelo, la entrada con su retorno y los puntos _01, y se crean
    // los puntos _02 y _03. Después no se mueve nada; solo se revisa el cableado (Savia, ids
    // y segundos de reaparición).
    private static bool TryDistribute(Scene scene, out string error)
    {
        error = null;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(LayoutOperation);
        try
        {
            var canvas = Required(scene, "Canvas");
            if (!canvas.TryGetComponent(out DuelSequenceController sequence))
                throw new InvalidOperationException("Falta DuelSequenceController en Canvas.");
            var rivals = new SerializedObject(sequence).FindProperty("rivals");
            if (rivals.arraySize != 3)
                throw new InvalidOperationException("Revisa los tres rivales de DuelSequenceController.");
            var player = Required(scene, "Player");
            var place = Required(scene, "Lugar del duelo");
            var entrance = Required(scene, "Entrada a la tienda");
            var back = entrance.transform.Find("Retorno de la tienda") ??
                throw new InvalidOperationException("Falta Retorno de la tienda. Ejecuta antes Integrar entrada a la tienda.");

            bool creatingZones = Root(scene, "Pickup_Fuego_02") == null;
            if (creatingZones)
            {
                MoveTo(player.transform, PlayerStart);
                for (int i = 0; i < rivals.arraySize; i++)
                {
                    var rival = rivals.GetArrayElementAtIndex(i).objectReferenceValue as EnemyVictoryController;
                    if (rival == null) throw new InvalidOperationException($"Revisa el rival {i + 1} de la secuencia.");
                    MoveTo(rival.transform, DuelSpot);
                }
                MoveTo(place.transform, DuelSpot);
                MoveTo(entrance.transform, ShopEntrance);
                Undo.RecordObject(back, LayoutOperation);
                back.localPosition = new Vector3(ShopReturnLocal.x, ShopReturnLocal.y, back.localPosition.z);
            }

            foreach (var (effect, points) in Zones)
            {
                var first = Required(scene, $"Pickup_{effect}_01");
                if (creatingZones)
                {
                    MoveTo(first.transform, points[0]);
                    for (int n = 2; n <= points.Length; n++)
                    {
                        // Copia del punto 01: mismo ingrediente, sprite, trigger y estado (Savia, oculta).
                        var copy = UnityEngine.Object.Instantiate(first);
                        copy.name = $"Pickup_{effect}_{n:00}";
                        SceneManager.MoveGameObjectToScene(copy, scene);
                        Undo.RegisterCreatedObjectUndo(copy, LayoutOperation);
                        MoveTo(copy.transform, points[n - 1]);
                    }
                }
            }

            // Reaparición: cada punto se identifica por su nombre (único) y reaparece a los 30 s.
            // Los segundos solo se ponen si aún no tienen valor, para respetar el ajuste del Inspector.
            var names = new HashSet<string>();
            foreach (var go in scene.GetRootGameObjects().Where(g => g.name.StartsWith("Pickup_")))
            {
                if (!go.TryGetComponent(out IngredientPickup pickup))
                    throw new InvalidOperationException($"Falta IngredientPickup en {go.name}.");
                if (!names.Add(go.name))
                    throw new InvalidOperationException($"Hay dos puntos llamados {go.name}; el nombre es su identificador.");
                var settings = new SerializedObject(pickup);
                settings.FindProperty("pointId").stringValue = go.name;
                var seconds = settings.FindProperty("respawnSeconds");
                if (seconds.floatValue <= 0f)
                    seconds.floatValue = RespawnSeconds;
                settings.ApplyModifiedProperties();
            }

            // Todos los puntos de Savia se activan juntos tras el duelo 1.
            var sap = scene.GetRootGameObjects().Where(go => go.name.StartsWith("Pickup_Savia_"))
                .OrderBy(go => go.name, StringComparer.Ordinal)
                .Select(go => go.TryGetComponent(out IngredientPickup p) ? p : null).ToArray();
            if (sap.Length == 0 || sap.Any(p => p == null))
                throw new InvalidOperationException("Revisa los puntos de Savia.");
            var data = new SerializedObject(sequence);
            var list = data.FindProperty("sapPickups");
            list.arraySize = sap.Length;
            for (int i = 0; i < sap.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = sap[i];
            data.ApplyModifiedProperties();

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

    private static void MoveTo(Transform target, Vector2 position)
    {
        Undo.RecordObject(target, LayoutOperation);
        target.position = new Vector3(position.x, position.y, target.position.z);
    }

    private static GameObject Required(Scene scene, string name) =>
        Root(scene, name) ?? throw new InvalidOperationException($"Falta '{name}' en {scene.name}.");

    // ---------- Utilidades ----------

    private static GameObject Root(Scene scene, string name)
    {
        var matches = scene.GetRootGameObjects().Where(go => go.name == name).ToArray();
        if (matches.Length > 1)
            throw new InvalidOperationException($"Se esperaba un objeto '{name}', encontrados {matches.Length}.");
        return matches.FirstOrDefault();
    }

    // TryGetComponent evita el "falso null" del Editor.
    private static T Ensure<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T existing) ? existing : Undo.AddComponent<T>(go);
}
