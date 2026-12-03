using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Comprueba lo que guardo "Crear escenas de juego": Scene List y contenido de cada escena.
[Category("Integration")]
public class GameScenesSetupTests
{
    private static readonly string[] ExpectedOrder =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/SampleScene.unity",
        "Assets/Scenes/Tienda.unity",
        "Assets/Scenes/Alquimia.unity",
        "Assets/Scenes/Resultado.unity"
    };

    private Scene loaded;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        DestroyMusic();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameSession.End();
        // La musica de MainMenu pasa a DontDestroyOnLoad: hay que quitarla a mano.
        DestroyMusic();
        if (loaded.IsValid() && loaded.isLoaded)
            yield return SceneManager.UnloadSceneAsync(loaded);
    }

    private static MusicPlayer[] AllMusic() =>
        Object.FindObjectsByType<MusicPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

    private static void DestroyMusic()
    {
        foreach (var player in AllMusic())
            Object.DestroyImmediate(player.gameObject);
        // Tambien los efectos de sonido de MainMenu (T23), que pasan a DontDestroyOnLoad.
        foreach (var sounds in Object.FindObjectsByType<SoundEffects>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(sounds.gameObject);
    }

    [UnityTest]
    public IEnumerator MainMenu_HasSoundEffects_WithAClipPerEffect()
    {
        yield return Load("Assets/Scenes/MainMenu.unity");

        var sounds = Object.FindObjectsByType<SoundEffects>(FindObjectsSortMode.None);
        Assert.That(sounds.Length, Is.EqualTo(1));
        Assert.That(sounds[0].name, Is.EqualTo("Sonidos"));
        Assert.That(sounds[0].gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
        var entries = (SoundEffects.Entry[])FieldOf(sounds[0], "sounds");
        var effects = (SoundEffect[])System.Enum.GetValues(typeof(SoundEffect));
        Assert.That(entries.Select(e => e.effect).OrderBy(e => e), Is.EqualTo(effects.OrderBy(e => e)));
        foreach (var entry in entries)
        {
            Assert.That(entry.clip, Is.Not.Null, entry.effect.ToString());
            Assert.That(entry.volume, Is.GreaterThan(0f), entry.effect.ToString());
        }
        Assert.That(entries.Single(e => e.effect == SoundEffect.DialogoBruja).clip.name,
            Is.EqualTo("Sonido de dialogo de la bruja_"));
    }

#if UNITY_EDITOR
    [Test]
    public void SoundEffects_ImportedForShortSounds()
    {
        var paths = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/SFX" })
            .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).ToArray();
        Assert.That(paths.Length, Is.EqualTo(11));
        foreach (var path in paths)
        {
            var settings = ((UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(path)).defaultSampleSettings;
            Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), path);
            Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis), path);
            Assert.That(settings.preloadAudioData, Is.True, path);
        }
    }
