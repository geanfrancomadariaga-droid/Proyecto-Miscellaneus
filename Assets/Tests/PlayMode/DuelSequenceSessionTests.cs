using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Con partida: se crea justo antes de cargar SampleScene, para que el Awake
// del controlador la capture igual que en una carga de escena real.
[Category("Integration")]
public class DuelSequenceSessionTests : SampleDuelTestFixture
{
    private GameSessionData session;
    // True mientras se simula volver al Bosque con la misma partida.
    private bool reusingSession;

    protected override AsyncOperation LoadAdditive(int index)
    {
        if (!reusingSession)
            session = GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        reusingSession = false;
        GameSession.End();
    }

    [Test]
    public void AfterLoad_StartsInSessionPreparation()
    {
        // Con partida no se pasa por Menu: se empieza en la fase de la partida.
        AssertMirrored(DuelPhase.Preparation);
        Assert.That(sequence.CurrentDuel, Is.EqualTo(1));
        Assert.That(session.CurrentDuel, Is.EqualTo(1));
        AssertOpponents(0);
    }

    [UnityTest]
    public IEnumerator AfterFirstVictory_ReloadContinuesAtDuelTwo()
    {
        ReachCombat(1);
        DefeatOpponent();
        sequence.ContinueToPreparation();
        Assert.That(session.CurrentDuel, Is.EqualTo(2));

        yield return ReloadWithSameSession();

        AssertMirrored(DuelPhase.Preparation);
        Assert.That(sequence.CurrentDuel, Is.EqualTo(2));
        Assert.That(sequence.SapUnlocked, Is.True);
        Assert.That(sequence.DoubleUnlocked, Is.False);
        Assert.That(SapPickups().All(p => p.gameObject.activeSelf), Is.True);
        AssertOpponents(0); // Rival 1 (ya vencido) y los demas, desactivados.
        Assert.That(sequence.CanBeginDuel, Is.False, "Hay que elaborar Savia antes del duelo 2.");

        crafting.NextEffect();
        crafting.NextEffect();
        crafting.CraftSelectedFormula(); // Bomba + Savia
        sequence.BeginDuel();
        AssertMirrored(DuelPhase.Combat);
        AssertOpponents(2);
        DefeatOpponent();

        AssertMirrored(DuelPhase.Reward);
        Assert.That(sequence.CurrentDuel, Is.EqualTo(2));
        Assert.That(sequence.DoubleUnlocked, Is.True);
    }

    [UnityTest]
    public IEnumerator AfterSecondVictory_ReloadKeepsDoubleAndPreparedCraft()
    {
        ReachCombat(2);
        DefeatOpponent();
        sequence.ContinueToPreparation();
        crafting.NextEffect();
        crafting.NextEffect();
        crafting.ToggleModifier();
        crafting.CraftSelectedFormula(); // Bomba + Escarcha + Doble
        Assert.That(sequence.CanBeginDuel, Is.True);

        yield return ReloadWithSameSession();

        AssertMirrored(DuelPhase.Preparation);
        Assert.That(sequence.CurrentDuel, Is.EqualTo(3));
        Assert.That(sequence.SapUnlocked && sequence.DoubleUnlocked, Is.True);
        AssertOpponents(0);
        // Prepared vive en el progreso de la partida: no hay que volver a elaborar.
        Assert.That(sequence.CanBeginDuel, Is.True);

        sequence.BeginDuel();
        AssertOpponents(3);
        DefeatOpponent();

        AssertMirrored(DuelPhase.Completed);
    }

    [UnityTest]
    public IEnumerator UnexpectedSessionPhase_WarnsAndStartsInPreparation()
    {
        session.Phase = DuelPhase.Reward;

        LogAssert.Expect(LogType.Warning,
            "DuelSequenceController: la partida trae la fase Reward al cargar; se usa Preparation.");
        yield return ReloadWithSameSession();

        AssertMirrored(DuelPhase.Preparation);
    }

