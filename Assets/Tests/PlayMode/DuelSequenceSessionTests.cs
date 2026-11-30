using NUnit.Framework;
using UnityEngine;

// Con partida: se crea justo antes de cargar SampleScene, para que el Awake
// del controlador la capture igual que en una carga de escena real.
[Category("Integration")]
public class DuelSequenceSessionTests : SampleDuelTestFixture
{
    private GameSessionData session;

    protected override AsyncOperation LoadAdditive(int index)
    {
        session = GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void AfterLoad_SessionReceivesMenu()
    {
        // Hasta T7 el controlador empieza en Menu y lo copia en la partida.
        AssertMirrored(DuelPhase.Menu);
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
