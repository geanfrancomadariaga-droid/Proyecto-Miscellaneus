using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Sustituye solo la frontera con SceneManager para no destruir el Test Runner.
public class SceneNavigatorTestDouble : SceneNavigator
{
    public string ActiveSceneName = GameSceneNames.BosqueSceneName;
    public bool Available = true;
    public int Checks, Loads;
    public string LastLoaded;
    // Partida que existia en el momento de consultar; demuestra el orden de TryStartNewGame.
    public GameSessionData SessionAtCheck;

    protected override string GetActiveSceneName() => ActiveSceneName;

    protected override bool CanLoadScene(string sceneName)
    {
        Checks++;
        SessionAtCheck = GameSession.Current;
        return Available;
    }

    protected override void LoadScene(string sceneName)
    {
        Loads++;
        LastLoaded = sceneName;
    }

    public bool ActualAvailability(string sceneName) => base.CanLoadScene(sceneName);
}

[Category("Integration")]
public class SceneNavigatorTests
{
    private GameObject navigatorObject;
    private SceneNavigatorTestDouble navigator;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        // Un componente nuevo por prueba: isLoading y los contadores empiezan limpios.
        navigatorObject = new GameObject("SceneNavigatorTests");
        navigator = navigatorObject.AddComponent<SceneNavigatorTestDouble>();
    }

    [TearDown]
    public void TearDown()
    {
        GameSession.End();
        if (navigatorObject != null)
            Object.DestroyImmediate(navigatorObject);
    }

    [Test]
    public void TryGo_AllowedRoute_LoadsDestination()
    {
        GameSession.StartNew();

        NavigationResult result = navigator.TryGo(GameScene.Tienda);

        Assert.That(result.Allowed, Is.True);
        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo("Tienda"));
        Assert.That(navigator.IsLoading, Is.True);
    }

    [Test]
    public void TryGo_WithoutSession_RejectsEveryPair()
    {
        foreach (GameScene origin in (GameScene[])Enum.GetValues(typeof(GameScene)))
        foreach (GameScene destination in (GameScene[])Enum.GetValues(typeof(GameScene)))
        {
            navigator.ActiveSceneName = GameSceneNames.GetSceneName(origin);

            NavigationResult result = navigator.TryGo(destination);

            Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.SinPartida), $"{origin}->{destination}");
        }

        Assert.That(navigator.Checks, Is.EqualTo(0));
        Assert.That(navigator.Loads, Is.EqualTo(0));
        Assert.That(navigator.IsLoading, Is.False);
    }

    [TestCase(DuelPhase.Combat)]
    [TestCase(DuelPhase.Paused)]
    [TestCase(DuelPhase.Reward)]
    public void TryGo_OutsidePreparation_IsRejected(DuelPhase phase)
    {
        GameSession.StartNew().Phase = phase;

        NavigationResult result = navigator.TryGo(GameScene.Tienda);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.FaseNoPermitida));
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void TryGo_RouteOutsideTable_IsRejected()
    {
        GameSession.StartNew();

        NavigationResult result = navigator.TryGo(GameScene.Alquimia);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.RutaNoPermitida));
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void TryGo_UnknownActiveScene_IsRejected()
    {
        GameSession.StartNew();
        navigator.ActiveSceneName = "InitTestScene";

        NavigationResult result = navigator.TryGo(GameScene.Tienda);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.OrigenDesconocido));
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void TryGo_SceneNotLoadable_LogsErrorAndDoesNotLock()
    {
        GameSession.StartNew();
        navigator.Available = false;

        LogAssert.Expect(LogType.Error, ErrorFor("Tienda"));
        NavigationResult result = navigator.TryGo(GameScene.Tienda);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.EscenaNoDisponible));
        Assert.That(navigator.Loads, Is.EqualTo(0));
        Assert.That(navigator.IsLoading, Is.False);

        navigator.Available = true;
        Assert.That(navigator.TryGo(GameScene.Tienda).Allowed, Is.True);
    }

    [Test]
    public void TryGo_DoubleCallWhileLoading_SecondIsRejected()
    {
        GameSession.StartNew();
        Assert.That(navigator.TryGo(GameScene.Tienda).Allowed, Is.True);

        NavigationResult second = navigator.TryGo(GameScene.Tienda);

        Assert.That(second.Rejection, Is.EqualTo(NavigationRejection.CargaEnCurso));
        Assert.That(navigator.Checks, Is.EqualTo(1));
        Assert.That(navigator.Loads, Is.EqualTo(1));
    }

    [Test]
    public void TryStartNewGame_FromMainMenu_CreatesSessionInPreparationAndLoadsBosque()
    {
        navigator.ActiveSceneName = "MainMenu";

        NavigationResult result = navigator.TryStartNewGame();

        Assert.That(result.Allowed, Is.True);
        Assert.That(navigator.SessionAtCheck, Is.Null, "La escena se comprueba antes de crear la partida.");
        Assert.That(GameSession.HasSession, Is.True);
        Assert.That(GameSession.Current.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(navigator.LastLoaded, Is.EqualTo(GameSceneNames.BosqueSceneName));
        Assert.That(navigator.Loads, Is.EqualTo(1));
    }

    [Test]
    public void TryStartNewGame_SceneNotLoadable_DoesNotCreateSession()
    {
        navigator.ActiveSceneName = "MainMenu";
        navigator.Available = false;

        LogAssert.Expect(LogType.Error, ErrorFor(GameSceneNames.BosqueSceneName));
        NavigationResult result = navigator.TryStartNewGame();

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.EscenaNoDisponible));
        Assert.That(GameSession.HasSession, Is.False);
        Assert.That(navigator.Loads, Is.EqualTo(0));
        Assert.That(navigator.IsLoading, Is.False);
    }

    [Test]
    public void TryStartNewGame_SceneNotLoadable_KeepsExistingSession()
    {
        GameSessionData existing = GameSession.StartNew();
        navigator.ActiveSceneName = "MainMenu";
        navigator.Available = false;

        LogAssert.Expect(LogType.Error, ErrorFor(GameSceneNames.BosqueSceneName));
        navigator.TryStartNewGame();

        Assert.That(GameSession.Current, Is.SameAs(existing));
    }

    [Test]
    public void TryStartNewGame_ReplacesPreviousSession()
    {
        GameSessionData previous = GameSession.StartNew();
        previous.Phase = DuelPhase.Defeated;
        navigator.ActiveSceneName = "MainMenu";

        Assert.That(navigator.TryStartNewGame().Allowed, Is.True);

        Assert.That(navigator.SessionAtCheck, Is.SameAs(previous));
        Assert.That(GameSession.Current, Is.Not.SameAs(previous));
        Assert.That(GameSession.Current.Phase, Is.EqualTo(DuelPhase.Preparation));
    }

    [TestCase(DuelPhase.Defeated)]
    [TestCase(DuelPhase.Completed)]
    public void TryStartNewGame_FromResultado_StartsFreshGameAndLoadsBosque(DuelPhase finishedPhase)
    {
        // Partida terminada con progreso, ingredientes, cargas y vida guardada.
        GameSessionData previous = GameSession.StartNew();
        previous.CurrentDuel = 3;
        previous.Progression.RecordVictory(1);
        previous.Progression.RecordVictory(2);
        Assert.That(previous.Inventory.TryAdd(PotionEffect.Fuego, 2), Is.True);
        previous.PlayerHealth = 0;
        previous.Phase = finishedPhase;
        navigator.ActiveSceneName = "Resultado";

        NavigationResult result = navigator.TryStartNewGame();

        Assert.That(result.Allowed, Is.True);
        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo(GameSceneNames.BosqueSceneName));
        GameSessionData fresh = GameSession.Current;
        Assert.That(fresh, Is.Not.Null.And.Not.SameAs(previous));
        Assert.That(fresh.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(fresh.CurrentDuel, Is.EqualTo(1));
        Assert.That(fresh.Progression.SapUnlocked || fresh.Progression.DoubleUnlocked, Is.False);
        foreach (PotionEffect effect in Enum.GetValues(typeof(PotionEffect)))
            Assert.That(fresh.Inventory.GetQuantity(effect), Is.Zero, effect.ToString());
        // Sin vida guardada: al cargar el Bosque el jugador empieza con la vida maxima.
        Assert.That(fresh.PlayerHealth, Is.Null);
        Assert.That(fresh.StartingChargesGranted, Is.False);
    }

    [TestCase(DuelPhase.Defeated)]
    [TestCase(DuelPhase.Completed)]
    public void TryGo_BosqueToResultado_WhenGameIsFinished(DuelPhase phase)
    {
        GameSession.StartNew().Phase = phase;

        NavigationResult result = navigator.TryGo(GameScene.Resultado);

        Assert.That(result.Allowed, Is.True);
        Assert.That(navigator.LastLoaded, Is.EqualTo("Resultado"));
    }

    [Test]
    public void TryGo_BosqueToResultado_InPreparation_IsRejected()
    {
        GameSession.StartNew();

        NavigationResult result = navigator.TryGo(GameScene.Resultado);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.FaseNoPermitida));
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void TryGo_ResultadoToMainMenu_KeepsSession()
    {
        GameSessionData finished = GameSession.StartNew();
        finished.Phase = DuelPhase.Defeated;
        navigator.ActiveSceneName = "Resultado";

        NavigationResult result = navigator.TryGo(GameScene.MainMenu);

        Assert.That(result.Allowed, Is.True);
        Assert.That(navigator.LastLoaded, Is.EqualTo("MainMenu"));
        // MENU no termina la partida: JUGAR la reemplaza con StartNew.
        Assert.That(GameSession.Current, Is.SameAs(finished));
    }

    [TestCase(GameScene.Bosque)]
    [TestCase(GameScene.Tienda)]
    [TestCase(GameScene.Alquimia)]
    public void TryStartNewGame_OutsideMainMenu_IsRejectedWithoutSession(GameScene origin)
    {
        navigator.ActiveSceneName = GameSceneNames.GetSceneName(origin);

        NavigationResult result = navigator.TryStartNewGame();

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.OrigenNoPermitido));
        Assert.That(GameSession.HasSession, Is.False);
        Assert.That(navigator.Checks, Is.EqualTo(0));
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }

    [Test]
    public void TryStartNewGame_UnknownActiveScene_IsRejected()
    {
        navigator.ActiveSceneName = "InitTestScene";

        NavigationResult result = navigator.TryStartNewGame();

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.OrigenDesconocido));
        Assert.That(GameSession.HasSession, Is.False);
    }

    [Test]
    public void TryStartNewGame_DoubleCallWhileLoading_KeepsFirstSession()
    {
        navigator.ActiveSceneName = "MainMenu";
        Assert.That(navigator.TryStartNewGame().Allowed, Is.True);
        GameSessionData first = GameSession.Current;

        NavigationResult second = navigator.TryStartNewGame();

        Assert.That(second.Rejection, Is.EqualTo(NavigationRejection.CargaEnCurso));
        Assert.That(GameSession.Current, Is.SameAs(first));
        Assert.That(navigator.Loads, Is.EqualTo(1));
    }

    [Test]
    public void TryGo_WhileStartNewGameIsLoading_IsRejected()
    {
        navigator.ActiveSceneName = "MainMenu";
        Assert.That(navigator.TryStartNewGame().Allowed, Is.True);

        NavigationResult result = navigator.TryGo(GameScene.Tienda);

        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.CargaEnCurso));
        Assert.That(navigator.Loads, Is.EqualTo(1));
    }

    [Test]
    public void ActualAvailability_AcceptsBosqueAndRejectsInvalidNames()
    {
        Assert.That(navigator.ActualAvailability(GameSceneNames.BosqueSceneName), Is.True,
            "Se esperaba SampleScene habilitada en la lista de escenas.");
        Assert.That(navigator.ActualAvailability(null), Is.False);
        Assert.That(navigator.ActualAvailability(""), Is.False);
        Assert.That(navigator.ActualAvailability("EscenaQueNoExiste"), Is.False);
    }

    private static string ErrorFor(string sceneName) =>
        $"SceneNavigator: no se puede cargar la escena '{sceneName}'. Incluyela y " +
        "habilitala en la Scene List del Build Profile activo o en su lista compartida.";
}
