using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

// Elaboracion sin DuelSequenceController (como en Alquimia): las reglas y el registro usan la partida.
[Category("Integration")]
public class PotionCraftingSessionTests
{
    private GameSessionData session;
    private CraftingRig rig;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        session = GameSession.StartNew();
        rig = CraftingRig.Create();
    }

    [TearDown]
    public void TearDown()
    {
        rig.Destroy();
        GameSession.End();
    }

    [Test]
    public void Craft_ConsumesSessionIngredient_AndAddsSessionCharge()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 2), Is.True);
        int before = session.FireSlot.Charges;

        rig.Controller.CraftSelectedFormula(); // Bomba + Fuego

        Assert.That(session.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(1));
        Assert.That(session.FireSlot.Charges, Is.EqualTo(before + 1));
        Assert.That(rig.Result.text, Is.EqualTo("Bomba de Fuego preparada (+1)"));
    }

    [Test]
    public void Sap_LockedUntilFirstVictory()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Savia, 2), Is.True);
        rig.Controller.NextEffect();
        rig.Controller.NextEffect(); // Bomba + Savia

        rig.Controller.CraftSelectedFormula();

        Assert.That(rig.Result.text, Is.EqualTo("La bruja todavía no ha desbloqueado esta fórmula."));
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Savia), Is.EqualTo(2), "No consume");
        Assert.That(session.SapSlot.Charges, Is.Zero);

        session.Progression.RecordVictory(1);
        rig.Controller.CraftSelectedFormula();

        Assert.That(session.Inventory.GetQuantity(PotionEffect.Savia), Is.EqualTo(1));
        Assert.That(session.SapSlot.Charges, Is.EqualTo(1));
    }

    [Test]
    public void Double_LockedUntilSecondVictory_WithMessage()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Escarcha, 1), Is.True);
        rig.Controller.NextEffect(); // Bomba + Escarcha

        rig.Controller.ToggleModifier();
        Assert.That(rig.Result.text, Is.EqualTo("La bruja todavía no ha desbloqueado Doble."));
        Assert.That(rig.Selection.text, Is.EqualTo("Bomba + Escarcha + Ninguno"));

        session.Progression.RecordVictory(1);
        rig.Controller.ToggleModifier();
        Assert.That(rig.Selection.text, Is.EqualTo("Bomba + Escarcha + Ninguno"), "Con Savia aun no hay Doble.");

        session.Progression.RecordVictory(2);
        rig.Controller.ToggleModifier();
        Assert.That(rig.Selection.text, Is.EqualTo("Bomba + Escarcha + Doble · Duración ×2"));
        rig.Controller.CraftSelectedFormula();
        Assert.That(session.FrostSlot.ActiveFormula,
            Is.EqualTo(new PotionFormula(PotionBase.Bomba, PotionEffect.Escarcha, PotionModifier.Doble)));
    }

    [Test]
    public void Craft_RecordsOnlyTheStagePotion()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 2), Is.True);
        Assert.That(session.Inventory.TryAdd(PotionEffect.Savia, 1), Is.True);

        rig.Controller.CraftSelectedFormula();
        Assert.That(session.Progression.Prepared, Is.True, "Duelo 1: cualquier pocion.");

        session.Progression.RecordVictory(1);
        Assert.That(session.Progression.Prepared, Is.False);
        rig.Controller.CraftSelectedFormula(); // Bomba + Fuego
        Assert.That(session.Progression.Prepared, Is.False, "Duelo 2: hace falta Savia.");

        rig.Controller.NextEffect();
        rig.Controller.NextEffect(); // Bomba + Savia
        rig.Controller.CraftSelectedFormula();
        Assert.That(session.Progression.Prepared, Is.True);
    }

    [Test]
    public void OutsidePreparation_RejectsWithMessage()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 1), Is.True);
        session.Phase = DuelPhase.Combat;

        rig.Controller.CraftSelectedFormula();

        Assert.That(rig.Result.text, Is.EqualTo("Elabora durante la preparación."));
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(1));
    }

    [Test]
    public void RemoveOneConflictingCharge_WorksWithSession()
    {
        int before = session.FireSlot.Charges;
        Assert.That(before, Is.GreaterThan(0), "Cargas iniciales de Bomba + Fuego.");
        rig.Controller.NextBase(); // Vial + Fuego: choca con las bombas

        rig.Controller.RemoveOneConflictingCharge();

        Assert.That(session.FireSlot.Charges, Is.EqualTo(before - 1));
        Assert.That(rig.Result.text, Is.EqualTo($"Retirada 1 carga de Fuego. Quedan {before - 1}."));
    }

    [Test]
    public void ReplacedSession_NothingIsRecordedInEither()
    {
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 1), Is.True);
        GameSessionData replacement = GameSession.StartNew();

        rig.Controller.CraftSelectedFormula();

        Assert.That(session.Progression.Prepared, Is.False, "La partida capturada ya no es la actual.");
        Assert.That(replacement.Progression.Prepared, Is.False, "Nunca escribe en otra partida.");
    }
}

// Preparado en Alquimia: al volver al Bosque con la misma partida se puede retar al rival.
[Category("Integration")]
public class PotionCraftingSessionBosqueTests : SampleDuelTestFixture
{
    private GameSessionData session;

    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        session = GameSession.StartNew();
        // Elaborar antes de cargar el Bosque, como en la escena Alquimia.
        var rig = CraftingRig.Create();
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 1), Is.True);
        rig.Controller.CraftSelectedFormula();
        rig.Destroy();
        Assert.That(session.Progression.Prepared, Is.True);
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void PreparedInAlchemy_BosqueCanBeginDuel()
    {
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(sequence.CanBeginDuel, Is.True);
        Assert.That(stock.GetQuantity(PotionEffect.Fuego), Is.Zero, "Ingrediente gastado en Alquimia.");
        Assert.That(charges.GetCharges(PotionEffect.Fuego), Is.EqualTo(session.FireSlot.Charges));
    }
}

// Adaptadores de la partida y controlador sin secuencia, creados por codigo.
public sealed class CraftingRig
{
    private GameObject stockObject, uiObject;
    public PotionCraftingController Controller { get; private set; }
    public Text Result { get; private set; }
    public Text Selection { get; private set; }

    public static CraftingRig Create()
    {
        var rig = new CraftingRig();
        rig.stockObject = new GameObject("Inventario de prueba");
        var inventory = rig.stockObject.AddComponent<PlayerIngredientInventory>();
        var equipment = rig.stockObject.AddComponent<EquippedPotionCharges>();

        rig.uiObject = new GameObject("Mesa de prueba", typeof(RectTransform));
        rig.uiObject.SetActive(false);
        rig.Controller = rig.uiObject.AddComponent<PotionCraftingController>();
        rig.Result = NewText(rig.uiObject, "Resultado");
        rig.Selection = NewText(rig.uiObject, "Seleccion");
        Set(rig.Controller, "inventory", inventory);
        Set(rig.Controller, "equipment", equipment);
        Set(rig.Controller, "resultText", rig.Result);
        Set(rig.Controller, "selectionText", rig.Selection);
        rig.uiObject.SetActive(true); // Awake captura la partida
        return rig;
    }

    public void Destroy()
    {
        if (uiObject != null) Object.DestroyImmediate(uiObject);
        if (stockObject != null) Object.DestroyImmediate(stockObject);
    }

    private static Text NewText(GameObject parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent.transform, false);
        return go.GetComponent<Text>();
    }

    private static void Set(object owner, string field, object value) =>
        owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
}
