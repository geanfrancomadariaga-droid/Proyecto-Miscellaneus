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
            NavigationRejection expected =
                !hasSession ? NavigationRejection.SinPartida :
                phase != DuelPhase.Preparation ? NavigationRejection.FaseNoPermitida :
                !ExpectedRoutes.Contains((origin, destination)) ? NavigationRejection.RutaNoPermitida :
                NavigationRejection.Ninguno;

            NavigationResult result = NavigationRule.Evaluate(origin, destination, hasSession, phase);

            string label = $"sesion={hasSession} fase={phase} {origin}->{destination}";
            Assert.That(result.Allowed, Is.EqualTo(expected == NavigationRejection.Ninguno), label);
            Assert.That(result.Rejection, Is.EqualTo(expected), label);
            if (result.Allowed)
                allowedCount++;
        }

        // Solo las cuatro rutas, con partida y en Preparation.
        Assert.That(allowedCount, Is.EqualTo(4));
    }

    [TestCase(GameScene.Bosque, GameScene.Alquimia)]
    [TestCase(GameScene.Alquimia, GameScene.Bosque)]
    [TestCase(GameScene.MainMenu, GameScene.Bosque)]
    [TestCase(GameScene.Bosque, GameScene.MainMenu)]
    [TestCase(GameScene.Resultado, GameScene.Bosque)]
    [TestCase(GameScene.Bosque, GameScene.Resultado)]
    [TestCase(GameScene.Tienda, GameScene.Tienda)]
    public void Evaluate_PairOutsideTable_IsRejectedEvenInPreparation(GameScene origin, GameScene destination)
    {
        NavigationResult result = NavigationRule.Evaluate(origin, destination, true, DuelPhase.Preparation);

        Assert.That(result.Allowed, Is.False);
        Assert.That(result.Rejection, Is.EqualTo(NavigationRejection.RutaNoPermitida));
    }

    [Test]
    public void EvaluateStart_OnlyFromMainMenu()
    {
        foreach (GameScene origin in AllScenes)
        {
            NavigationResult result = NavigationRule.EvaluateStart(origin);
            bool expected = origin == GameScene.MainMenu;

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
