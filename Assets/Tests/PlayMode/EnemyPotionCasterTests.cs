using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

// Rival y jugador sin escena ni secuencia. El tiempo avanza con Advance en pasos de 0,02 s.
// Duelo 1: seguimiento 0,3 + aviso 0,6 = lanza a 0,9 s; vuelo 0,3 = impacto a 1,2 s.
public class EnemyPotionCasterTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Step = .02f;
    private GameObject rivalObject, playerObject;
    private EnemyPotionCaster caster;
    private EnemyCombatState combat;
    private Health rival, player;

    [SetUp]
    public void SetUp()
    {
        playerObject = new GameObject("Player", typeof(Health), typeof(BoxCollider2D));
        playerObject.transform.position = new Vector3(2f, 0f, 0f);
        player = playerObject.GetComponent<Health>();

        rivalObject = new GameObject("Rival");
        rivalObject.SetActive(false);
        rival = rivalObject.AddComponent<Health>();
        combat = rivalObject.AddComponent<EnemyCombatState>();
        caster = rivalObject.AddComponent<EnemyPotionCaster>();
        Set("player", playerObject.transform);
        Set("playerHealth", player);
        rivalObject.SetActive(true);
        Physics2D.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(rivalObject);
        Object.DestroyImmediate(playerObject);
    }

    private void Set(string field, object value) =>
        typeof(EnemyPotionCaster).GetField(field, Private).SetValue(caster, value);

    private void SetMode(EnemyCombatState.Mode mode) =>
        typeof(EnemyCombatState).GetField("currentState", Private).SetValue(combat, mode);

    private void Run(float seconds)
    {
        for (float t = 0f; t < seconds - .0001f; t += Step)
            caster.Advance(Step);
    }

    private void MovePlayer(float x, float y)
    {
        playerObject.transform.position = new Vector3(x, y, 0f);
        Physics2D.SyncTransforms();
    }

    [Test]
    public void PlayerStaysInside_TakesFireDamageOnce()
    {
        Run(1.24f);
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth - 10));

        Run(2.2f); // antes del segundo impacto (lanza a 3,4 s, impacta a 3,7 s)
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth - 10), "Un solo impacto por lanzamiento.");
    }

    [Test]
    public void PlayerLeavesBeforeImpact_Dodges()
    {
        Run(.5f); // destino ya fijo
        MovePlayer(3.5f, 0f);

        Run(1f);

        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
    }

    [Test]
    public void Marker_TracksSemitransparent_ThenSolidAndFixed_ThenHidden()
    {
        Run(.1f);
        Assert.That(caster.MarkerVisible, Is.True);
        Assert.That(caster.MarkerLocked, Is.False);
        Assert.That(caster.MarkerAlpha, Is.EqualTo(.5f));
        MovePlayer(2f, 1f);
        Run(.04f);
        Assert.That(caster.MarkerPosition, Is.EqualTo(new Vector2(2f, 1f)), "Sigue al jugador.");

        Run(.3f); // t = 0,44: aviso
        Assert.That(caster.MarkerLocked, Is.True);
        Assert.That(caster.MarkerAlpha, Is.EqualTo(.9f));
        MovePlayer(3f, 3f);
        Run(.1f);
        Assert.That(caster.MarkerPosition, Is.EqualTo(new Vector2(2f, 1f)), "Fijo.");
        Assert.That(caster.ProjectileVisible, Is.False);

        Run(.5f); // t = 1,04: en vuelo
        Assert.That(caster.ProjectileVisible, Is.True);
        Assert.That(caster.MarkerVisible, Is.True);

        Run(.2f); // impacto
        Assert.That(caster.MarkerVisible || caster.ProjectileVisible, Is.False);
    }

    [Test]
    public void SwitchToCloseDuel_CancelsPreparation_AndNeverThrows()
    {
        Run(.5f);
        SetMode(EnemyCombatState.Mode.DueloCercano);

        Run(.02f);
        Assert.That(caster.MarkerVisible, Is.False);
        Run(5f);

        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
    }

    [Test]
    public void SwitchToCloseDuel_DuringFlight_ProjectileStillHits()
    {
        Run(1f); // en vuelo
        SetMode(EnemyCombatState.Mode.DueloCercano);

        Run(.3f);

        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth - 10));
    }

    [Test]
    public void FrenziedChase_NeverThrows()
    {
        SetMode(EnemyCombatState.Mode.PersecucionFrenetica);

        Run(3f);

        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
    }

    [Test]
    public void OutOfOuterRange_DoesNotThrow()
    {
        MovePlayer(6f, 0f);

        Run(3f);

        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(caster.MarkerVisible, Is.False);
    }

    [TestCase(1, 2.5f)]
    [TestCase(2, 2.2f)]
    [TestCase(3, 2.0f)]
    public void Cooldown_FromLaunchToLaunch_PerDuel(int duel, float cooldown)
    {
        Set("settings", EnemyDuelSettings.ForDuel(duel));
        float time = 0f, firstLaunch = -1f, secondLaunch = -1f;
        var previous = caster.Stage;
        while (time < 6f && secondLaunch < 0f)
        {
            caster.Advance(Step);
            time += Step;
            if (caster.Stage == EnemyThrowCycle.Stage.Flight && previous != EnemyThrowCycle.Stage.Flight)
            {
                if (firstLaunch < 0f) firstLaunch = time;
                else secondLaunch = time;
            }
            previous = caster.Stage;
        }

        Assert.That(secondLaunch - firstLaunch, Is.EqualTo(cooldown).Within(Step * 1.5f));
    }

    [Test]
    public void RivalDiesDuringFlight_NoDamage_EverythingHidden()
    {
        Run(1f); // en vuelo
        rival.TakeDamage(rival.MaxHealth);

        Run(1f);

        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(caster.MarkerVisible || caster.ProjectileVisible, Is.False);
    }

    [Test]
    public void DeadPlayer_ReceivesNoMoreImpacts()
    {
        Run(1f); // en vuelo
        player.TakeDamage(player.MaxHealth);

        Run(5f);

        Assert.That(player.CurrentHealth, Is.Zero);
        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
        Assert.That(caster.MarkerVisible || caster.ProjectileVisible, Is.False);
    }

    [Test]
    public void Disabled_CancelsFlight_NoLateDamage()
    {
        Run(1f); // en vuelo
        caster.enabled = false;
        Assert.That(caster.MarkerVisible || caster.ProjectileVisible, Is.False);

        caster.enabled = true;
        MovePlayer(6f, 0f); // fuera de alcance: no empieza otro lanzamiento
        Run(2f);

        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
    }

    [Test]
    public void CombatStateDisabled_CancelsEverything()
    {
        Run(1f);
        combat.enabled = false; // como hace EnemyVictoryController al morir el rival

        Run(1f);

        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
        Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
    }

    // ---- Escarcha (T21b) ----

    private PotionCombatEffects AddPlayerEffects() => playerObject.AddComponent<PotionCombatEffects>();

    // Pocion y momento de cada lanzamiento (inicio del vuelo) durante "seconds".
    private System.Collections.Generic.List<(PotionEffect effect, float time)> Launches(float seconds)
    {
        var launches = new System.Collections.Generic.List<(PotionEffect, float)>();
        var previous = caster.Stage;
        for (float t = 0f; t < seconds - .0001f; t += Step)
        {
            caster.Advance(Step);
            if (caster.Stage == EnemyThrowCycle.Stage.Flight && previous != EnemyThrowCycle.Stage.Flight)
                launches.Add((caster.CurrentEffect, t + Step));
            previous = caster.Stage;
        }
        return launches;
    }

    [Test]
    public void Duel2_FrostFirst_SlowsWithoutDamage_CyanMarker()
    {
        var effects = AddPlayerEffects();
        Set("settings", EnemyDuelSettings.ForDuel(2));

        Run(.1f);
        Assert.That(caster.CurrentEffect, Is.EqualTo(PotionEffect.Escarcha));
        Color cyan = caster.MarkerColor;
        Assert.That(cyan.b, Is.GreaterThan(.8f));
        Assert.That(cyan.r, Is.LessThan(.5f), "Claramente distinto del naranja del Fuego.");

        Run(1.1f); // impacto a 1,1 s (0,3 + 0,5 + 0,3)

        Assert.That(effects.IsSlowed, Is.True);
        Assert.That(effects.SpeedFactor, Is.EqualTo(.5f), "Valores propios del rival, no los de la bomba del jugador.");
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth), "La Escarcha no hace dano.");
    }

    [Test]
    public void PlayerSlowed_NextThrowIsFire()
    {
        AddPlayerEffects();
        Set("settings", EnemyDuelSettings.ForDuel(2));

        var launches = Launches(3.5f);

        Assert.That(launches.Count, Is.EqualTo(2));
        Assert.That(launches[0].effect, Is.EqualTo(PotionEffect.Escarcha));
        Assert.That(launches[1].effect, Is.EqualTo(PotionEffect.Fuego), "Ya ralentizado: Fuego.");
        Assert.That(launches[1].time - launches[0].time, Is.EqualTo(2.2f).Within(Step * 1.5f),
            "Cooldown compartido del duelo 2.");
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth - 10));
    }

    [TestCase(2, 2.2f, 5f)]
    [TestCase(3, 2.0f, 4.5f)]
    public void FrostOwnCooldown_FireInBetween(int duel, float shared, float frost)
    {
        var effects = AddPlayerEffects();
        // Con la proteccion del Vial de Escarcha la Escarcha enemiga no ralentiza: asi el
        // jugador nunca esta ralentizado y solo cuenta el cooldown propio de la Escarcha.
        typeof(PotionCombatEffects).GetMethod("Apply", Private).Invoke(effects,
            new object[] { new PotionFormula(PotionBase.Vial, PotionEffect.Escarcha), true });
        Set("settings", EnemyDuelSettings.ForDuel(duel));

        var launches = Launches(8f);

        Assert.That(launches.Count, Is.GreaterThanOrEqualTo(3));
        Assert.That(launches[0].effect, Is.EqualTo(PotionEffect.Escarcha));
        Assert.That(launches[1].effect, Is.EqualTo(PotionEffect.Fuego), "Escarcha aun en cooldown.");
        Assert.That(launches[1].time - launches[0].time, Is.EqualTo(shared).Within(Step * 1.5f));
        int nextFrost = launches.FindIndex(1, l => l.effect == PotionEffect.Escarcha);
        Assert.That(nextFrost, Is.GreaterThan(1));
        Assert.That(launches[nextFrost].time - launches[0].time, Is.GreaterThanOrEqualTo(frost - Step * 1.5f));
        Assert.That(effects.IsSlowed, Is.False);
    }

    [Test]
    public void Duel1_NeverThrowsFrost()
    {
        AddPlayerEffects();

        var launches = Launches(6f);

        Assert.That(launches.Count, Is.GreaterThanOrEqualTo(2));
        Assert.That(launches.TrueForAll(l => l.effect == PotionEffect.Fuego), Is.True);
    }

    [Test]
    public void PlayerWithoutEffects_Duel2_ThrowsFire()
    {
        Set("settings", EnemyDuelSettings.ForDuel(2));

        Run(.1f);

        Assert.That(caster.CurrentEffect, Is.EqualTo(PotionEffect.Fuego));
    }

    [Test]
    public void FrostDodged_PlayerNotSlowed()
    {
        var effects = AddPlayerEffects();
        Set("settings", EnemyDuelSettings.ForDuel(2));
        Run(.5f); // fijada
        MovePlayer(3.6f, 0f);

        Run(1f);

        Assert.That(effects.IsSlowed, Is.False);
    }

    // ---- Savia (T21c) ----

    private void HitRival() =>
        typeof(EnemyCombatState).GetMethod("OnHitConfirmed", Private).Invoke(combat, new object[] { rival });

    private void Duel3AtHalfHealth()
    {
        Set("settings", EnemyDuelSettings.ForDuel(3));
        rival.TakeDamage(rival.MaxHealth / 2);
    }

    [Test]
    public void Duel3_LowHealth_PreparesSapOnItself_ThenHeals15()
    {
        Duel3AtHalfHealth();
        MovePlayer(8f, 0f); // la Savia no necesita al jugador cerca

        Run(.1f);
        Assert.That(caster.CurrentEffect, Is.EqualTo(PotionEffect.Savia));
        Assert.That(caster.MarkerVisible, Is.True);
        Assert.That(caster.MarkerPosition, Is.EqualTo((Vector2)rivalObject.transform.position));
        Assert.That(caster.MarkerColor.g, Is.GreaterThan(caster.MarkerColor.r), "Verde.");
        Assert.That(rival.CurrentHealth, Is.EqualTo(50), "Todavia preparando.");

        Run(.8f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(65));
        // 15 s desde que curo (a 0,8 s); ya han pasado unos 0,1 s.
        Assert.That(caster.SapCooldownRemaining, Is.GreaterThan(14.8f).And.LessThanOrEqualTo(15f));
        Assert.That(caster.MarkerVisible, Is.False);
    }

    [Test]
    public void Sap_CooldownOf15Seconds()
    {
        Duel3AtHalfHealth();
        MovePlayer(8f, 0f);
        Run(1f);
        rival.TakeDamage(30); // 35: vuelve a estar bajo la mitad

        Run(14.5f);
        Assert.That(rival.CurrentHealth, Is.EqualTo(35), "Aun en cooldown.");
        Run(1.5f); // el cooldown termina y prepara 0,8 s

        Assert.That(rival.CurrentHealth, Is.EqualTo(50));
    }

    [Test]
    public void Sap_DoesNotGoOverMaximum()
    {
        Duel3AtHalfHealth();
        caster.Settings.sapHeal = 60;
        MovePlayer(8f, 0f);

        Run(1f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(rival.MaxHealth));
    }

    [Test]
    public void HitDuringSapPreparation_Interrupts()
    {
        Duel3AtHalfHealth();
        Run(.4f);
        Assert.That(caster.CurrentEffect, Is.EqualTo(PotionEffect.Savia));

        HitRival(); // golpe efectivo del jugador: pasa a DueloCercano
        Run(1f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(50), "No se curo.");
        Assert.That(caster.MarkerVisible, Is.False);
        Assert.That(caster.SapCooldownRemaining, Is.Zero, "Interrumpida: no gasta el cooldown.");
    }

    [Test]
    public void Sap_OnlyInPotionMode()
    {
        Duel3AtHalfHealth();
        HitRival();

        Run(2f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(50));
    }

    [Test]
    public void Duel2_LowHealth_NoSap()
    {
        Set("settings", EnemyDuelSettings.ForDuel(2));
        rival.TakeDamage(rival.MaxHealth / 2);
        MovePlayer(8f, 0f);

        Run(3f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(50));
    }

    [Test]
    public void Sap_UsesNoSharedCooldown_ThenThrowsRightAway()
    {
        AddPlayerEffects();
        Duel3AtHalfHealth();

        var launches = Launches(2f);

        Assert.That(rival.CurrentHealth, Is.EqualTo(65));
        Assert.That(launches.Count, Is.GreaterThanOrEqualTo(1));
        // Cura a 0,8 s; prepara Escarcha 0,3 + 0,4 = lanza hacia 1,5 s.
        Assert.That(launches[0].time, Is.EqualTo(1.5f).Within(.05f));
        Assert.That(launches[0].effect, Is.EqualTo(PotionEffect.Escarcha));
    }

    // ---- T23: sonidos del rival ----

    [Test]
    public void Sounds_LaunchAndFireImpact_EvenWhenDodged()
    {
        using (var counter = new SoundCounter())
        {
            Run(.5f);
            MovePlayer(3.5f, 0f); // lo esquiva: la bomba suena igual al caer
            Run(1f);

            Assert.That(counter[SoundEffect.LanzarPocion], Is.EqualTo(1));
            Assert.That(counter[SoundEffect.ImpactoFuego], Is.EqualTo(1));
        }
    }

    [Test]
    public void Sounds_FrostImpact()
    {
        AddPlayerEffects();
        Set("settings", EnemyDuelSettings.ForDuel(2));
        using (var counter = new SoundCounter())
        {
            Run(1.2f);

            Assert.That(counter[SoundEffect.ImpactoEscarcha], Is.EqualTo(1));
            Assert.That(counter[SoundEffect.ImpactoFuego], Is.Zero);
        }
    }

    [Test]
    public void Sounds_SapHeal_NoLaunchSound()
    {
        Duel3AtHalfHealth();
        MovePlayer(8f, 0f);
        using (var counter = new SoundCounter())
        {
            Run(1f);

            Assert.That(counter[SoundEffect.ImpactoSavia], Is.EqualTo(1));
            Assert.That(counter[SoundEffect.LanzarPocion], Is.Zero);
        }
    }

    [Test]
    public void Sounds_RivalDiesInFlight_NoImpactSound()
    {
        Run(1f);
        using (var counter = new SoundCounter())
        {
            rival.TakeDamage(rival.MaxHealth);
            Run(1f);

            Assert.That(counter[SoundEffect.ImpactoFuego], Is.Zero);
        }
    }
}
