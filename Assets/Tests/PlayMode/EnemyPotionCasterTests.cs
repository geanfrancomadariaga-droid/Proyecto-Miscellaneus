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
}
