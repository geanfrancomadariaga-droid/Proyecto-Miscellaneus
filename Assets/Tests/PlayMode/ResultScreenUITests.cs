using NUnit.Framework;

[Category("Unit")]
public class ResultScreenUITests
{
    [Test]
    public void MessageFor_Defeated_ShowsDefeatAndDuel()
    {
        var session = new GameSessionData { Phase = DuelPhase.Defeated, CurrentDuel = 3 };

        ResultScreenUI.MessageFor(session, out string title, out string detail);

        Assert.That(title, Is.EqualTo("DERROTA"));
        Assert.That(detail, Is.EqualTo("Has caído en el duelo 3."));
        Assert.That(ResultScreenUI.IsFinished(session), Is.True);
    }

    [Test]
    public void MessageFor_Completed_ShowsVictory()
    {
        var session = new GameSessionData { Phase = DuelPhase.Completed, CurrentDuel = 3 };

        ResultScreenUI.MessageFor(session, out string title, out string detail);

        Assert.That(title, Is.EqualTo("VICTORIA"));
        Assert.That(detail, Is.EqualTo("Has ganado los tres duelos."));
        Assert.That(ResultScreenUI.IsFinished(session), Is.True);
    }

    [TestCase(DuelPhase.Menu)]
    [TestCase(DuelPhase.Preparation)]
    [TestCase(DuelPhase.Combat)]
    [TestCase(DuelPhase.Reward)]
    [TestCase(DuelPhase.Paused)]
    public void MessageFor_UnfinishedPhase_IsNeutral(DuelPhase phase)
    {
        var session = new GameSessionData { Phase = phase };

        ResultScreenUI.MessageFor(session, out string title, out string detail);

        Assert.That(title, Is.EqualTo("RESULTADO"));
        Assert.That(detail, Is.EqualTo("No hay una partida terminada."));
        Assert.That(ResultScreenUI.IsFinished(session), Is.False);
    }

    [Test]
    public void MessageFor_NoSession_IsNeutral()
    {
        ResultScreenUI.MessageFor(null, out string title, out _);

        Assert.That(title, Is.EqualTo("RESULTADO"));
        Assert.That(ResultScreenUI.IsFinished(null), Is.False);
    }
}
