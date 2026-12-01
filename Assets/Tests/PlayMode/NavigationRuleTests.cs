using System;
using System.Collections.Generic;
using NUnit.Framework;

[Category("Unit")]
public class NavigationRuleTests
{
    // Tabla esperada, escrita aparte de NavigationRule para no copiar su implementacion.
    private static readonly HashSet<(GameScene, GameScene)> ExpectedRoutes =
        new HashSet<(GameScene, GameScene)>
        {
            (GameScene.Bosque, GameScene.Tienda),
            (GameScene.Tienda, GameScene.Alquimia),
            (GameScene.Alquimia, GameScene.Tienda),
            (GameScene.Tienda, GameScene.Bosque)
        };

    // Rutas de final de partida: solo con la partida en Defeated o Completed.
    private static readonly HashSet<(GameScene, GameScene)> ExpectedEndRoutes =
        new HashSet<(GameScene, GameScene)>
        {
            (GameScene.Bosque, GameScene.Resultado),
            (GameScene.Resultado, GameScene.MainMenu)
        };

    private static bool IsFinished(DuelPhase phase) =>
        phase == DuelPhase.Defeated || phase == DuelPhase.Completed;

    private static GameScene[] AllScenes => (GameScene[])Enum.GetValues(typeof(GameScene));
    private static DuelPhase[] AllPhases => (DuelPhase[])Enum.GetValues(typeof(DuelPhase));

    [Test]
    public void Evaluate_FullTable_MatchesExpected()
    {
        int allowedCount = 0;
        foreach (bool hasSession in new[] { false, true })
        foreach (DuelPhase phase in AllPhases)
        foreach (GameScene origin in AllScenes)
        foreach (GameScene destination in AllScenes)
        {
            bool endRoute = ExpectedEndRoutes.Contains((origin, destination));
            bool phaseAllowed = endRoute ? IsFinished(phase) : phase == DuelPhase.Preparation;
            NavigationRejection expected =
                !hasSession ? NavigationRejection.SinPartida :
                !phaseAllowed ? NavigationRejection.FaseNoPermitida :
                !endRoute && !ExpectedRoutes.Contains((origin, destination)) ? NavigationRejection.RutaNoPermitida :
                NavigationRejection.Ninguno;

            NavigationResult result = NavigationRule.Evaluate(origin, destination, hasSession, phase);

            string label = $"sesion={hasSession} fase={phase} {origin}->{destination}";
            Assert.That(result.Allowed, Is.EqualTo(expected == NavigationRejection.Ninguno), label);
            Assert.That(result.Rejection, Is.EqualTo(expected), label);
            if (result.Allowed)
                allowedCount++;
        }

        // Cuatro rutas en Preparation y dos rutas de final en Defeated y en Completed.
        Assert.That(allowedCount, Is.EqualTo(8));
    }

    [TestCase(GameScene.Bosque, GameScene.Resultado)]
    [TestCase(GameScene.Resultado, GameScene.MainMenu)]
    public void Evaluate_EndRoute_OnlyInDefeatedOrCompleted(GameScene origin, GameScene destination)
    {
        foreach (DuelPhase phase in AllPhases)
        {
            NavigationResult result = NavigationRule.Evaluate(origin, destination, true, phase);
            bool expected = phase == DuelPhase.Defeated || phase == DuelPhase.Completed;

            Assert.That(result.Allowed, Is.EqualTo(expected), phase.ToString());
            Assert.That(result.Rejection, Is.EqualTo(expected
                ? NavigationRejection.Ninguno : NavigationRejection.FaseNoPermitida), phase.ToString());
        }

        // Sin partida tampoco: el primer motivo sigue siendo SinPartida.
        Assert.That(NavigationRule.Evaluate(origin, destination, false, DuelPhase.Defeated).Rejection,
            Is.EqualTo(NavigationRejection.SinPartida));
    }

    [TestCase(GameScene.Bosque, GameScene.Alquimia)]
    [TestCase(GameScene.Alquimia, GameScene.Bosque)]
    [TestCase(GameScene.MainMenu, GameScene.Bosque)]
    [TestCase(GameScene.Bosque, GameScene.MainMenu)]
    [TestCase(GameScene.Resultado, GameScene.Bosque)]
    [TestCase(GameScene.Tienda, GameScene.Tienda)]
    public void Evaluate_PairOutsideTable_IsRejectedEvenInPreparation(GameScene origin, GameScene destination)
    {
        NavigationResult result = NavigationRule.Evaluate(origin, destination, true, DuelPhase.Preparation);

        Assert.That(result.Allowed, Is.False);
        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.RutaNoPermitida));
    }

    [Test]
    public void EvaluateStart_FromMainMenuOrResultado()
    {
        foreach (GameScene origin in AllScenes)
        {
            NavigationResult result = NavigationRule.EvaluateStart(origin);
            bool expected = origin == GameScene.MainMenu || origin == GameScene.Resultado;

            Assert.That(result.Allowed, Is.EqualTo(expected), origin.ToString());
            Assert.That(result.Rejection, Is.EqualTo(expected
                ? NavigationRejection.Ninguno : NavigationRejection.OrigenNoPermitido), origin.ToString());
        }
    }

    [Test]
    public void DefaultResult_IsNotAllowed()
    {
        NavigationResult result = default;

        Assert.That(result.Allowed, Is.False);
    }

    [Test]
    public void Reject_WithoutReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => NavigationResult.Reject(NavigationRejection.Ninguno));
    }

    [Test]
    public void SceneNames_BosqueUsesSampleSceneConstant()
    {
        Assert.That(GameSceneNames.BosqueSceneName, Is.EqualTo("SampleScene"));
        Assert.That(GameSceneNames.GetSceneName(GameScene.Bosque), Is.EqualTo(GameSceneNames.BosqueSceneName));
    }

    [Test]
    public void SceneNames_AreUniqueAndRoundTrip()
    {
        var names = new HashSet<string>();
        foreach (GameScene scene in AllScenes)
        {
            string name = GameSceneNames.GetSceneName(scene);
            Assert.That(name, Is.Not.Null.And.Not.Empty, scene.ToString());
            Assert.That(names.Add(name), Is.True, $"Nombre repetido: {name}");
            Assert.That(GameSceneNames.TryGetScene(name, out GameScene parsed), Is.True, name);
            Assert.That(parsed, Is.EqualTo(scene));
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("InitTestScene")]
    [TestCase("samplescene")]
    public void SceneNames_UnknownName_IsNotAGameScene(string sceneName)
    {
        Assert.That(GameSceneNames.TryGetScene(sceneName, out _), Is.False);
        Assert.That(GameSceneNames.GetSceneName((GameScene)99), Is.Null);
    }
}
