using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Marca del rival de la escena guardada (SampleScene), con partida.
[Category("Integration")]
public class RivalMarkerTests : SampleDuelTestFixture
{
    private RivalMarker marker;

    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [SetUp]
    public void FindMarker()
    {
        marker = All<RivalMarker>().Single();
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void Preparation_MarkerVisible_WithoutBeingPrepared()
    {
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(sequence.CanBeginDuel, Is.False);

        Assert.That(marker.Visible, Is.True);
    }

    [Test]
    public void MarkerHidesDuringDuel_AndReturnsForNextRival()
    {
        ReachCombat(1);
        Assert.That(marker.Visible, Is.False, "Combat");
        sequence.Pause();
        Assert.That(marker.Visible, Is.False, "Paused");
        sequence.Resume();
        DefeatOpponent();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Reward));
        Assert.That(marker.Visible, Is.False, "Reward");

        sequence.ContinueToPreparation();

        Assert.That(sequence.CurrentDuel, Is.EqualTo(2));
        Assert.That(marker.Visible, Is.True, "Preparation del duelo 2");
    }

    [Test]
    public void Completed_NoDuelLeft_MarkerHidden()
    {
        ReachCombat(3);
        DefeatOpponent();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Completed));
        Assert.That(marker.Visible, Is.False);
    }

    [Test]
    public void Defeated_MarkerHidden()
    {
        ReachCombat(1);
        player.TakeDamage(player.MaxHealth);

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Defeated));
        Assert.That(marker.Visible, Is.False);
    }

    [Test]
    public void MissingSequence_LogsErrorAndDisables()
    {
        var markerObject = new GameObject("Marca sin secuencia");
        markerObject.SetActive(false);
        var invalid = markerObject.AddComponent<RivalMarker>();

        LogAssert.Expect(LogType.Error, "RivalMarker: asigna Sequence en el Inspector. El componente se desactivara.");
        markerObject.SetActive(true);

        Assert.That(invalid.enabled, Is.False);
        Assert.That(invalid.Visible, Is.False);
    }
}

// Sin partida, el Bosque empieza en Menu: la marca aparece al iniciar.
[Category("Integration")]
public class RivalMarkerNoSessionTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        return base.LoadAdditive(index);
    }

    [Test]
    public void Menu_HiddenUntilGameBegins()
    {
        var marker = All<RivalMarker>().Single();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Menu));
        Assert.That(marker.Visible, Is.False);

        sequence.BeginGame();

        Assert.That(marker.Visible, Is.True);
    }
}
