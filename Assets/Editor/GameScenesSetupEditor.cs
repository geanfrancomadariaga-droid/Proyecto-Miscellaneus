using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Crea o actualiza MainMenu, Tienda, Alquimia y Resultado y la lista de escenas. Es idempotente:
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
            Debug.Log($"{Operation}: MainMenu, Tienda, Alquimia y Resultado listas y en la Scene List.");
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
            EnsureMusic(canvas.scene);
            EnsureSoundEffects(canvas.scene);
        });

        BuildScene(GameScene.Tienda, sample, templateCanvas, templateEvents, templateCamera, TiendaContent);

        BuildScene(GameScene.Alquimia, sample, templateCanvas, templateEvents, templateCamera,
            (canvas, navigator) => AlchemyContent(sample, canvas, navigator));

        BuildScene(GameScene.Resultado, sample, templateCanvas, templateEvents, templateCamera, ResultContent);

        UpdateBuildSettings();
    }

    private const string MusicOperation = "Integrar música";
    private const string MusicPath = "Assets/Audio/Music/Music for games.mp3";
    private const string MusicObjectName = "Música";
    // Calidad Vorbis media (0 a 1; el Inspector la muestra como 50).
    private const float MusicQuality = .5f;

    [MenuItem("Tools/Miscellaneus/Integrar música")]
    public static void IntegrateMusic()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de integrar la música.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            BuildMusicOnly();
            Debug.Log($"{MusicOperation}: MainMenu guardada.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{MusicOperation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void IntegrateMusicInBatch()
    {
        BuildMusicOnly();
        var importer = (AudioImporter)AssetImporter.GetAtPath(MusicPath);
        Debug.Log($"{MusicOperation}: {PathOf(GameScene.MainMenu)} guardada. Tamaño importado: " +
            $"{ImporterSize(importer, "compSize")} bytes (original {ImporterSize(importer, "origSize")} bytes).");
    }

    // Tamanos que muestra el Inspector del audio (propiedades internas de AudioImporter).
    private static string ImporterSize(AudioImporter importer, string property)
    {
        var info = typeof(AudioImporter).GetProperty(property,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public);
        return info != null ? info.GetValue(importer)?.ToString() : "desconocido";
    }

    // Solo abre y guarda MainMenu: no toca las demas escenas ni la Scene List.
    private static void BuildMusicOnly()
    {
        string path = PathOf(GameScene.MainMenu);
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        EnsureMusic(scene);
        if (!EditorSceneManager.SaveScene(scene, path))
            throw new InvalidOperationException($"No se pudo guardar {path}.");
    }

    // Un unico objeto raiz "Música" con AudioSource y MusicPlayer.
    private static void EnsureMusic(Scene scene)
    {
        var clip = ConfigureMusicImport();
        var go = Root(scene, MusicObjectName, create: true);
        var source = Ensure<AudioSource>(go);
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        var player = Ensure<MusicPlayer>(go);
        Link(player, "music", clip);
    }

    // Importacion reproducible: Streaming (no carga todo el archivo en memoria) y Vorbis de
    // calidad media. Solo reimporta si algun ajuste es distinto.
    private static AudioClip ConfigureMusicImport()
    {
        var importer = AssetImporter.GetAtPath(MusicPath) as AudioImporter ??
            throw new InvalidOperationException($"Falta {MusicPath}.");

        // "Sin 3D": en Unity 6 el importador ya no tiene esa opcion (el "3D: 1" del .meta es un
        // campo antiguo sin efecto). El sonido es 2D porque el AudioSource usa spatialBlend = 0.
        bool changed = false;
        var settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.Streaming ||
            settings.compressionFormat != AudioCompressionFormat.Vorbis ||
            !Mathf.Approximately(settings.quality, MusicQuality) || settings.preloadAudioData)
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = MusicQuality;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath) ??
            throw new InvalidOperationException($"{MusicPath} no se importo como AudioClip.");
    }

    private const string SoundsOperation = "Integrar efectos de sonido";
    private const string SfxFolder = "Assets/Audio/SFX/";
    private const string SoundsObjectName = "Sonidos";
    // Vorbis de calidad media-alta: los efectos son cortos y se descomprimen al cargar.
    private const float SfxQuality = .7f;

    // Archivo de cada efecto (los nombres son los que puso el desarrollador).
    private static readonly (SoundEffect effect, string file)[] SoundFiles =
    {
        (SoundEffect.SeleccionBoton, "Selecciòn de boton.mp3"),
        (SoundEffect.AtaqueCercano, "Ataque cercano.mp3"),
        (SoundEffect.Caminata, "Caminata de personajes.mp3"),
        (SoundEffect.LanzarPocion, "Lanzar pociòn.mp3"),
        (SoundEffect.ImpactoFuego, "Pociòn de fuego caida efecto.mp3"),
        (SoundEffect.ImpactoEscarcha, "Pociòn de escarcha caida efecto.mp3"),
        (SoundEffect.ImpactoSavia, "Pociòn de savia caida efecto.mp3"),
        (SoundEffect.TomarPocion, "Tomar pociòn.mp3"),
        (SoundEffect.ObtenerObjeto, "Obtenciòn de Objeto.mp3"),
        (SoundEffect.DialogoBruja, "Sonido de dialogo de la bruja_.mp3"),
        (SoundEffect.Dash, "Dash (posible mecanica).mp3"),
    };

    [MenuItem("Tools/Miscellaneus/Integrar efectos de sonido")]
    public static void IntegrateSoundEffects()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de integrar los efectos de sonido.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            BuildSoundsOnly();
            Debug.Log($"{SoundsOperation}: MainMenu guardada.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{SoundsOperation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void IntegrateSoundEffectsInBatch()
    {
        BuildSoundsOnly();
        Debug.Log($"{SoundsOperation}: {PathOf(GameScene.MainMenu)} guardada.");
    }

    // Solo abre y guarda MainMenu: no toca las demas escenas ni la Scene List.
    private static void BuildSoundsOnly()
    {
        string path = PathOf(GameScene.MainMenu);
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        EnsureSoundEffects(scene);
        if (!EditorSceneManager.SaveScene(scene, path))
            throw new InvalidOperationException($"No se pudo guardar {path}.");
    }

    // Un unico objeto raiz "Sonidos" con SoundEffects y un clip por efecto. Los volumenes ya
    // ajustados en el Inspector se conservan; un efecto nuevo empieza a 1.
    private static void EnsureSoundEffects(Scene scene)
    {
        var player = Ensure<SoundEffects>(Root(scene, SoundsObjectName, create: true));
        var data = new SerializedObject(player);
        var list = data.FindProperty("sounds");
        var volumes = new Dictionary<int, float>();
        for (int i = 0; i < list.arraySize; i++)
        {
            var item = list.GetArrayElementAtIndex(i);
            volumes[item.FindPropertyRelative("effect").enumValueIndex] = item.FindPropertyRelative("volume").floatValue;
        }

        list.arraySize = SoundFiles.Length;
        for (int i = 0; i < SoundFiles.Length; i++)
        {
            var (effect, file) = SoundFiles[i];
            var item = list.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("effect").enumValueIndex = (int)effect;
            item.FindPropertyRelative("clip").objectReferenceValue = ConfigureSfxImport(SfxFolder + file);
            item.FindPropertyRelative("volume").floatValue = volumes.TryGetValue((int)effect, out float v) ? v : 1f;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // Importacion reproducible para Android: Decompress On Load (sin retraso al sonar y permite
    // recortar el silencio de los bucles), Vorbis de calidad 0,7 y precarga. Solo reimporta si cambia.
    private static AudioClip ConfigureSfxImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter ??
            throw new InvalidOperationException($"Falta {path}.");
        var settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad ||
            settings.compressionFormat != AudioCompressionFormat.Vorbis ||
            !Mathf.Approximately(settings.quality, SfxQuality) || !settings.preloadAudioData)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = SfxQuality;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ??
            throw new InvalidOperationException($"{path} no se importo como AudioClip.");
    }

    private const string ResultOperation = "Crear escena Resultado";

    [MenuItem("Tools/Miscellaneus/Crear escena Resultado")]
    public static void CreateResultScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de crear la escena Resultado.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            BuildResultOnly();
            Debug.Log($"{ResultOperation}: Resultado lista y en la Scene List.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{ResultOperation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void CreateResultSceneInBatch()
    {
        BuildResultOnly();
        Debug.Log($"{ResultOperation}: {PathOf(GameScene.Resultado)} y Scene List guardadas.");
    }

    // Solo abre y guarda Resultado y la Scene List: no toca MainMenu, Tienda ni Alquimia.
    // SampleScene se abre solo para leer las plantillas y nunca se guarda.
    private static void BuildResultOnly()
    {
        Scene sample = EditorSceneManager.OpenScene(SamplePath, OpenSceneMode.Single);
        BuildScene(GameScene.Resultado, sample, Root(sample, "Canvas"), Root(sample, "EventSystem"),
            Root(sample, "Main Camera"), ResultContent);
        UpdateBuildSettings();
    }

    // Pantalla final: ResultScreenUI escribe DERROTA o VICTORIA al cargar, segun la partida.
    private static void ResultContent(GameObject canvas, SceneNavigator navigator)
    {
        var screen = Ensure<ResultScreenUI>(canvas);
        Link(screen, "titleText", NewLabel(canvas, "Título", "RESULTADO", 48, .10f, .60f, .90f, .85f));
        Link(screen, "detailText", NewLabel(canvas, "Detalle", "", 24, .10f, .45f, .90f, .60f));

        // REINTENTAR empieza una partida nueva (GameSession.StartNew) y carga el Bosque.
        var retry = NewButton(canvas, "Reintentar", "REINTENTAR", .20f, .15f, .48f, .30f);
        Link(Ensure<NewGameButton>(retry.gameObject), "navigator", navigator);
        NavigationTo(canvas, navigator, "Menú", "MENÚ", GameScene.MainMenu, .52f, .15f, .80f, .30f);
    }

    private const string WitchOperation = "Integrar diálogo de la bruja";
    private const string TilesetPath = "Assets/Art/ThirdParty/Kenney_MonochromeRPG/tilemap_packed.png";
    // Personaje con sombrero del tileset de Kenney (16x16 px, filtro Point en la importacion).
    private const string WitchSpriteName = "tilemap_packed_120";
    // 20 veces el sprite: escalado entero exacto a la resolucion de referencia (960x540).
    private const float WitchSize = 320f;

    [MenuItem("Tools/Miscellaneus/Integrar diálogo de la bruja")]
    public static void IntegrateWitchDialogue()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de integrar el diálogo de la bruja.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            BuildTiendaOnly();
            Debug.Log($"{WitchOperation}: Tienda guardada.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{WitchOperation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void IntegrateWitchDialogueInBatch()
    {
        BuildTiendaOnly();
        Debug.Log($"{WitchOperation}: {PathOf(GameScene.Tienda)} guardada.");
    }

    // Solo abre y guarda la Tienda: no toca MainMenu, Alquimia, Resultado ni la Scene List.
    // SampleScene se abre solo para leer las plantillas y nunca se guarda.
    private static void BuildTiendaOnly()
    {
        Scene sample = EditorSceneManager.OpenScene(SamplePath, OpenSceneMode.Single);
        BuildScene(GameScene.Tienda, sample, Root(sample, "Canvas"), Root(sample, "EventSystem"),
            Root(sample, "Main Camera"), TiendaContent);
    }

    // Fondo de la Tienda: imagen generada con IA (nitida) y su version difuminada.
    // El difuminado viene ya hecho en el archivo; no se calcula en tiempo real.
    private const string ShopSharpPath = "Assets/Art/Shop/Shop temp 1.png";
    private const string ShopBlurredPath = "Assets/Art/Shop/Shop temp 2.png";
    // Tamano maximo de importacion: mayor que los 632 px de ancho, asi que no se reduce.
    private const int ShopMaxTextureSize = 1024;
    private static readonly Color BalloonColor = new Color(.086f, .059f, .122f, .92f);
    private const float TailSize = 28f;

    // Orden de dibujo de la Tienda (de atras hacia delante). ZonaToque queda fuera del primer
    // plano para recibir el toque que salta la entrada; los botones van despues (dentro del
    // primer plano) para que sus toques no lleguen al dialogo.
    private const string ForegroundName = "PrimerPlano";
    private static readonly string[] TiendaOrder =
    {
        "Fondo", "FondoNitido", "FondoDifuminado", "Sombra", "ZonaToque", ForegroundName
    };
    private static readonly string[] ForegroundOrder =
    {
        "Bruja", "Cola", "Globo", "Diálogo", "Avance", "Volver al bosque", "Ir a la mesa"
    };

    // Tienda estilo novela visual: fondo que se difumina, la bruja grande a la izquierda,
    // el globo de dialogo a la derecha y debajo los dos viajes.
    private static void TiendaContent(GameObject canvas, SceneNavigator navigator)
    {
        var witchSprite = AssetDatabase.LoadAllAssetsAtPath(TilesetPath).OfType<Sprite>()
            .SingleOrDefault(s => s.name == WitchSpriteName) ??
            throw new InvalidOperationException($"Falta el sprite {WitchSpriteName} en {TilesetPath}.");

        // Restos de la version anterior: SIGUIENTE, OMITIR y el dialogo en el Canvas.
        foreach (string old in new[] { "Siguiente", "Omitir" })
        {
            var child = canvas.transform.Find(old);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }
        if (canvas.TryGetComponent(out WitchDialogueUI oldDialogue))
            Object.DestroyImmediate(oldDialogue);

        // Fondos: si falta una imagen, color oscuro provisional con la misma transicion.
        Sprite sharpSprite = ConfigureShopBackground(ShopSharpPath);
        Sprite blurredSprite = ConfigureShopBackground(ShopBlurredPath);
        Backdrop(canvas, "FondoNitido", sharpSprite, 1f);
        var blurred = Backdrop(canvas, "FondoDifuminado", blurredSprite, 0f);
        var shade = Ensure<Image>(Rect(canvas, "Sombra"));
        Layout(shade.gameObject, 0, 0, 1, 1);
        shade.sprite = null;
        shade.color = new Color(0f, 0f, 0f, 0f);
        shade.raycastTarget = false;

        // Primer plano: bruja, globo y botones en un CanvasGroup que la entrada hace aparecer.
        // Empieza invisible y sin recibir toques. Los objetos de la version anterior estaban
        // directamente en el Canvas: se mueven dentro (mismas anclas, porque ocupa toda la pantalla).
        var front = Rect(canvas, ForegroundName);
        Layout(front, 0, 0, 1, 1);
        foreach (string name in ForegroundOrder)
        {
            var old = canvas.transform.Find(name);
            if (old != null) old.SetParent(front.transform, false);
        }
        var group = Ensure<CanvasGroup>(front);
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var intro = Ensure<ShopIntro>(canvas);
        Link(intro, "blurred", blurred);
        Link(intro, "shade", shade);
        Link(intro, "foreground", group);

        // Bruja: tamano fijo, a la izquierda y centrada en vertical.
        var witch = Rect(front, "Bruja");
        var witchRect = Require<RectTransform>(witch);
        witchRect.anchorMin = witchRect.anchorMax = new Vector2(.21f, .50f);
        witchRect.pivot = new Vector2(.5f, .5f);
        witchRect.sizeDelta = new Vector2(WitchSize, WitchSize);
        witchRect.anchoredPosition = Vector2.zero;
        witchRect.localRotation = Quaternion.identity;
        var witchImage = Ensure<Image>(witch);
        witchImage.sprite = witchSprite;
        witchImage.color = Color.white;
        witchImage.preserveAspect = true;
        witchImage.raycastTarget = false;

        // Globo oscuro y su "cola": un cuadrado girado 45 grados del mismo color, medio
        // escondido detras del borde izquierdo del globo, asoma como un triangulo hacia la bruja.
        var balloon = Ensure<Image>(Rect(front, "Globo"));
        Layout(balloon.gameObject, .42f, .36f, .96f, .90f);
        balloon.sprite = null;
        balloon.color = BalloonColor;
        balloon.raycastTarget = false;
        var tail = Ensure<Image>(Rect(front, "Cola"));
        var tailRect = tail.rectTransform;
        tailRect.anchorMin = tailRect.anchorMax = new Vector2(.42f, .74f);
        tailRect.pivot = new Vector2(.5f, .5f);
        tailRect.sizeDelta = new Vector2(TailSize, TailSize);
        tailRect.anchoredPosition = Vector2.zero;
        tailRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        tail.sprite = null;
        tail.color = BalloonColor;
        tail.raycastTarget = false;

        // Texto del dialogo dentro del globo. Rich text: la parte aun no escrita va transparente.
        var dialogueText = NewLabel(front, "Diálogo", WitchDialogue.SinPartida, 24, .45f, .46f, .93f, .86f);
        dialogueText.alignment = TextAnchor.UpperLeft;
        dialogueText.supportRichText = true;
        // Indicador de avance en la esquina inferior derecha del globo; parpadea y no recibe toques.
        var indicator = NewLabel(front, "Avance", ">>", 20, .87f, .37f, .95f, .45f);
        indicator.alignment = TextAnchor.LowerRight;
        indicator.gameObject.SetActive(false);

        // Zona de toque transparente a pantalla completa con el dialogo.
        var touch = Ensure<Image>(Rect(canvas, "ZonaToque"));
        Layout(touch.gameObject, 0, 0, 1, 1);
        touch.sprite = null;
        touch.color = new Color(0f, 0f, 0f, 0f);
        touch.raycastTarget = true;
        var dialogue = Ensure<WitchDialogueUI>(touch.gameObject);
        Link(dialogue, "dialogueText", dialogueText);
        Link(dialogue, "advanceIndicator", indicator);
        // El dialogo espera a que termine la entrada; un toque durante la entrada la salta.
        Link(dialogue, "intro", intro);

        NavigationTo(front, navigator, "Volver al bosque", "VOLVER AL BOSQUE", GameScene.Bosque,
            .42f, .14f, .68f, .30f);
        NavigationTo(front, navigator, "Ir a la mesa", "IR A LA MESA DE ALQUIMIA", GameScene.Alquimia,
            .70f, .14f, .96f, .30f);

        SetOrder(canvas, TiendaOrder);
        SetOrder(front, ForegroundOrder);
    }

    private static void SetOrder(GameObject parent, string[] order)
    {
        for (int i = 0; i < order.Length; i++)
        {
            var child = parent.transform.Find(order[i]) ??
                throw new InvalidOperationException($"Falta {order[i]} en {parent.name}.");
            child.SetSiblingIndex(i);
        }
    }

    // Fondo a pantalla completa que cubre todo sin deformarse (recorta los bordes que sobren).
    private static Image Backdrop(GameObject canvas, string name, Sprite sprite, float alpha)
    {
        var go = Rect(canvas, name);
        var image = Ensure<Image>(go);
        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = false;
        Color color = sprite != null ? Color.white : BackgroundColor;
        color.a = alpha;
        image.color = color;
        var fitter = Ensure<AspectRatioFitter>(go);
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = sprite != null ? sprite.rect.width / sprite.rect.height : 16f / 9f;
        return image;
    }

    // Importacion reproducible de un fondo: Sprite, sin compresion (la compresion de Android
    // produce bandas en el difuminado), filtro Bilinear (el escalado no es entero), sin mipmaps.
    // Solo reimporta si algun ajuste es distinto. Devuelve null si la imagen no existe.
    private static Sprite ConfigureShopBackground(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"{WitchOperation}: falta {path}; se usa un fondo oscuro provisional.");
            return null;
        }

        bool changed = false;
        void Set<T>(T current, T desired, Action<T> apply)
        {
            if (EqualityComparer<T>.Default.Equals(current, desired)) return;
            apply(desired);
            changed = true;
        }
        Set(importer.textureType, TextureImporterType.Sprite, v => importer.textureType = v);
        Set(importer.spriteImportMode, SpriteImportMode.Single, v => importer.spriteImportMode = v);
        Set(importer.filterMode, FilterMode.Bilinear, v => importer.filterMode = v);
        Set(importer.textureCompression, TextureImporterCompression.Uncompressed, v => importer.textureCompression = v);
        Set(importer.mipmapEnabled, false, v => importer.mipmapEnabled = v);
        Set(importer.wrapMode, TextureWrapMode.Clamp, v => importer.wrapMode = v);
        Set(importer.maxTextureSize, ShopMaxTextureSize, v => importer.maxTextureSize = v);
        // Sin ajustes propios de Android: usa los de arriba (sin compresion).
        var android = importer.GetPlatformTextureSettings("Android");
        if (android.overridden)
        {
            android.overridden = false;
            importer.SetPlatformTextureSettings(android);
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
            throw new InvalidOperationException($"{path} no se importo como Sprite.");
    }

    private const string AlchemyOperation = "Integrar mesa de alquimia";

    [MenuItem("Tools/Miscellaneus/Integrar mesa de alquimia")]
    public static void IntegrateAlchemyTable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Sal de Play y del modo Prefab antes de integrar la mesa de alquimia.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            BuildAlchemyOnly();
            Debug.Log($"{AlchemyOperation}: Alquimia guardada.");
        }
        catch (Exception e)
        {
            Debug.LogError($"{AlchemyOperation}: {e.Message}");
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    /// <summary>Entrada para -executeMethod. Lanza si falla para que Unity salga con error.</summary>
    public static void IntegrateAlchemyTableInBatch()
    {
        BuildAlchemyOnly();
        Debug.Log($"{AlchemyOperation}: {PathOf(GameScene.Alquimia)} guardada.");
    }

    // Solo abre y guarda Alquimia: no toca MainMenu, Tienda ni la Scene List.
    // SampleScene se abre solo para leer las plantillas y nunca se guarda.
    private static void BuildAlchemyOnly()
    {
        Scene sample = EditorSceneManager.OpenScene(SamplePath, OpenSceneMode.Single);
        BuildScene(GameScene.Alquimia, sample, Root(sample, "Canvas"), Root(sample, "EventSystem"),
            Root(sample, "Main Camera"), (canvas, navigator) => AlchemyContent(sample, canvas, navigator));
    }

    // Mesa de alquimia: elaboracion, ingredientes y cargas de la partida. No hay jugador: los
    // adaptadores de "Inventario de la partida" leen y escriben en GameSession, como en el Bosque.
    private static void AlchemyContent(Scene sample, GameObject canvas, SceneNavigator navigator)
    {
        NewLabel(canvas, "Título", "MESA DE ALQUIMIA", 32, .10f, .88f, .90f, .98f);

        var stock = Root(canvas.scene, "Inventario de la partida", create: true);
        var inventory = Ensure<PlayerIngredientInventory>(stock);
        var equipment = Ensure<EquippedPotionCharges>(stock);
        // Mismas cargas iniciales que el jugador del Bosque; solo se entregan una vez por partida.
        CopySettings(Require<EquippedPotionCharges>(Root(sample, "Player")), equipment);

        var table = Rect(canvas, "Mesa de alquimia");
        Layout(table, 0, 0, 1, 1);
        var crafting = Ensure<PotionCraftingController>(table);

        var ingredients = Rect(table, "Ingredientes");
        Layout(ingredients, .04f, .77f, .96f, .86f);
        var ingredientsHUD = Ensure<IngredientInventoryHUD>(table);
        Link(ingredientsHUD, "inventory", inventory);
        Link(ingredientsHUD, "fireText", NewLabel(ingredients, "TextIngredienteFuego", "Fuego: 0", 20, 0f, 0f, 1f / 3f, 1f));
        Link(ingredientsHUD, "frostText", NewLabel(ingredients, "TextIngredienteEscarcha", "Escarcha: 0", 20, 1f / 3f, 0f, 2f / 3f, 1f));
        Link(ingredientsHUD, "sapText", NewLabel(ingredients, "TextIngredienteSavia", "Savia: 0", 20, 2f / 3f, 0f, 1f, 1f));

        var chargesRow = Rect(table, "Cargas");
        Layout(chargesRow, .04f, .67f, .96f, .76f);
        var chargesHUD = Ensure<PotionChargesHUD>(table);
        Link(chargesHUD, "charges", equipment);
        Link(chargesHUD, "fireText", NewLabel(chargesRow, "TextCargaFuego", "Fuego: 0", 20, 0f, 0f, 1f / 3f, 1f));
        Link(chargesHUD, "frostText", NewLabel(chargesRow, "TextCargaEscarcha", "Escarcha: 0", 20, 1f / 3f, 0f, 2f / 3f, 1f));
        Link(chargesHUD, "sapText", NewLabel(chargesRow, "TextCargaSavia", "Savia: 0", 20, 2f / 3f, 0f, 1f, 1f));

        Link(crafting, "inventory", inventory);
        Link(crafting, "equipment", equipment);
        Link(crafting, "selectionText",
            NewLabel(table, "TextFormulaSeleccionada", "Bomba + Fuego + Ninguno", 20, .04f, .56f, .96f, .65f));
        Link(crafting, "resultText", NewLabel(table, "TextResultadoElaboracion", "", 20, .04f, .20f, .96f, .28f));
        // Sin secuencia: las reglas y el registro de la preparacion salen de la partida.
        Link(crafting, "sequence", null);

        Click(NewButton(table, "ButtonCambiarBase", "CAMBIAR BASE", .04f, .43f, .33f, .54f), crafting.NextBase);
        Click(NewButton(table, "ButtonCambiarEfecto", "CAMBIAR EFECTO", .355f, .43f, .645f, .54f), crafting.NextEffect);
        Click(NewButton(table, "ButtonCambiarModificador", "CAMBIAR MOD.", .67f, .43f, .96f, .54f),
            crafting.ToggleModifier);
        Click(NewButton(table, "ButtonElaborarFormula", "ELABORAR FÓRMULA", .04f, .30f, .48f, .41f),
            crafting.CraftSelectedFormula);
        Click(NewButton(table, "Retirar carga", "RETIRAR 1 CARGA\nDEL EFECTO ELEGIDO", .52f, .30f, .96f, .41f),
            crafting.RemoveOneConflictingCharge);

        NavigationTo(canvas, navigator, "Volver a la tienda", "VOLVER A LA TIENDA", GameScene.Tienda,
            .30f, .04f, .70f, .17f);
    }

    // Un unico On Click persistente hacia el metodo: se anade solo si falta y se comprueba siempre.
    private static void Click(Button button, UnityAction action)
    {
        var click = button.onClick;
        if (click.GetPersistentEventCount() == 0)
            UnityEventTools.AddPersistentListener(click, action);
        if (click.GetPersistentEventCount() != 1 || click.GetPersistentTarget(0) != (Object)action.Target ||
            click.GetPersistentMethodName(0) != action.Method.Name)
            throw new InvalidOperationException($"Revisa On Click de {button.name}: debe llamar una vez a {action.Method.Name}.");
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
            PathOf(GameScene.MainMenu), SamplePath, PathOf(GameScene.Tienda), PathOf(GameScene.Alquimia),
            PathOf(GameScene.Resultado)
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
