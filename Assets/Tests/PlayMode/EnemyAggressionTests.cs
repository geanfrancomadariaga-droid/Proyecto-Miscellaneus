using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("Unit")]
public class EnemyAggressionTests
{
    [TestCase(1, 1.8f)]
    [TestCase(2, 1.8f)]
    [TestCase(3, 1.4f)]
    [TestCase(4, 1.4f)]
    [TestCase(5, 1.0f)]
    [TestCase(9, 1.0f)]
    public void CooldownAfter_FollowsGddSteps(int attack, float expected)
    {
        Assert.That(EnemyAggression.CooldownAfter(attack, 1.8f, 1.4f, 1.0f), Is.EqualTo(expected));
    }

    [Test]
    public void OutsideFor4_5Seconds_Resets()
    {
        var aggression = new EnemyAggression();
        for (int i = 0; i < 5; i++) aggression.RecordAttack();

        Assert.That(aggression.Tick(4.4f, false, 4.5f), Is.False);
        Assert.That(aggression.AttacksExecuted, Is.EqualTo(5));
        Assert.That(aggression.Tick(.1f, false, 4.5f), Is.True);

        Assert.That(aggression.AttacksExecuted, Is.Zero);
        Assert.That(aggression.OutsideSeconds, Is.Zero);
    }

    [Test]
    public void ComingBackBefore_KeepsAggression_AndCounterGoesToZero()
    {
        var aggression = new EnemyAggression();
        aggression.RecordAttack();
        aggression.RecordAttack();
        aggression.Tick(4f, false, 4.5f);

        Assert.That(aggression.Tick(.02f, true, 4.5f), Is.False);
        Assert.That(aggression.AttacksExecuted, Is.EqualTo(2));
        Assert.That(aggression.OutsideSeconds, Is.Zero);

        Assert.That(aggression.Tick(4f, false, 4.5f), Is.False, "Vuelve a contar desde 0.");
    }
}

// Estado de combate sin escena; el tiempo avanza con Advance.
public class EnemyCombatStateAggressionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject playerObject, enemyObject;
    private EnemyCombatState state;
    private Health enemyHealth;

    [SetUp]
    public void SetUp()
    {
        playerObject = new GameObject("Player", typeof(Health));
        playerObject.SetActive(false);
        playerObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        playerObject.AddComponent<PlayerController>().enabled = false;
        var attack = playerObject.AddComponent<PlayerMeleeAttack>();
        playerObject.SetActive(true);
        enemyObject = new GameObject("Rival");
        enemyObject.SetActive(false);
        enemyHealth = enemyObject.AddComponent<Health>();
        state = enemyObject.AddComponent<EnemyCombatState>();
        typeof(EnemyCombatState).GetField("playerAttack", Private).SetValue(state, attack);
        enemyObject.SetActive(true);
        PlacePlayer(1f); // dentro del alcance cercano
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(enemyObject);
        Object.DestroyImmediate(playerObject);
    }

    private void PlacePlayer(float distance) =>
        playerObject.transform.position = enemyObject.transform.position + Vector3.right * distance;

    // El mismo camino que un golpe efectivo real del jugador.
    private void Hit() =>
        typeof(EnemyCombatState).GetMethod("OnHitConfirmed", Private).Invoke(state, new object[] { enemyHealth });

    private void Run(float seconds)
    {
        for (float t = 0f; t < seconds - .0001f; t += .02f)
            state.Advance(.02f);
    }

    [Test]
    public void CloseDuel_4_5SecondsOutsideNear_BackToPotionMode()
    {
        Hit();
        state.RegisterMeleeAttack();
        PlacePlayer(3f);

        Run(4.4f);
        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.DueloCercano));
        Run(.2f);

        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.AtaqueConPociones));
        Assert.That(state.MeleeAttacksExecuted, Is.Zero, "Agresividad reiniciada.");
    }

    [Test]
    public void Frenzy_ResetsToo_AndThenAHitStartsAgainFromZero()
    {
        Hit();
        for (int i = 0; i < 5; i++) state.RegisterMeleeAttack();
        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.PersecucionFrenetica));
        PlacePlayer(6f);

        Run(4.6f);
        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.AtaqueConPociones));

        PlacePlayer(1f);
        Hit();
        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.DueloCercano));
        Assert.That(state.CooldownAfterAttack(state.MeleeAttacksExecuted + 1), Is.EqualTo(1.8f));
    }

    [Test]
    public void ComingBackBefore4_5_KeepsAggressionAndMode()
    {
        Hit();
        for (int i = 0; i < 5; i++) state.RegisterMeleeAttack();
        PlacePlayer(3f);
        Run(4f);

        PlacePlayer(1f);
        Run(.1f);
        Assert.That(state.SecondsOutsideNearRange, Is.Zero);
        PlacePlayer(3f);
        Run(4f);

        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.PersecucionFrenetica));
        Assert.That(state.MeleeAttacksExecuted, Is.EqualTo(5));
    }

    [Test]
    public void NearHysteresis_SmallStepOutDoesNotCount()
    {
        Hit();
        Run(.1f); // dentro del alcance cercano (1,0)
        PlacePlayer(1.3f); // un paso fuera, pero dentro de 1,2 + 0,15

        Run(5f);

        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.DueloCercano));
    }

    [Test]
    public void PotionMode_DoesNotCountTime()
    {
        PlacePlayer(3f);

        Run(5f);

        Assert.That(state.SecondsOutsideNearRange, Is.Zero);
        Assert.That(state.CurrentState, Is.EqualTo(EnemyCombatState.Mode.AtaqueConPociones));
    }

    [Test]
    public void RegisterAttack_InPotionMode_Ignored()
    {
        state.RegisterMeleeAttack();

        Assert.That(state.MeleeAttacksExecuted, Is.Zero);
    }

    [Test]
    public void StateChanged_RaisedForEachTransition()
    {
        var modes = new System.Collections.Generic.List<EnemyCombatState.Mode>();
        state.StateChanged += modes.Add;
        Hit();
        for (int i = 0; i < 5; i++) state.RegisterMeleeAttack();
        PlacePlayer(6f);
        Run(4.6f);

        Assert.That(modes, Is.EqualTo(new[]
        {
            EnemyCombatState.Mode.DueloCercano, EnemyCombatState.Mode.PersecucionFrenetica,
            EnemyCombatState.Mode.AtaqueConPociones
        }));
    }
}
