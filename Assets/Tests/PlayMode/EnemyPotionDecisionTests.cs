using NUnit.Framework;

[Category("Unit")]
public class EnemyPotionDecisionTests
{
    private static EnemyPotionContext Ready(EnemyCombatState.Mode mode = EnemyCombatState.Mode.AtaqueConPociones) =>
        new EnemyPotionContext
        {
            Mode = mode, PlayerInOuterRange = true, Busy = false,
            SharedCooldownRemaining = 0f, PreparationSeconds = .9f
        };

    [Test]
    public void PotionMode_InRange_CooldownDone_ThrowsFire()
    {
        Assert.That(EnemyPotionDecision.Decide(Ready()), Is.EqualTo(EnemyPotionAction.Fuego));
    }

    [TestCase(EnemyCombatState.Mode.DueloCercano)]
    [TestCase(EnemyCombatState.Mode.PersecucionFrenetica)]
    public void NeverThrowsOutsidePotionMode(EnemyCombatState.Mode mode)
    {
        Assert.That(EnemyPotionDecision.Decide(Ready(mode)), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [Test]
    public void OutOfRange_DoesNotThrow()
    {
        var context = Ready();
        context.PlayerInOuterRange = false;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [Test]
    public void Busy_NeverTwoMagicActions()
    {
        var context = Ready();
        context.Busy = true;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [TestCase(.91f, EnemyPotionAction.Ninguna)]
    [TestCase(.9f, EnemyPotionAction.Fuego)]
    [TestCase(.5f, EnemyPotionAction.Fuego)]
    public void Cooldown_PreparationStartsWhenTheRestFitsBeforeLaunch(float remaining, EnemyPotionAction expected)
    {
        var context = Ready();
        context.SharedCooldownRemaining = remaining;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(expected));
    }

    // ---- Escarcha (T21b) ----

    private static EnemyPotionContext FrostReady()
    {
        var context = Ready();
        context.FrostAvailable = true;
        return context;
    }

    [Test]
    public void FrostAvailable_PlayerNotSlowed_FrostCooldownDone_ThrowsFrost()
    {
        Assert.That(EnemyPotionDecision.Decide(FrostReady()), Is.EqualTo(EnemyPotionAction.Escarcha));
    }

    [Test]
    public void PlayerAlreadySlowed_ThrowsFire()
    {
        var context = FrostReady();
        context.PlayerSlowed = true;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Fuego));
    }

    [TestCase(.91f, EnemyPotionAction.Fuego)]
    [TestCase(.9f, EnemyPotionAction.Escarcha)]
    public void FrostOwnCooldown_FallsBackToFire(float frostRemaining, EnemyPotionAction expected)
    {
        var context = FrostReady();
        context.FrostCooldownRemaining = frostRemaining;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(expected));
    }

    [Test]
    public void FrostNotAvailable_Duel1_ThrowsFire()
    {
        Assert.That(EnemyPotionDecision.Decide(Ready()), Is.EqualTo(EnemyPotionAction.Fuego));
    }

    [Test]
    public void SharedCooldown_BlocksFrostToo()
    {
        var context = FrostReady();
        context.SharedCooldownRemaining = 2f;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [TestCase(EnemyCombatState.Mode.DueloCercano)]
    [TestCase(EnemyCombatState.Mode.PersecucionFrenetica)]
    public void FrostNeverOutsidePotionMode(EnemyCombatState.Mode mode)
    {
        var context = FrostReady();
        context.Mode = mode;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [Test]
    public void Busy_NoFrostEither()
    {
        var context = FrostReady();
        context.Busy = true;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    // ---- Savia (T21c) ----

    private static EnemyPotionContext SapReady()
    {
        var context = FrostReady();
        context.SapAvailable = true;
        context.SapHealthThreshold = .5f;
        context.HealthFraction = .5f;
        return context;
    }

    [Test]
    public void LowHealth_SapHasPriority_EvenOutOfRangeAndWithSharedCooldown()
    {
        var context = SapReady();
        context.PlayerInOuterRange = false;
        context.SharedCooldownRemaining = 2f;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Savia));
    }

    [Test]
    public void HealthAboveHalf_NoSap()
    {
        var context = SapReady();
        context.HealthFraction = .51f;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Escarcha));
    }

    [Test]
    public void SapCooldown_NoSap()
    {
        var context = SapReady();
        context.SapCooldownRemaining = .1f;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Escarcha));
    }

    [Test]
    public void SapNotAvailable_Duels1And2_NoSap()
    {
        var context = SapReady();
        context.SapAvailable = false;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Escarcha));
    }

    [TestCase(EnemyCombatState.Mode.DueloCercano)]
    [TestCase(EnemyCombatState.Mode.PersecucionFrenetica)]
    public void SapOnlyInPotionMode(EnemyCombatState.Mode mode)
    {
        var context = SapReady();
        context.Mode = mode;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }

    [Test]
    public void Busy_NoSapEither()
    {
        var context = SapReady();
        context.Busy = true;

        Assert.That(EnemyPotionDecision.Decide(context), Is.EqualTo(EnemyPotionAction.Ninguna));
    }
}

