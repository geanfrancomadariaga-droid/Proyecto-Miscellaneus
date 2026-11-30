using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Usa SceneNavigatorTestDouble (SceneNavigatorTests.cs): no carga escenas reales.
[Category("Integration")]
public class NavigationButtonTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject navigatorObject, buttonObject;
    private SceneNavigatorTestDouble navigator;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        navigatorObject = new GameObject("NavigationButtonTests Navigator");
        navigator = navigatorObject.AddComponent<SceneNavigatorTestDouble>();
    }

    [TearDown]
    public void TearDown()
    {
        GameSession.End();
        if (buttonObject != null) Object.DestroyImmediate(buttonObject);
        if (navigatorObject != null) Object.DestroyImmediate(navigatorObject);
    }

    [Test]
    public void WithSession_FromTienda_ClickLoadsAlquimiaOnce()
    {
        GameSession.StartNew();
        navigator.ActiveSceneName = "Tienda";
        Button button = CreateNavigationButton(GameScene.Alquimia, out _);

        button.onClick.Invoke();
        button.onClick.Invoke(); // Doble clic: la segunda pulsacion se ignora sin avisar.

        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo("Alquimia"));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void WithoutSession_ClickWarnsAndDoesNotLoad()
    {
        navigator.ActiveSceneName = "Tienda";
        Button button = CreateNavigationButton(GameScene.Alquimia, out _);

        LogAssert.Expect(LogType.Warning, "NavigationButton: no se puede ir a Alquimia (SinPartida). " +
            "Abre MainMenu y pulsa JUGAR para empezar una partida.");
        button.onClick.Invoke();

        Assert.That(navigator.Loads, Is.EqualTo(0));
        Assert.That(GameSession.HasSession, Is.False);
    }

    [Test]
    public void RouteNotAllowed_ClickWarnsAndDoesNotLoad()
    {
        GameSession.StartNew();
        navigator.ActiveSceneName = GameSceneNames.BosqueSceneName;
        Button button = CreateNavigationButton(GameScene.Alquimia, out _);

        LogAssert.Expect(LogType.Warning, "NavigationButton: no se puede ir a Alquimia (RutaNoPermitida).");
        button.onClick.Invoke();

        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void SceneNotLoadable_OnlyNavigatorErrorIsLogged()
    {
        GameSession.StartNew();
        navigator.ActiveSceneName = "Tienda";
        navigator.Available = false;
        Button button = CreateNavigationButton(GameScene.Alquimia, out _);

        LogAssert.Expect(LogType.Error, "SceneNavigator: no se puede cargar la escena 'Alquimia'. Incluyela y " +
            "habilitala en la Scene List del Build Profile activo o en su lista compartida.");
        button.onClick.Invoke();

        Assert.That(navigator.Loads, Is.EqualTo(0));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void DisabledButton_DoesNotNavigate()
    {
        GameSession.StartNew();
        navigator.ActiveSceneName = "Tienda";
        Button button = CreateNavigationButton(GameScene.Alquimia, out NavigationButton navigation);

        navigation.enabled = false;
        button.onClick.Invoke();

        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void NavigationButton_MissingNavigator_LogsErrorAndDisables()
    {
        LogAssert.Expect(LogType.Error,
            "NavigationButton: asigna Navigator en el Inspector. El componente se desactivara.");
        CreateNavigationButton(GameScene.Tienda, out NavigationButton navigation, withNavigator: false);

        Assert.That(navigation.enabled, Is.False);
    }

    [Test]
    public void NewGame_FromMainMenu_CreatesSessionAndLoadsBosque()
    {
        navigator.ActiveSceneName = "MainMenu";
        Button button = CreateNewGameButton(out _);

        button.onClick.Invoke();

        Assert.That(GameSession.HasSession, Is.True);
        Assert.That(GameSession.Current.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(navigator.LastLoaded, Is.EqualTo(GameSceneNames.BosqueSceneName));
        Assert.That(navigator.Loads, Is.EqualTo(1));
    }

    [Test]
    public void NewGame_OutsideMainMenu_WarnsWithoutSession()
    {
        navigator.ActiveSceneName = "Tienda";
        Button button = CreateNewGameButton(out _);

        LogAssert.Expect(LogType.Warning,
            "NewGameButton: no se puede empezar una partida (OrigenNoPermitido). Solo se puede desde MainMenu.");
        button.onClick.Invoke();

        Assert.That(GameSession.HasSession, Is.False);
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void NewGame_DoubleClick_KeepsFirstSession()
    {
        navigator.ActiveSceneName = "MainMenu";
        Button button = CreateNewGameButton(out _);

        button.onClick.Invoke();
        GameSessionData first = GameSession.Current;
        button.onClick.Invoke();

        Assert.That(GameSession.Current, Is.SameAs(first));
        Assert.That(navigator.Loads, Is.EqualTo(1));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void NewGameButton_MissingNavigator_LogsErrorAndDisables()
    {
        LogAssert.Expect(LogType.Error,
            "NewGameButton: asigna Navigator en el Inspector. El componente se desactivara.");
        CreateNewGameButton(out NewGameButton newGame, withNavigator: false);

        Assert.That(newGame.enabled, Is.False);
    }

    private Button CreateNavigationButton(GameScene destination, out NavigationButton navigation,
        bool withNavigator = true)
    {
        buttonObject = new GameObject("Boton de viaje");
        buttonObject.SetActive(false);
        Button button = buttonObject.AddComponent<Button>();
        navigation = buttonObject.AddComponent<NavigationButton>();
        typeof(NavigationButton).GetField("navigator", Private).SetValue(navigation, withNavigator ? navigator : null);
        typeof(NavigationButton).GetField("destination", Private).SetValue(navigation, destination);
        buttonObject.SetActive(true);
        return button;
    }

    private Button CreateNewGameButton(out NewGameButton newGame, bool withNavigator = true)
    {
        buttonObject = new GameObject("Boton JUGAR");
        buttonObject.SetActive(false);
        Button button = buttonObject.AddComponent<Button>();
        newGame = buttonObject.AddComponent<NewGameButton>();
        typeof(NewGameButton).GetField("navigator", Private).SetValue(newGame, withNavigator ? navigator : null);
        buttonObject.SetActive(true);
        return button;
    }
}