#endif

    [UnityTest]
    public IEnumerator MainMenu_HasSingleMusicPlayer_ThatSurvivesSceneChanges()
    {
        yield return Load("Assets/Scenes/MainMenu.unity");

        var players = AllMusic();
        Assert.That(players.Length, Is.EqualTo(1));
        MusicPlayer music = players[0];
        Assert.That(music.name, Is.EqualTo("Música"));
        Assert.That(music.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
        Assert.That(music.Started, Is.True);
        var clip = (AudioClip)FieldOf(music, "music");
        Assert.That(clip, Is.Not.Null);
        Assert.That(clip.name, Is.EqualTo("Music for games"));
        Assert.That(music.Source.loop, Is.True);
        Assert.That(music.Source.spatialBlend, Is.Zero);
        Assert.That(music.Source.volume, Is.EqualTo(.5f));

        // Volver a MainMenu: la nueva copia se destruye y sigue la misma musica.
        yield return SceneManager.UnloadSceneAsync(loaded);
        yield return Load("Assets/Scenes/MainMenu.unity");
        yield return null; // Destroy se completa al final del frame

        Assert.That(AllMusic(), Is.EqualTo(new[] { music }));
        Assert.That(MusicPlayer.Instance, Is.SameAs(music));
    }

    [UnityTest]
    public IEnumerator OtherScenes_HaveNoMusicPlayer(
        [Values("Tienda", "Alquimia", "Resultado")] string sceneName)
    {
        yield return Load($"Assets/Scenes/{sceneName}.unity");

        Assert.That(All<MusicPlayer>(), Is.Empty);
        Assert.That(AllMusic(), Is.Empty);
    }

#if UNITY_EDITOR
    [Test]
    public void Music_ImportedAsStreamingVorbis()
    {
        var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(
            "Assets/Audio/Music/Music for games.mp3");
        var settings = importer.defaultSampleSettings;

        Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
        Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
        Assert.That(settings.quality, Is.EqualTo(.5f).Within(.001f));
        Assert.That(settings.preloadAudioData, Is.False);
        // Sonido 2D: lo comprueba MainMenu_HasSingleMusicPlayer_ThatSurvivesSceneChanges (spatialBlend 0).
    }
#endif

    [Test]
    public void SceneList_HasExpectedOrder_WithMainMenuFirst()
    {
        string[] paths = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings)
            .Select(SceneUtility.GetScenePathByBuildIndex).ToArray();
        string list = string.Join(", ", paths);

        Assert.That(paths.Length, Is.GreaterThanOrEqualTo(ExpectedOrder.Length), list);
        for (int i = 0; i < ExpectedOrder.Length; i++)
            Assert.That(paths[i], Is.EqualTo(ExpectedOrder[i]), $"Indice {i}: {list}");
        // Durante la ejecucion, el Test Runner puede anadir su escena temporal al final.
        foreach (string extra in paths.Skip(ExpectedOrder.Length))
            Assert.That(extra.StartsWith("Assets/Scenes/"), Is.False, $"Escena inesperada en la lista: {list}");
    }

    [UnityTest]
    public IEnumerator MainMenu_HasTitleAndPlayButton()
    {
        yield return Load("Assets/Scenes/MainMenu.unity");
        SceneNavigator navigator = AssertSharedSetup();

        Assert.That(Texts().Any(t => t.text == "MISCELLANEUS"), Is.True);
        NewGameButton play = All<NewGameButton>().Single();
        Assert.That(Caption(play), Is.EqualTo("JUGAR"));
        Assert.That(NavigatorOf(play), Is.SameAs(navigator));
        Assert.That(All<NavigationButton>(), Is.Empty);
    }

    [UnityTest]
    public IEnumerator Tienda_VisualNovelLayout_WithTapZoneAndTwoDestinations()
    {
        yield return Load("Assets/Scenes/Tienda.unity");
        SceneNavigator navigator = AssertSharedSetup();

        // Ya no existen SIGUIENTE ni OMITIR.
        Assert.That(All<Transform>().Any(t => t.name == "Siguiente" || t.name == "Omitir"), Is.False);

        // Fondos: nitido visible, difuminado y sombra transparentes al empezar.
        var sharp = ImageNamed("FondoNitido");
        var blurred = ImageNamed("FondoDifuminado");
        var shade = ImageNamed("Sombra");
        Assert.That(sharp.sprite.name, Is.EqualTo("Shop temp 1"));
        Assert.That(blurred.sprite.name, Is.EqualTo("Shop temp 2"));
        Assert.That(sharp.color.a, Is.EqualTo(1f));
        Assert.That(blurred.color.a, Is.Zero);
        Assert.That(shade.color.a, Is.Zero);
        foreach (var backdrop in new[] { sharp, blurred })
        {
            var fitter = backdrop.GetComponent<AspectRatioFitter>();
            Assert.That(fitter.aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
            Assert.That(fitter.aspectRatio, Is.EqualTo(632f / 317f).Within(.001f));
        }
        // Entrada: el primer plano (bruja, globo y botones) empieza invisible y sin recibir toques.
        var intro = All<ShopIntro>().Single();
        var front = All<CanvasGroup>().Single();
        Assert.That(front.name, Is.EqualTo("PrimerPlano"));
        Assert.That(FieldOf(intro, "blurred"), Is.SameAs(blurred));
        Assert.That(FieldOf(intro, "shade"), Is.SameAs(shade));
        Assert.That(FieldOf(intro, "foreground"), Is.SameAs(front));
        Assert.That(intro.IsFinished, Is.False);
        Assert.That(front.alpha, Is.Zero);
        Assert.That(front.interactable || front.blocksRaycasts, Is.False);
        foreach (string name in new[] { "Bruja", "Cola", "Globo", "Diálogo", "Avance", "Volver al bosque", "Ir a la mesa" })
            Assert.That(All<Transform>().Single(t => t.name == name).parent, Is.SameAs(front.transform), name);

        var witch = ImageNamed("Bruja");
        Assert.That(witch.sprite.name, Is.EqualTo("tilemap_packed_120"));
        Assert.That(witch.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
        Assert.That(witch.preserveAspect, Is.True);
        Assert.That(witch.color, Is.EqualTo(Color.white));
        Assert.That(witch.rectTransform.sizeDelta, Is.EqualTo(new Vector2(320f, 320f)), "20 veces el sprite de 16 px.");
        Assert.That(witch.rectTransform.anchorMin.x, Is.LessThan(.42f), "A la izquierda del globo.");

        var balloon = ImageNamed("Globo");
        var tail = ImageNamed("Cola");
        Assert.That(tail.color, Is.EqualTo(balloon.color));
        Assert.That(tail.sprite, Is.Null, "Sin arte nuevo.");
        Assert.That(tail.rectTransform.localEulerAngles.z, Is.EqualTo(45f).Within(.01f));
        Assert.That(tail.rectTransform.anchorMin.x, Is.EqualTo(balloon.rectTransform.anchorMin.x),
            "En el borde izquierdo del globo, hacia la bruja.");

        // Texto con rich text, indicador ">>" oculto y la zona de toque con el dialogo.
        var dialogueText = TextNamed("Diálogo");
        Assert.That(dialogueText.supportRichText, Is.True);
        var indicator = TextNamed("Avance");
        Assert.That(indicator.text, Is.EqualTo(">>"));
        Assert.That(indicator.raycastTarget, Is.False);
        Assert.That(indicator.gameObject.activeSelf, Is.False, "Sin partida no hay a donde avanzar.");
        var touch = ImageNamed("ZonaToque");
        Assert.That(touch.raycastTarget, Is.True);
        Assert.That(touch.color.a, Is.Zero);
        Assert.That(touch.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
        Assert.That(touch.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
        var dialogue = touch.GetComponent<WitchDialogueUI>();
        Assert.That(All<WitchDialogueUI>().Single(), Is.SameAs(dialogue));
        Assert.That(dialogue.isActiveAndEnabled, Is.True);
        Assert.That(FieldOf(dialogue, "dialogueText"), Is.SameAs(dialogueText));
        Assert.That(FieldOf(dialogue, "advanceIndicator"), Is.SameAs(indicator));
        Assert.That(typeof(WitchDialogueUI).GetField("letterSound", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic), Is.Null, "T23: el sonido de la bruja es un bucle de SoundEffects.");
        Assert.That(FieldOf(dialogue, "intro"), Is.SameAs(intro));
        Assert.That(touch.transform.parent, Is.Not.SameAs(front.transform), "Fuera del primer plano: salta la entrada.");

        // Solo la zona de toque y los botones reciben toques.
        var receivers = All<Graphic>().Where(g => g.raycastTarget).Select(g => g.name).OrderBy(n => n).ToArray();
        Assert.That(receivers, Is.EqualTo(new[] { "Ir a la mesa", "Volver al bosque", "ZonaToque" }));

        // Botones uno al lado del otro, debajo del globo y por encima de la zona de toque.
        var buttons = All<NavigationButton>();
        Assert.That(buttons.Length, Is.EqualTo(2));
        AssertButton(buttons, GameScene.Alquimia, "IR A LA MESA DE ALQUIMIA", navigator);
        AssertButton(buttons, GameScene.Bosque, "VOLVER AL BOSQUE", navigator);
        var back = (RectTransform)buttons.Single(b => b.Destination == GameScene.Bosque).transform;
        var table = (RectTransform)buttons.Single(b => b.Destination == GameScene.Alquimia).transform;
        Assert.That(back.anchorMin.y, Is.EqualTo(table.anchorMin.y));
        Assert.That(back.anchorMax.y, Is.EqualTo(table.anchorMax.y));
        Assert.That(back.anchorMax.x, Is.LessThanOrEqualTo(table.anchorMin.x), "VOLVER a la izquierda.");
        Assert.That(back.anchorMax.y, Is.LessThanOrEqualTo(balloon.rectTransform.anchorMin.y), "Debajo del globo.");
        Assert.That(front.transform.GetSiblingIndex(), Is.GreaterThan(touch.transform.GetSiblingIndex()),
            "El primer plano, con los botones, se dibuja encima de la zona de toque.");
        Assert.That(All<NewGameButton>(), Is.Empty);
    }

#if UNITY_EDITOR
    [TestCase("Assets/Art/Shop/Shop temp 1.png")]
    [TestCase("Assets/Art/Shop/Shop temp 2.png")]
    public void ShopBackgrounds_ImportedForAndroid(string path)
    {
        var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);

        Assert.That(importer.textureType, Is.EqualTo(UnityEditor.TextureImporterType.Sprite));
        Assert.That(importer.spriteImportMode, Is.EqualTo(UnityEditor.SpriteImportMode.Single));
        Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear));
        Assert.That(importer.textureCompression, Is.EqualTo(UnityEditor.TextureImporterCompression.Uncompressed));
        Assert.That(importer.mipmapEnabled, Is.False);
        Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        Assert.That(importer.maxTextureSize, Is.GreaterThanOrEqualTo(632), "Sin reducir la imagen.");
        Assert.That(importer.GetPlatformTextureSettings("Android").overridden, Is.False);
    }
#endif

    [UnityTest]
    public IEnumerator Tienda_WithStage2Session_StartsWithSapAndTapsToHint()
    {
        GameSessionData session = GameSession.StartNew();
        session.Progression.RecordVictory(1);
        session.CurrentDuel = 2;

        yield return Load("Assets/Scenes/Tienda.unity");
        var dialogue = All<WitchDialogueUI>().Single();

        dialogue.Tap(); // salta la entrada y empieza a escribir
        Assert.That(All<ShopIntro>().Single().IsFinished, Is.True);
        dialogue.Tap(); // completa la primera linea
        Assert.That(TextNamed("Diálogo").text, Is.EqualTo(WitchDialogue.SaviaDesbloqueada));
        Assert.That(TextNamed("Avance").gameObject.activeSelf, Is.True);
        for (int i = 0; i < 4; i++) // pasa a 1, la completa, pasa a la pista y la completa
            dialogue.Tap();
        Assert.That(TextNamed("Diálogo").text, Is.EqualTo(WitchDialogue.PistaFaltaSavia));
        Assert.That(TextNamed("Avance").gameObject.activeSelf, Is.False);
        Assert.That(session.HasSeenWitchStage(2), Is.True);
    }

    // Raycast real del EventSystem: durante la entrada los botones no reciben toques; despues,
    // un toque en un boton llega al boton y en el globo o la bruja, a la zona de toque.
    [UnityTest]
    public IEnumerator Tienda_Raycast_ButtonsBlockedDuringIntro_ThenWinOverTapZone()
    {
        yield return Load("Assets/Scenes/Tienda.unity");
        yield return null; // un frame para que el Canvas calcule posiciones
        var events = All<EventSystem>().Single();
        var intro = All<ShopIntro>().Single();

        Assert.That(intro.IsFinished, Is.False);
        foreach (string name in new[] { "Volver al bosque", "Ir a la mesa" })
            Assert.That(FirstHit(events, ImageNamed(name).rectTransform), Is.EqualTo("ZonaToque"), name);

        intro.Skip();
        foreach (string name in new[] { "Volver al bosque", "Ir a la mesa" })
            Assert.That(FirstHit(events, ImageNamed(name).rectTransform), Is.EqualTo(name));
        Assert.That(FirstHit(events, ImageNamed("Globo").rectTransform), Is.EqualTo("ZonaToque"));
        Assert.That(FirstHit(events, ImageNamed("Bruja").rectTransform), Is.EqualTo("ZonaToque"));
    }

    private static string FirstHit(EventSystem events, RectTransform target)
    {
        // Canvas en Screen Space Overlay: la posicion en el mundo es la posicion en pantalla.
        Vector2 point = target.TransformPoint(target.rect.center);
        var results = new System.Collections.Generic.List<RaycastResult>();
        events.RaycastAll(new PointerEventData(events) { position = point }, results);
        return results.Count > 0 ? results[0].gameObject.name : "(nada)";
    }

    private Image ImageNamed(string name) => All<Image>().Single(i => i.name == name);

    private static object FieldOf(Component owner, string field) => owner.GetType()
        .GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        .GetValue(owner);

    [UnityTest]
    public IEnumerator Alquimia_HasTitleAndReturnToTienda()
    {
        yield return Load("Assets/Scenes/Alquimia.unity");
        SceneNavigator navigator = AssertSharedSetup();

        Assert.That(Texts().Any(t => t.text == "MESA DE ALQUIMIA"), Is.True);
        var buttons = All<NavigationButton>();
        Assert.That(buttons.Length, Is.EqualTo(1));
        AssertButton(buttons, GameScene.Tienda, "VOLVER A LA TIENDA", navigator);
    }

    [UnityTest]
    public IEnumerator Resultado_WithDefeatedSession_ShowsDefeatAndBothButtons()
    {
        GameSessionData session = GameSession.StartNew();
        session.CurrentDuel = 2;
        session.Phase = DuelPhase.Defeated;

        yield return Load("Assets/Scenes/Resultado.unity");
        SceneNavigator navigator = AssertSharedSetup();

        var screen = All<ResultScreenUI>().Single();
        Assert.That(screen.isActiveAndEnabled, Is.True);
        Assert.That(TextNamed("Título").text, Is.EqualTo("DERROTA"));
        Assert.That(TextNamed("Detalle").text, Is.EqualTo("Has caído en el duelo 2."));
        NewGameButton retry = All<NewGameButton>().Single();
        Assert.That(Caption(retry), Is.EqualTo("REINTENTAR"));
        Assert.That(NavigatorOf(retry), Is.SameAs(navigator));
        var buttons = All<NavigationButton>();
        Assert.That(buttons.Length, Is.EqualTo(1));
        AssertButton(buttons, GameScene.MainMenu, "MENÚ", navigator);
    }

    [UnityTest]
    public IEnumerator Resultado_WithCompletedSession_ShowsVictory()
    {
        GameSession.StartNew().Phase = DuelPhase.Completed;

        yield return Load("Assets/Scenes/Resultado.unity");

        Assert.That(TextNamed("Título").text, Is.EqualTo("VICTORIA"));
        Assert.That(TextNamed("Detalle").text, Is.EqualTo("Has ganado los tres duelos."));
    }

    [UnityTest]
    public IEnumerator Resultado_WithoutSession_WarnsAndShowsNeutralText()
    {
        LogAssert.Expect(LogType.Warning,
            "ResultScreenUI: no hay una partida terminada; se muestra un resultado neutro.");
        yield return Load("Assets/Scenes/Resultado.unity");

        Assert.That(TextNamed("Título").text, Is.EqualTo("RESULTADO"));
        Assert.That(TextNamed("Detalle").text, Is.EqualTo("No hay una partida terminada."));
    }

    private Text TextNamed(string name) => Texts().Single(t => t.name == name);

    [UnityTest]
    public IEnumerator Tienda_WithoutSession_ButtonsOnlyWarn()
    {
        // Abrir la Tienda directamente (sin partida): aviso amarillo, sin error ni carga.
        yield return Load("Assets/Scenes/Tienda.unity");
        var toAlchemy = All<NavigationButton>().Single(b => b.Destination == GameScene.Alquimia);
        SceneManager.SetActiveScene(loaded);

        LogAssert.Expect(LogType.Warning, "NavigationButton: no se puede ir a Alquimia (SinPartida). " +
            "Abre MainMenu y pulsa JUGAR para empezar una partida.");
        toAlchemy.GetComponent<Button>().onClick.Invoke();

        Assert.That(All<SceneNavigator>().Single().IsLoading, Is.False);
        LogAssert.NoUnexpectedReceived();
    }

    private IEnumerator Load(string path)
    {
        yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
        loaded = SceneManager.GetSceneByPath(path);
        Assert.That(loaded.IsValid() && loaded.isLoaded, Is.True, path);
    }

    // Misma configuracion que SampleScene: se debe ver igual en Android.
    private SceneNavigator AssertSharedSetup()
    {
        var navigators = All<SceneNavigator>();
        Assert.That(navigators.Length, Is.EqualTo(1), "Un unico SceneNavigator por escena.");
        var scaler = All<CanvasScaler>().Single();
        Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
        Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
        Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(.5f));
        Assert.That(All<Canvas>().Single().renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
        Assert.That(All<EventSystem>().Length, Is.EqualTo(1));
        var module = All<InputSystemUIInputModule>().Single();
        Assert.That(module.actionsAsset, Is.Not.Null);
        Assert.That(module.point, Is.Not.Null);
        Assert.That(module.leftClick, Is.Not.Null);
        Assert.That(All<Camera>().Length, Is.EqualTo(1));
        return navigators[0];
    }

    private static void AssertButton(NavigationButton[] buttons, GameScene destination, string caption,
        SceneNavigator navigator)
    {
        var button = buttons.Single(b => b.Destination == destination);
        Assert.That(Caption(button), Is.EqualTo(caption));
        Assert.That(NavigatorOf(button), Is.SameAs(navigator));
    }

    private static string Caption(Component button) => button.GetComponentInChildren<Text>(true).text;

    private static object NavigatorOf(Component button) => button.GetType()
        .GetField("navigator", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
        .GetValue(button);

    private Text[] Texts() => All<Text>();

    private T[] All<T>() where T : Component => loaded.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
}