[Category("Unit")]
public class RangeWithHysteresisTests
{
    [Test]
    public void EntersAtRadius_LeavesOnlyAfterMargin()
    {
        var range = new RangeWithHysteresis();

        Assert.That(range.Update(5.1f, 5f, .3f), Is.False, "Fuera todavia.");
        Assert.That(range.Update(5f, 5f, .3f), Is.True, "Entra en el borde.");
        Assert.That(range.Update(5.25f, 5f, .3f), Is.True, "Dentro del margen: no oscila.");
        Assert.That(range.Update(5.31f, 5f, .3f), Is.False, "Sale al superar el margen.");
        Assert.That(range.Update(5.2f, 5f, .3f), Is.False, "Para volver a entrar hay que llegar a 5.");
    }

    [Test]
    public void Reset_StartsOutside()
    {
        var range = new RangeWithHysteresis();
        range.Update(1f, 5f, .3f);

        range.Reset();

        Assert.That(range.Inside, Is.False);
        Assert.That(range.Update(5.2f, 5f, .3f), Is.False);
    }
}

[Category("Unit")]
public class EnemyDuelSettingsTests
{
    [TestCase(1, .6f, .55f, 2.5f, false, 5f)]
    [TestCase(2, .5f, .65f, 2.2f, true, 5f)]
    [TestCase(3, .4f, .7f, 2.0f, true, 4.5f)]
    public void ForDuel_MatchesGddTable(int duel, float warning, float area, float cooldown,
        bool frost, float frostCooldown)
    {
        var settings = EnemyDuelSettings.ForDuel(duel);

        Assert.That(settings.frostEnabled, Is.EqualTo(frost), "Duelo 1 solo Fuego.");
        Assert.That(settings.frostSlowFactor, Is.EqualTo(.5f));
        Assert.That(settings.frostSlowSeconds, Is.EqualTo(2.5f));
        Assert.That(settings.sapEnabled, Is.EqualTo(duel == 3), "Savia solo en el duelo 3.");
        Assert.That(settings.sapHealthThreshold, Is.EqualTo(.5f));
        Assert.That(settings.sapHeal, Is.EqualTo(15));
        Assert.That(settings.sapCooldown, Is.EqualTo(15f));
        Assert.That(settings.sapPreparationSeconds, Is.EqualTo(.8f));
        if (frost)
            Assert.That(settings.frostCooldown, Is.EqualTo(frostCooldown));

        Assert.That(settings.warningSeconds, Is.EqualTo(warning));
        Assert.That(settings.areaRadius, Is.EqualTo(area));
        Assert.That(settings.sharedCooldown, Is.EqualTo(cooldown));
        Assert.That(settings.outerRadius, Is.EqualTo(5f));
        Assert.That(settings.trackingSeconds, Is.EqualTo(.3f));
        Assert.That(settings.flightSeconds, Is.EqualTo(.3f));
        Assert.That(settings.fireDamage, Is.EqualTo(10), "El mismo dano que el golpe cercano.");
        Assert.That(settings.PreparationSeconds, Is.EqualTo(.3f + warning).Within(.0001f));
    }

    [Test]
    public void ForDuel_ReturnsIndependentCopies()
    {
        var first = EnemyDuelSettings.ForDuel(1);
        first.sharedCooldown = 99f;

        Assert.That(EnemyDuelSettings.ForDuel(1).sharedCooldown, Is.EqualTo(2.5f));
    }
}
