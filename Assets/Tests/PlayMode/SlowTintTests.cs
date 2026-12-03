using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class SlowTintTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Color Original = new Color(.9f, .3f, .3f);
    private GameObject playerObject;
    private SpriteRenderer sprite;
    private PotionCombatEffects effects;
    private SlowTint tint;

    [SetUp]
    public void SetUp()
    {
        playerObject = new GameObject("Player", typeof(Health), typeof(SpriteRenderer));
        playerObject.SetActive(false);
        sprite = playerObject.GetComponent<SpriteRenderer>();
        sprite.color = Original;
        effects = playerObject.AddComponent<PotionCombatEffects>();
        tint = playerObject.AddComponent<SlowTint>();
        Set("target", sprite);
        Set("effects", effects);
        playerObject.SetActive(true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(playerObject);

    private void Set(string field, object value) =>
        typeof(SlowTint).GetField(field, Private).SetValue(tint, value);

    private bool Slow(float factor, float seconds) =>
        (bool)typeof(PotionCombatEffects).GetMethod("ApplySlow", Private)
            .Invoke(effects, new object[] { factor, seconds });

    [Test]
    public void NotSlowed_KeepsOriginalColor()
    {
        tint.Refresh();

        Assert.That(tint.IsTinted, Is.False);
        Assert.That(sprite.color, Is.EqualTo(Original));
    }

    [UnityTest]
    public IEnumerator WhileSlowed_LightBlue_AfterwardsOriginalColor()
    {
        Assert.That(Slow(.5f, .2f), Is.True);
        tint.Refresh();
        Assert.That(tint.IsTinted, Is.True);
        Assert.That(sprite.color.b, Is.GreaterThan(sprite.color.r), "Azul claro.");

        yield return new WaitForSeconds(.3f);
        tint.Refresh();

        Assert.That(effects.IsSlowed, Is.False);
        Assert.That(tint.IsTinted, Is.False);
        Assert.That(sprite.color, Is.EqualTo(Original));
    }

    [Test]
    public void PlayerOwnBomb_AlsoTints()
    {
        typeof(PotionCombatEffects).GetMethod("Apply", Private).Invoke(effects,
            new object[] { new PotionFormula(PotionBase.Bomba, PotionEffect.Escarcha), true });

        tint.Refresh();

        Assert.That(effects.SpeedFactor, Is.EqualTo(.75f), "La bomba del jugador conserva su 75 %.");
        Assert.That(tint.IsTinted, Is.True);
    }

    [Test]
    public void Disable_WhileTinted_RestoresColor()
    {
        Slow(.5f, 5f);
        tint.Refresh();

        tint.enabled = false;

        Assert.That(sprite.color, Is.EqualTo(Original));
    }

    [Test]
    public void RepeatedRefresh_DoesNotLoseTheOriginal()
    {
        Slow(.5f, 5f);
        tint.Refresh();
        tint.Refresh();
        tint.enabled = false;

        Assert.That(sprite.color, Is.EqualTo(Original));
    }

    [TestCase("target")]
    [TestCase("effects")]
    public void MissingReference_ReportsErrorAndDisables(string field)
    {
        playerObject.SetActive(false);
        Set(field, null);
        LogAssert.Expect(LogType.Error, "SlowTint: asigna Target y Effects en el Inspector. El componente se desactivara.");

        playerObject.SetActive(true);

        Assert.That(tint.enabled, Is.False);
    }
}
