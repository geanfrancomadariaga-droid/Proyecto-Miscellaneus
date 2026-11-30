using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Crea o actualiza MainMenu, Tienda y Alquimia y la lista de escenas. Es idempotente:
/// reutiliza los objetos por nombre y solo escribe sus valores. SampleScene se abre
/// solo para copiar la configuracion de Canvas y EventSystem; nunca se guarda.
/// </summary>
public static class GameScenesSetupEditor
{
    private const string Operation = "Crear escenas de juego";
    private const string SamplePath = "Assets/Scenes/SampleScene.unity";
    private static readonly Color BackgroundColor = new Color(.09f, .08f, .10f, 1f);
    private static readonly Color ButtonColor = new Color(.30f, .28f, .32f);

    [MenuItem("Tools/Miscellaneus/Crear escenas de juego")]
    public static void CreateGameScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de crear las escenas.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            Build();
            Debug.Log($"{Operation}: MainMenu, Tienda y Alquimia listas y en la Scene List.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{Operation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void CreateGameScenesInBatch()
    {
        Build();
        Debug.Log($"{Operation}: escenas y Scene List guardadas.");
    }

    private static void Build()
    {
        Scene sample = EditorSceneManager.OpenScene(SamplePath, OpenSceneMode.Single);
        var templateCanvas = Root(sample, "Canvas");
        var templateEvents = Root(sample, "EventSystem");
        var templateCamera = Root(sample, "Main Camera");

        BuildScene(GameScene.MainMenu, sample, templateCanvas, templateEvents, templateCamera, (canvas, navigator) =>
        {
            NewLabel(canvas, "Título", "MISCELLANEUS", 48, .10f, .55f, .90f, .80f);
            var play = NewButton(canvas, "Jugar", "JUGAR", .38f, .25f, .62f, .40f);
            Link(Ensure<NewGameButton>(play.gameObject), "navigator", navigator);
        });

        BuildScene(GameScene.Tienda, sample, templateCanvas, templateEvents, templateCamera, (canvas, navigator) =>
        {
            // Espacio reservado para la bruja: un rectangulo, sin arte nuevo.
            var witch = Rect(canvas, "Bruja");
            Layout(witch, .08f, .30f, .38f, .85f);
            var witchImage = Ensure<Image>(witch);
            witchImage.color = ButtonColor;
            witchImage.raycastTarget = false;
            NewLabel(canvas, "Diálogo", "La bruja te observa en silencio.", 24, .42f, .55f, .95f, .80f);
            NavigationTo(canvas, navigator, "Ir a la mesa", "IR A LA MESA DE ALQUIMIA", GameScene.Alquimia,
                .45f, .30f, .93f, .45f);
            NavigationTo(canvas, navigator, "Volver al bosque", "VOLVER AL BOSQUE", GameScene.Bosque,
                .45f, .10f, .93f, .25f);
        });

        BuildScene(GameScene.Alquimia, sample, templateCanvas, templateEvents, templateCamera, (canvas, navigator) =>
        {
            NewLabel(canvas, "Título", "MESA DE ALQUIMIA", 40, .10f, .70f, .90f, .90f);
            NavigationTo(canvas, navigator, "Volver a la tienda", "VOLVER A LA TIENDA", GameScene.Tienda,
                .30f, .10f, .70f, .25f);
        });

        UpdateBuildSettings();
    }

    private static string PathOf(GameScene scene) => $"Assets/Scenes/{GameSceneNames.GetSceneName(scene)}.unity";

    private static void BuildScene(GameScene id, Scene sample, GameObject templateCanvas, GameObject templateEvents,
        GameObject templateCamera, Action<GameObject, SceneNavigator> content)
    {
        string path = PathOf(id);
        Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null
            ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);

        var camera = Root(scene, "Main Camera", create: true);
        camera.tag = "MainCamera";
        var cam = Ensure<Camera>(camera);
        CopySettings(Require<Camera>(templateCamera), cam);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BackgroundColor;
        camera.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
        Ensure<AudioListener>(camera);
        // Datos de camara de URP: mismo ajuste que SampleScene, sin depender del ensamblado en compilacion.
        // CameraFollow2D no se copia: es solo del Bosque y sus referencias son objetos de SampleScene.
        foreach (var extra in templateCamera.GetComponents<MonoBehaviour>().Where(c => !(c is CameraFollow2D)))
            CopySettings(extra, EnsureOfType(camera, extra.GetType()));

        // EventSystem + InputSystemUIInputModule con las mismas acciones que SampleScene.
        var events = Root(scene, "EventSystem", create: true);
        foreach (var source in templateEvents.GetComponents<MonoBehaviour>())
            CopySettings(source, EnsureOfType(events, source.GetType()));

        var canvas = Root(scene, "Canvas", create: true);
        canvas.layer = templateCanvas.layer;
        Ensure<RectTransform>(canvas);
        CopySettings(Require<Canvas>(templateCanvas), Ensure<Canvas>(canvas));
        CopySettings(Require<CanvasScaler>(templateCanvas), Ensure<CanvasScaler>(canvas));
        CopySettings(Require<GraphicRaycaster>(templateCanvas), Ensure<GraphicRaycaster>(canvas));
        var background = Rect(canvas, "Fondo");
        Layout(background, 0, 0, 1, 1);
        var backgroundImage = Ensure<Image>(background);
        backgroundImage.color = BackgroundColor;
        backgroundImage.raycastTarget = false;
        background.transform.SetAsFirstSibling();

        // Un unico SceneNavigator por escena.
        var navigator = Ensure<SceneNavigator>(Root(scene, "Navegador", create: true));
        int navigators = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<SceneNavigator>(true).Length);
        if (navigators != 1)
            throw new InvalidOperationException($"{path} debe tener un unico SceneNavigator; tiene {navigators}.");

