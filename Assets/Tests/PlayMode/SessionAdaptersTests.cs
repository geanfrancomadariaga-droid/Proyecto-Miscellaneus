using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Simula varias cargas de escena creando y destruyendo componentes, sin cargar escenas.
[Category("Integration")]
public class SessionAdaptersTests
{
    private const string InitializeIgnoredWarning =
        "EquippedPotionCharges: Initialize se ignora con una partida activa; " +
        "las cargas pertenecen a GameSession.";
    private const string OtherFormulaWarning =
        "EquippedPotionCharges: la reserva de Fuego de la partida tiene otra formula; " +
        "no se entregaron las cargas iniciales.";

    private static readonly PotionFormula FireBomb =
        new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego);
    private static readonly PotionFormula FireVial =
        new PotionFormula(PotionBase.Vial, PotionEffect.Fuego);
    private static readonly PotionFormula FrostVial =
        new PotionFormula(PotionBase.Vial, PotionEffect.Escarcha);

    private readonly List<GameObject> created = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        DestroyCreated();
    }

    [TearDown]
    public void TearDown()
    {
        GameSession.End();
        DestroyCreated();
    }

    [Test]
    public void NoSession_InventoriesAreIndependent()
    {
        PlayerIngredientInventory first = CreateInventory();
        PlayerIngredientInventory second = CreateInventory();

        Assert.That(first.TryAdd(PotionEffect.Fuego, 3), Is.True);

        Assert.That(first.GetQuantity(PotionEffect.Fuego), Is.EqualTo(3));
        Assert.That(second.GetQuantity(PotionEffect.Fuego), Is.EqualTo(0));
    }

    [Test]
    public void NoSession_ChargesStartWithInitialCharges_AndInitializeStillResets()
    {
        EquippedPotionCharges first = CreateCharges(4);
        EquippedPotionCharges second = CreateCharges(4);

        Assert.That(first.TryConsumeCharge(), Is.True);
        Assert.That(first.RemainingCharges, Is.EqualTo(3));
        Assert.That(second.RemainingCharges, Is.EqualTo(4));

        first.Initialize(7);

        Assert.That(first.RemainingCharges, Is.EqualTo(7));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void WithSession_TwoInventories_ShareSessionInventory()
    {
        GameSessionData session = GameSession.StartNew();
        PlayerIngredientInventory first = CreateInventory();
        Assert.That(first.TryAdd(PotionEffect.Fuego, 3), Is.True);
        Object.DestroyImmediate(first.gameObject);

        // Segunda "carga de escena".
        PlayerIngredientInventory second = CreateInventory();

        Assert.That(second.GetQuantity(PotionEffect.Fuego), Is.EqualTo(3));
        Assert.That(second.TryConsume(PotionEffect.Fuego, 1), Is.True);
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(2));
    }

    [Test]
    public void WithSession_TwoCharges_ShareSessionSlots()
    {
        GameSessionData session = GameSession.StartNew();
        EquippedPotionCharges first = CreateCharges(5);
        Assert.That(first.TryConsumeCharge(), Is.True);
        Assert.That(first.TryAdd(FrostVial, 2), Is.True);
        Object.DestroyImmediate(first.gameObject);

        EquippedPotionCharges second = CreateCharges(5);

        Assert.That(second.GetCharges(PotionEffect.Fuego), Is.EqualTo(4));
        Assert.That(second.GetActiveFormula(PotionEffect.Fuego), Is.EqualTo(FireBomb));
        Assert.That(second.GetCharges(PotionEffect.Escarcha), Is.EqualTo(2));
        Assert.That(session.FireSlot.Charges, Is.EqualTo(4));
        Assert.That(session.FrostSlot.Charges, Is.EqualTo(2));
    }

    [Test]
    public void WithSession_SecondInstance_DoesNotGrantStartingChargesAgain()
    {
        GameSessionData session = GameSession.StartNew();
        Assert.That(session.StartingChargesGranted, Is.False);

        EquippedPotionCharges first = CreateCharges(5);
        Assert.That(first.RemainingCharges, Is.EqualTo(5));
        Assert.That(session.StartingChargesGranted, Is.True);

        // Sin consumir nada, una segunda entrega daria 10.
        EquippedPotionCharges second = CreateCharges(5);

        Assert.That(second.RemainingCharges, Is.EqualTo(5));
        Assert.That(session.FireSlot.Charges, Is.EqualTo(5));
    }

    [Test]
    public void StartNew_AllowsStartingChargesInNewGame()
    {
        GameSessionData oldSession = GameSession.StartNew();
        EquippedPotionCharges first = CreateCharges(5);
        Assert.That(first.TryConsumeCharge(), Is.True);

        GameSessionData newSession = GameSession.StartNew();
        Assert.That(newSession.StartingChargesGranted, Is.False);
        EquippedPotionCharges second = CreateCharges(5);

        Assert.That(second.RemainingCharges, Is.EqualTo(5));
        Assert.That(newSession.StartingChargesGranted, Is.True);
        Assert.That(oldSession.FireSlot.Charges, Is.EqualTo(4));
    }

    [Test]
    public void WithSession_Initialize_DoesNotChangeCharges_AndWarns()
    {
        GameSessionData session = GameSession.StartNew();
        EquippedPotionCharges charges = CreateCharges(3);

        LogAssert.Expect(LogType.Warning, InitializeIgnoredWarning);
        charges.Initialize(7);
        LogAssert.Expect(LogType.Warning, InitializeIgnoredWarning);
        charges.Initialize(0);

        Assert.That(charges.RemainingCharges, Is.EqualTo(3));
        Assert.That(session.FireSlot.Charges, Is.EqualTo(3));
        Assert.That(session.FireSlot.ActiveFormula, Is.EqualTo(FireBomb));
    }

    [Test]
    public void WithSession_OtherFireFormula_MarksGrantedAndWarnsOnce()
    {
        GameSessionData session = GameSession.StartNew();
        Assert.That(session.FireSlot.TryAdd(FireVial, 2), Is.True);

        LogAssert.Expect(LogType.Warning, OtherFormulaWarning);
        EquippedPotionCharges first = CreateCharges(5);

        Assert.That(session.StartingChargesGranted, Is.True);
        Assert.That(first.GetCharges(PotionEffect.Fuego), Is.EqualTo(2));
        Assert.That(first.GetActiveFormula(PotionEffect.Fuego), Is.EqualTo(FireVial));

        // La segunda instancia no reintenta la entrega ni repite el aviso.
        EquippedPotionCharges second = CreateCharges(5);
        Assert.That(second.GetCharges(PotionEffect.Fuego), Is.EqualTo(2));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void SessionCreatedAfterAwake_IsNotDetected()
    {
        EquippedPotionCharges charges = CreateCharges(5);
        PlayerIngredientInventory inventory = CreateInventory();
        Assert.That(inventory.TryAdd(PotionEffect.Savia, 1), Is.True);

        GameSessionData session = GameSession.StartNew();

        Assert.That(charges.RemainingCharges, Is.EqualTo(5));
        Assert.That(session.FireSlot.Charges, Is.EqualTo(0));
        Assert.That(session.StartingChargesGranted, Is.False);
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Savia), Is.EqualTo(0));
    }

    private PlayerIngredientInventory CreateInventory()
    {
        var gameObject = new GameObject("SessionAdaptersInventory");
        created.Add(gameObject);
        return gameObject.AddComponent<PlayerIngredientInventory>();
    }

    private EquippedPotionCharges CreateCharges(int initialCharges)
    {
        var gameObject = new GameObject("SessionAdaptersCharges");
        created.Add(gameObject);
        gameObject.SetActive(false);
        var charges = gameObject.AddComponent<EquippedPotionCharges>();
        // Simula el valor serializado del Inspector antes de ejecutar Awake.
        typeof(EquippedPotionCharges).GetField("initialCharges",
            BindingFlags.Instance | BindingFlags.NonPublic).SetValue(charges, initialCharges);
        gameObject.SetActive(true);
        return charges;
    }

    private void DestroyCreated()
    {
        foreach (GameObject gameObject in created)
        {
            if (gameObject != null)
                Object.DestroyImmediate(gameObject);
        }
        created.Clear();
    }
}
