using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

[Category("Unit")]
public class GameSessionTests
{
    private const BindingFlags AllFields =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly PotionFormula FireBomb =
        new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego);

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
    }

    [TearDown]
    public void TearDown()
    {
        GameSession.End();
    }

    [Test]
    public void WithoutStart_HasNoSession()
    {
        Assert.That(GameSession.Current, Is.Null);
        Assert.That(GameSession.HasSession, Is.False);
    }

    [Test]
    public void StartNew_CreatesEmptyData()
    {
        GameSessionData data = GameSession.StartNew();

        Assert.That(GameSession.HasSession, Is.True);
        Assert.That(GameSession.Current, Is.SameAs(data));
        Assert.That(data.Inventory, Is.Not.Null);
        foreach (PotionEffect element in new[] { PotionEffect.Fuego, PotionEffect.Escarcha, PotionEffect.Savia })
        {
            Assert.That(data.Inventory.GetQuantity(element), Is.EqualTo(0), element.ToString());
            ElementPotionSlot slot = data.GetSlot(element);
            Assert.That(slot, Is.Not.Null, element.ToString());
            Assert.That(slot.Element, Is.EqualTo(element));
            Assert.That(slot.Charges, Is.EqualTo(0));
            Assert.That(slot.ActiveFormula, Is.Null);
        }
    }

    [Test]
    public void SlotProperties_MatchGetSlot()
    {
        GameSessionData data = GameSession.StartNew();

        Assert.That(data.GetSlot(PotionEffect.Fuego), Is.SameAs(data.FireSlot));
        Assert.That(data.GetSlot(PotionEffect.Escarcha), Is.SameAs(data.FrostSlot));
        Assert.That(data.GetSlot(PotionEffect.Savia), Is.SameAs(data.SapSlot));
        Assert.That(data.GetSlot((PotionEffect)99), Is.Null);
    }

    [Test]
    public void StartNew_ReplacesPreviousSessionWithIndependentData()
    {
        GameSessionData first = GameSession.StartNew();
        Assert.That(first.Inventory.TryAdd(PotionEffect.Fuego, 3), Is.True);
        Assert.That(first.FireSlot.TryAdd(FireBomb, 2), Is.True);

        GameSessionData second = GameSession.StartNew();

        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(GameSession.Current, Is.SameAs(second));
        Assert.That(second.Inventory, Is.Not.SameAs(first.Inventory));
        Assert.That(second.FireSlot, Is.Not.SameAs(first.FireSlot));
        Assert.That(second.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(0));
        Assert.That(second.FireSlot.Charges, Is.EqualTo(0));
        // La partida anterior no se modifica al crear la nueva.
        Assert.That(first.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(3));
        Assert.That(first.FireSlot.Charges, Is.EqualTo(2));
    }

    [Test]
    public void End_SetsCurrentToNull()
    {
        GameSession.StartNew();

        GameSession.End();

        Assert.That(GameSession.Current, Is.Null);
        Assert.That(GameSession.HasSession, Is.False);
    }

    [Test]
    public void End_WithoutSession_DoesNothing()
    {
        Assert.DoesNotThrow(GameSession.End);
        Assert.That(GameSession.Current, Is.Null);
    }

    [Test]
    public void Changes_PersistWithinSameSession()
    {
        GameSession.StartNew();
        Assert.That(GameSession.Current.Inventory.TryAdd(PotionEffect.Escarcha, 4), Is.True);
        Assert.That(GameSession.Current.Inventory.TryConsume(PotionEffect.Escarcha, 1), Is.True);
        Assert.That(GameSession.Current.FireSlot.TryAdd(FireBomb, 3), Is.True);
        Assert.That(GameSession.Current.FireSlot.TryConsume(FireBomb), Is.True);

        // Se vuelve a leer Current, como haria otra escena.
        GameSessionData again = GameSession.Current;
        Assert.That(again.Inventory.GetQuantity(PotionEffect.Escarcha), Is.EqualTo(3));
        Assert.That(again.FireSlot.Charges, Is.EqualTo(2));
        Assert.That(again.FireSlot.ActiveFormula, Is.EqualTo(FireBomb));
    }

    [Test]
    public void GameSessionData_HasNoUnityObjectFields()
    {
        FieldInfo[] fields = typeof(GameSessionData).GetFields(AllFields);

        Assert.That(fields, Is.Not.Empty, "La reflexion debe encontrar los campos de respaldo.");
        foreach (FieldInfo field in fields)
            Assert.That(typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType), Is.False,
                $"{field.Name} no debe ser un UnityEngine.Object.");
    }

    [Test]
    public void StartNew_HasInitialPhaseHealthAndNoReturnPoint()
    {
        GameSessionData data = GameSession.StartNew();

        Assert.That(data.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(data.DuelActive, Is.False);
        Assert.That(data.CurrentDuel, Is.EqualTo(1));
        Assert.That(data.PlayerHealth, Is.Null);
        Assert.That(data.HasReturnPoint, Is.False);
        Assert.That(data.ConsumeReturnPoint(), Is.Null);
    }

    [Test]
    public void DuelActive_OnlyForCombatAndPaused()
    {
        GameSessionData data = GameSession.StartNew();

        foreach (DuelPhase phase in Enum.GetValues(typeof(DuelPhase)))
        {
            data.Phase = phase;
            bool expected = phase == DuelPhase.Combat || phase == DuelPhase.Paused;
            Assert.That(data.DuelActive, Is.EqualTo(expected), phase.ToString());
        }
    }

    [Test]
    public void ConsumeReturnPoint_ReturnsPointOnceThenNull()
    {
        GameSessionData data = GameSession.StartNew();
        var point = new Vector2(3.5f, -2f);

        data.SetReturnPoint(point);

        Assert.That(data.HasReturnPoint, Is.True);
        Assert.That(data.ConsumeReturnPoint(), Is.EqualTo(point));
        Assert.That(data.HasReturnPoint, Is.False);
        Assert.That(data.ConsumeReturnPoint(), Is.Null);
    }

    [Test]
    public void StartNew_CreatesIndependentProgression()
    {
        GameSessionData first = GameSession.StartNew();
        first.Progression.RecordVictory(1);
        Assert.That(first.Progression.SapUnlocked, Is.True);

        GameSessionData second = GameSession.StartNew();

        Assert.That(second.Progression, Is.Not.Null);
        Assert.That(second.Progression, Is.Not.SameAs(first.Progression));
        Assert.That(second.Progression.SapUnlocked, Is.False);
        Assert.That(first.Progression.SapUnlocked, Is.True);
    }

    [Test]
    public void ResetOnLoad_ClearsCurrentAndUsesSubsystemRegistration()
    {
        MethodInfo method = typeof(GameSession).GetMethod("ResetOnLoad",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);

        var attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
        Assert.That(attribute, Is.Not.Null);
        Assert.That(attribute.loadType, Is.EqualTo(RuntimeInitializeLoadType.SubsystemRegistration));

        GameSession.StartNew();
        method.Invoke(null, null);

        Assert.That(GameSession.Current, Is.Null);
    }

    [Test]
    public void WitchStages_NotSeenAtStart()
    {
        GameSessionData data = GameSession.StartNew();

        for (int stage = 1; stage <= 3; stage++)
            Assert.That(data.HasSeenWitchStage(stage), Is.False, $"Etapa {stage}");
    }

    [Test]
    public void MarkWitchStageSeen_OnlyThatStage_AndRepeatIsHarmless()
    {
        GameSessionData data = GameSession.StartNew();

        data.MarkWitchStageSeen(2);
        data.MarkWitchStageSeen(2);

        Assert.That(data.HasSeenWitchStage(1), Is.False);
        Assert.That(data.HasSeenWitchStage(2), Is.True);
        Assert.That(data.HasSeenWitchStage(3), Is.False);
    }

    [Test]
    public void StartNew_ForgetsWitchStagesSeen()
    {
        GameSession.StartNew().MarkWitchStageSeen(1);

        GameSessionData next = GameSession.StartNew();

        Assert.That(next.HasSeenWitchStage(1), Is.False);
    }
}