        content(canvas, navigator);

        if (!EditorSceneManager.SaveScene(scene, path))
            throw new InvalidOperationException($"No se pudo guardar {path}.");
        SceneManager.SetActiveScene(sample);
        EditorSceneManager.CloseScene(scene, true);
    }

    private static void UpdateBuildSettings()
    {
        string[] desired =
        {
            PathOf(GameScene.MainMenu), SamplePath, PathOf(GameScene.Tienda), PathOf(GameScene.Alquimia)
        };
        var current = EditorBuildSettings.scenes;
        bool same = current.Length == desired.Length && current.All(s => s.enabled) &&
            current.Select(s => s.path).SequenceEqual(desired);
        if (same)
            return;

        EditorBuildSettings.scenes = desired.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        AssetDatabase.SaveAssets();
    }

    private static void NavigationTo(GameObject canvas, SceneNavigator navigator, string name, string caption,
        GameScene destination, float left, float bottom, float right, float top)
    {
        var button = NewButton(canvas, name, caption, left, bottom, right, top);
        var navigation = Ensure<NavigationButton>(button.gameObject);
        Link(navigation, "navigator", navigator);
        var data = new SerializedObject(navigation);
        data.FindProperty("destination").enumValueIndex = (int)destination;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // Copia los valores visibles del Inspector (sin m_Script) de un componente a otro del mismo tipo.
    private static void CopySettings(Component source, Component target)
    {
        var from = new SerializedObject(source);
        var to = new SerializedObject(target);
        var property = from.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (property.propertyPath != "m_Script")
                to.CopyFromSerializedProperty(property);
        }
        to.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Root(Scene scene, string name, bool create = false)
    {
        var matches = scene.GetRootGameObjects().Where(go => go.name == name).ToArray();
        if (matches.Length == 1)
            return matches[0];
        if (matches.Length > 1 || !create)
            throw new InvalidOperationException($"Se esperaba un objeto '{name}' en {scene.name}, encontrados {matches.Length}.");
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    private static T Require<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T component) ? component
            : throw new InvalidOperationException($"Falta {typeof(T).Name} en {go.name}.");

    // TryGetComponent evita el "falso null" del Editor, que el operador ?? no detecta.
    private static T Ensure<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();

    private static Component EnsureOfType(GameObject go, Type type) =>
        go.TryGetComponent(type, out Component existing) ? existing : go.AddComponent(type);

    private static void Link(Object owner, string field, Object value)
    {
        var data = new SerializedObject(owner);
        var property = data.FindProperty(field) ??
            throw new InvalidOperationException($"No existe {owner.GetType().Name}.{field}.");
        property.objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // Helpers de estilo copiados de DuelSceneSetupEditor (sin Undo: la escena se guarda al terminar).
    private static GameObject Rect(GameObject parent, string name)
    {
        var existing = parent.transform.Find(name);
        if (existing != null) return existing.gameObject;
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.layer;
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    private static void Layout(GameObject go, float left, float bottom, float right, float top)
    {
        var rect = Require<RectTransform>(go);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void StyleText(Text label, int size)
    {
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    private static Text NewLabel(GameObject parent, string name, string text, int size,
        float left, float bottom, float right, float top)
    {
        var go = Rect(parent, name);
        Layout(go, left, bottom, right, top);
        var label = Ensure<Text>(go);
        StyleText(label, size);
        label.text = text;
        return label;
    }

    private static Button NewButton(GameObject parent, string name, string caption,
        float left, float bottom, float right, float top)
    {
        var go = Rect(parent, name);
        Layout(go, left, bottom, right, top);
        var image = Ensure<Image>(go);
        image.color = ButtonColor;
        var button = Ensure<Button>(go);
        button.targetGraphic = image;
        NewLabel(go, "Texto", caption, 20, .02f, .02f, .98f, .98f);
        return button;
    }
}
