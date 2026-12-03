using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Comprueba lo que guardo "Integrar IA de pociones" en SampleScene.
[Category("Integration")]
public class EnemyPotionSceneTests : SampleDuelTestFixture
{
    [Test]
    public void EachRival_HasCasterWithItsDuelValuesAndLinks()
    {
        Assert.That(rivals.Length, Is.EqualTo(3));
        for (int i = 0; i < 3; i++)
        {
            var caster = rivals[i].GetComponent<EnemyPotionCaster>();
            Assert.That(caster, Is.Not.Null, $"Rival {i + 1}");
            Assert.That(caster.enabled, Is.True);
            var expected = EnemyDuelSettings.ForDuel(i + 1);
            foreach (var field in typeof(EnemyDuelSettings).GetFields())
                Assert.That(field.GetValue(caster.Settings), Is.EqualTo(field.GetValue(expected)),
                    $"Rival {i + 1}: {field.Name}");
            Assert.That(Field(caster, "player"), Is.SameAs(player.transform));
            Assert.That(Field(caster, "playerHealth"), Is.SameAs(player));
            Assert.That(Field(caster, "sequence"), Is.SameAs(sequence));
            Assert.That(Field(caster, "projectileSprite"), Is.Not.Null);
        }
        Assert.That(All<EnemyPotionCaster>().Length, Is.EqualTo(3), "Solo en los rivales.");
    }

    [Test]
    public void BeforeTheDuel_NoMarkerOrProjectile()
    {
        foreach (var rival in rivals)
        {
            var caster = rival.GetComponent<EnemyPotionCaster>();
            Assert.That(caster.Stage, Is.EqualTo(EnemyThrowCycle.Stage.Idle));
            Assert.That(caster.MarkerVisible || caster.ProjectileVisible, Is.False);
        }
    }

    [Test]
    public void Player_HasSlowTintLinkedToItsSpriteAndEffects()
    {
        var tint = player.GetComponent<SlowTint>();

        Assert.That(tint, Is.Not.Null);
        Assert.That(Field(tint, "target"), Is.SameAs(player.GetComponent<SpriteRenderer>()));
        Assert.That(Field(tint, "effects"), Is.SameAs(player.GetComponent<PotionCombatEffects>()));
        Assert.That(tint.IsTinted, Is.False);
    }

    private static object Field(Component owner, string name) =>
        owner.GetType().GetField(name, Private).GetValue(owner);
}