    [Test]
    public void RestartCompletedGame_WithSession_StartsNewGameBeforeReload()
    {
        ReachCombat(3);
        DefeatOpponent();
        AssertMirrored(DuelPhase.Completed);
        GameSessionData finished = session;
        int reloads = 0, requestedIndex = -1;
        GameSessionData currentAtReload = null;
        typeof(DuelSequenceController).GetField("reloadScene", Private).SetValue(sequence,
            (Action<int>)(index =>
            {
                reloads++;
                requestedIndex = index;
                currentAtReload = GameSession.Current;
            }));

        sequence.RestartCompletedGame();
        sequence.RestartCompletedGame(); // La recarga tarda un frame: se ignora.

        Assert.That(reloads, Is.EqualTo(1));
        Assert.That(requestedIndex, Is.EqualTo(sample.buildIndex));
        Assert.That(GameSession.Current, Is.Not.Null.And.Not.SameAs(finished));
        Assert.That(currentAtReload, Is.SameAs(GameSession.Current), "StartNew ocurre antes de recargar.");
        Assert.That(GameSession.Current.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(GameSession.Current.CurrentDuel, Is.EqualTo(1));
        Assert.That(GameSession.Current.Progression.SapUnlocked, Is.False);
        Assert.That(finished.Phase, Is.EqualTo(DuelPhase.Completed));
    }

    [Test]
    public void DefeatWithSession_ContinueGoesToResultado()
    {
        SceneNavigatorTestDouble navigator = ReplaceNavigator();
        ReachCombat(1);

        player.TakeDamage(player.MaxHealth);
        AssertMirrored(DuelPhase.Defeated);
        var retry = Named<Button>("RetryButton");
        Assert.That(retry.GetComponentInChildren<Text>(true).text, Is.EqualTo("CONTINUAR"));
        Click("RetryButton");

        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo("Resultado"));
        Assert.That(GameSession.Current, Is.SameAs(session), "Resultado lee la partida terminada.");
    }

