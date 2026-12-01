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
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameSession.End();
        if (loaded.IsValid() && loaded.isLoaded)
            yield return SceneManager.UnloadSceneAsync(loaded);
    }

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
    public IEnumerator Tienda_HasWitchDialogueAndTwoDestinations()
    {
        yield return Load("Assets/Scenes/Tienda.unity");
        SceneNavigator navigator = AssertSharedSetup();

        // Sin partida: una sola linea y sin SIGUIENTE ni OMITIR.
        Assert.That(TextNamed("Diálogo").text, Is.EqualTo(WitchDialogue.SinPartida));
        var witch = All<Image>().Single(i => i.name == "Bruja");
        Assert.That(witch.sprite, Is.Not.Null);
        Assert.That(witch.sprite.name, Is.EqualTo("tilemap_packed_120"));
        Assert.That(witch.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
        Assert.That(witch.preserveAspect, Is.True);
        Assert.That(witch.color, Is.EqualTo(Color.white));
        Assert.That(witch.rectTransform.sizeDelta, Is.EqualTo(new Vector2(256f, 256f)), "16 veces el sprite de 16 px.");

        var dialogue = All<WitchDialogueUI>().Single();
        Assert.That(dialogue.isActiveAndEnabled, Is.True);
        var next = All<Button>().Single(b => b.name == "Siguiente");
        var skip = All<Button>().Single(b => b.name == "Omitir");
        Assert.That(Caption(next), Is.EqualTo("SIGUIENTE"));
        Assert.That(Caption(skip), Is.EqualTo("OMITIR"));
        Assert.That(FieldOf(dialogue, "nextButton"), Is.SameAs(next));
        Assert.That(FieldOf(dialogue, "skipButton"), Is.SameAs(skip));
        Assert.That(FieldOf(dialogue, "dialogueText"), Is.SameAs(TextNamed("Diálogo")));
        Assert.That(next.gameObject.activeSelf || skip.gameObject.activeSelf, Is.False);

        var buttons = All<NavigationButton>();
        Assert.That(buttons.Length, Is.EqualTo(2));
        AssertButton(buttons, GameScene.Alquimia, "IR A LA MESA DE ALQUIMIA", navigator);
        AssertButton(buttons, GameScene.Bosque, "VOLVER AL BOSQUE", navigator);
        Assert.That(All<NewGameButton>(), Is.Empty);
    }

    [UnityTest]
    public IEnumerator Tienda_WithStage2Session_StartsWithSapAndSkipsToHint()
    {
        GameSessionData session = GameSession.StartNew();
        session.Progression.RecordVictory(1);
        session.CurrentDuel = 2;

        yield return Load("Assets/Scenes/Tienda.unity");

        Assert.That(TextNamed("Diálogo").text, Is.EqualTo(WitchDialogue.SaviaDesbloqueada));
        All<Button>().Single(b => b.name == "Omitir").onClick.Invoke();
        Assert.That(TextNamed("Diálogo").text, Is.EqualTo(WitchDialogue.PistaFaltaSavia));
    }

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
