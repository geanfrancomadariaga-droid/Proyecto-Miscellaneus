using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

[Category("Unit")]
public class EnemyThrowCycleTests
{
    private EnemyThrowCycle cycle;
    private List<string> events;

    [SetUp]
    public void SetUp()
    {
        cycle = new EnemyThrowCycle();
        events = new List<string>();
        cycle.Locked += () => events.Add("Locked");
        cycle.Launched += () => events.Add("Launched");
        cycle.Impacted += () => events.Add("Impacted");
    }

    // Seguimiento 0,3 s, aviso 0,6 s y vuelo 0,3 s (duelo 1).
    private void Begin() =>
        Assert.That(cycle.Begin(PotionEffect.Fuego, Vector2.zero, .3f, .6f, .3f), Is.True);

    [Test]
    public void Phases_InOrder_WithTheirDurations()
    {
        Begin();
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Tracking));

        cycle.Advance(.29f);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Tracking));
        cycle.Advance(.02f);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Warning));
        Assert.That(events, Is.EqualTo(new[] { "Locked" }));

        cycle.Advance(.58f);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Warning));
        cycle.Advance(.02f);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Flight));

        cycle.Advance(.15f);
        Assert.That(cycle.FlightProgress, Is.EqualTo(.5f).Within(.05f));
        cycle.Advance(.2f);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(events, Is.EqualTo(new[] { "Locked", "Launched", "Impacted" }));
    }

    [Test]
    public void Target_FollowsDuringTracking_ThenStaysFixed()
    {
        Begin();
        cycle.Follow(new Vector2(1f, 0f));
        Assert.That(cycle.Target, Is.EqualTo(new Vector2(1f, 0f)));

        cycle.Advance(.31f); // fijado
        cycle.Follow(new Vector2(5f, 5f));

        Assert.That(cycle.Target, Is.EqualTo(new Vector2(1f, 0f)));
    }

    [Test]
    public void HugeStep_GoesThroughAllPhasesInOrder_ImpactOnce()
    {
        Begin();

        cycle.Advance(100f);
        cycle.Advance(100f);

        Assert.That(events, Is.EqualTo(new[] { "Locked", "Launched", "Impacted" }));
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
    }

    [Test]
    public void CancelPreparation_InTrackingOrWarning_NoImpact()
    {
        Begin();
        Assert.That(cycle.CancelPreparation(), Is.True);
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Idle));

        Begin();
        cycle.Advance(.5f); // aviso
        Assert.That(cycle.CancelPreparation(), Is.True);
        cycle.Advance(5f);

        Assert.That(events, Is.EqualTo(new[] { "Locked" }), "Ni lanzamiento ni impacto.");
    }

    [Test]
    public void CancelPreparation_DoesNotStopAFlight()
    {
        Begin();
        cycle.Advance(1f); // en vuelo

        Assert.That(cycle.CancelPreparation(), Is.False);
        cycle.Advance(1f);

        Assert.That(events, Does.Contain("Impacted"));
    }

    [Test]
    public void CancelAll_StopsTheFlightToo()
    {
        Begin();
        cycle.Advance(1f); // en vuelo

        cycle.CancelAll();
        cycle.Advance(5f);

        Assert.That(events, Does.Not.Contain("Impacted"));
        Assert.That(cycle.Current, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
    }

    [Test]
    public void Begin_WhileBusy_IsRejected()
    {
        Begin();

        Assert.That(cycle.Begin(PotionEffect.Fuego, Vector2.one, .3f, .6f, .3f), Is.False);
        Assert.That(cycle.Target, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void ZeroDurations_ImpactInFirstAdvance()
    {
        cycle.Begin(PotionEffect.Fuego, Vector2.zero, 0f, 0f, 0f);

        cycle.Advance(0f);

        Assert.That(events, Is.EqualTo(new[] { "Locked", "Launched", "Impacted" }));
    }
}