    [Test]
    public void CompletedWithSession_ContinueGoesToResultado()
    {
        SceneNavigatorTestDouble navigator = ReplaceNavigator();
        ReachCombat(3);

        DefeatOpponent();
        AssertMirrored(DuelPhase.Completed);
        var action = Named<Button>("Acción de partida");
        Assert.That(action.GetComponentInChildren<Text>(true).text, Is.EqualTo("CONTINUAR"));
        Click("Acción de partida");

        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo("Resultado"));
        Assert.That(GameSession.Current, Is.SameAs(session));
        Assert.That(session.Phase, Is.EqualTo(DuelPhase.Completed));
    }

    // La escena guardada enlaza el Navegador real en las dos UI; se comprueba y se sustituye
    // por el doble, que no carga escenas (cargar Resultado descargaria el Test Runner).
    private SceneNavigatorTestDouble ReplaceNavigator()
    {
        SceneNavigator real = All<SceneNavigator>().Single();
        var fake = new GameObject("Navegador de prueba").AddComponent<SceneNavigatorTestDouble>();
        SceneManager.MoveGameObjectToScene(fake.gameObject, sample);
        foreach (Component ui in new Component[] { All<DefeatScreenUI>().Single(), All<DuelFlowUI>().Single() })
        {
            var field = ui.GetType().GetField("navigator", Private);
            Assert.That(field.GetValue(ui), Is.SameAs(real), $"{ui.GetType().Name}.navigator");
            field.SetValue(ui, fake);
        }
        return fake;
    }

    // Simula salir del Bosque y volver: se descarga la copia y se carga otra con la misma partida.
    private IEnumerator ReloadWithSameSession()
    {
        SceneManager.SetActiveScene(original);
        yield return SceneManager.UnloadSceneAsync(sample);
        reusingSession = true;
        yield return LoadCopy(SceneUtility.GetBuildIndexByScenePath(ScenePath));
        reusingSession = false;
    }

    // Tres puntos de Savia (mapa M2): se comprueban todos.
    private IngredientPickup[] SapPickups()
    {
        var sap = All<IngredientPickup>().Where(p => p.Ingredient == PotionEffect.Savia).ToArray();
        Assert.That(sap, Is.Not.Empty);
        return sap;
    }

    [Test]
    public void EveryTransition_IsMirroredInSession()
    {
        Supply();
        sequence.BeginGame();
        AssertMirrored(DuelPhase.Preparation);
        crafting.CraftFireBomb();
        sequence.BeginDuel();
        AssertMirrored(DuelPhase.Combat);
        sequence.Pause();
        AssertMirrored(DuelPhase.Paused);
        sequence.Resume();
        AssertMirrored(DuelPhase.Combat);
        DefeatOpponent();
        AssertMirrored(DuelPhase.Reward);

        sequence.ContinueToPreparation();
        AssertMirrored(DuelPhase.Preparation);
        crafting.NextEffect();
        crafting.NextEffect();
        crafting.CraftSelectedFormula(); // Bomba + Savia
        sequence.BeginDuel();
        AssertMirrored(DuelPhase.Combat);
        DefeatOpponent();
        AssertMirrored(DuelPhase.Reward);

        sequence.ContinueToPreparation();
        crafting.NextEffect();
        crafting.NextEffect();
        crafting.ToggleModifier();
        crafting.CraftSelectedFormula(); // Bomba + Escarcha + Doble
        sequence.BeginDuel();
        Assert.That(sequence.CurrentDuel, Is.EqualTo(3));
        AssertMirrored(DuelPhase.Combat);
        DefeatOpponent();
        AssertMirrored(DuelPhase.Completed);
    }

    [Test]
    public void PlayerDefeat_IsMirroredInSession()
    {
        ReachCombat(1);
        AssertMirrored(DuelPhase.Combat);

        player.TakeDamage(player.MaxHealth);

        AssertMirrored(DuelPhase.Defeated);
    }

    [Test]
    public void DefeatWhilePaused_IsMirroredInSession()
    {
        ReachCombat(1);
        sequence.Pause();
        AssertMirrored(DuelPhase.Paused);

        player.TakeDamage(player.MaxHealth);

        AssertMirrored(DuelPhase.Defeated);
    }

    [Test]
    public void DisabledWhilePaused_SessionReturnsToCombat()
    {
        ReachCombat(1);
        sequence.Pause();

        // OnDisable restaura el reloj y vuelve a Combat sin notificar.
        sequence.enabled = false;

        AssertMirrored(DuelPhase.Combat);
    }

    [Test]
    public void StartNewMidway_DoesNotWriteNewSession()
    {
        GameSessionData captured = session;
        Supply();
        sequence.BeginGame();
        crafting.CraftFireBomb();

        GameSessionData replacement = GameSession.StartNew();
        sequence.BeginDuel();
        sequence.Pause();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Paused));
        Assert.That(replacement.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(replacement.DuelActive, Is.False);
        // La partida antigua conserva la ultima fase escrita antes del reemplazo.
        Assert.That(captured.Phase, Is.EqualTo(DuelPhase.Preparation));
    }

    [Test]
    public void EndMidway_DoesNotWriteCapturedSession()
    {
        GameSessionData captured = session;
        Supply();
        sequence.BeginGame();
        crafting.CraftFireBomb();

        GameSession.End();
        sequence.BeginDuel();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        Assert.That(captured.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(GameSession.HasSession, Is.False);
    }

    private void AssertMirrored(DuelPhase expected)
    {
        bool duelActive = expected == DuelPhase.Combat || expected == DuelPhase.Paused;
        Assert.That(sequence.Phase, Is.EqualTo(expected), "Fase del controlador");
        Assert.That(session.Phase, Is.EqualTo(expected), "Fase de la partida");
        Assert.That(session.DuelActive, Is.EqualTo(duelActive), $"DuelActive en {expected}");
    }
}

// Sin partida: el controlador funciona como siempre y no crea ninguna.
[Category("Integration")]
public class DuelSequenceNoSessionTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void WithoutSession_TransitionsWorkAndNoSessionAppears()
    {
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Menu));

        ReachCombat(1);
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        sequence.Pause();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Paused));
        sequence.Resume();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        DefeatOpponent();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Reward));

        Assert.That(GameSession.HasSession, Is.False);
    }
}
