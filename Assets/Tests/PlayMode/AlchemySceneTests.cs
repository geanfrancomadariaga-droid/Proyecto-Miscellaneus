using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Comprueba lo que guardo "Integrar mesa de alquimia" y la elaboracion desde su UI.
[Category("Integration")]
public class AlchemySceneTests
{
    private const string AlchemyPath = "Assets/Scenes/Alquimia.unity";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private Scene loaded;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GameSession.End();
        if (loaded.IsValid() && loaded.isLoaded)
            yield return SceneManager.UnloadSceneAsync(loaded);
    }

    [UnityTest]
    public IEnumerator SavedScene_TableIsWiredToSessionAdapters_WithoutPlayer()
    {
        yield return Load();

        var stock = loaded.GetRootGameObjects().Single(go => go.name == "Inventario de la partida");
        var inventory = stock.GetComponent<PlayerIngredientInventory>();
        var equipment = stock.GetComponent<EquippedPotionCharges>();
        Assert.That(inventory, Is.Not.Null);
        Assert.That(equipment, Is.Not.Null);
        // No es un jugador: nada que se mueva, choque, reciba dano o se dibuje.
        Assert.That(stock.GetComponent<Rigidbody2D>(), Is.Null);
        Assert.That(stock.GetComponent<Collider2D>(), Is.Null);
        Assert.That(stock.GetComponent<Health>(), Is.Null);
        Assert.That(stock.GetComponent<PlayerController>(), Is.Null);
        Assert.That(stock.GetComponent<SpriteRenderer>(), Is.Null);
        Assert.That(All<DuelSequenceController>(), Is.Empty);

        var crafting = All<PotionCraftingController>().Single();
        Assert.That(crafting.name, Is.EqualTo("Mesa de alquimia"));
        Assert.That(Field(crafting, "inventory"), Is.SameAs(inventory));
        Assert.That(Field(crafting, "equipment"), Is.SameAs(equipment));
        Assert.That(Field(crafting, "sequence"), Is.Null, "Sin secuencia: reglas de la partida.");
        Assert.That(((Text)Field(crafting, "selectionText")).name, Is.EqualTo("TextFormulaSeleccionada"));
        Assert.That(((Text)Field(crafting, "resultText")).name, Is.EqualTo("TextResultadoElaboracion"));

        AssertClick("ButtonCambiarBase", "CAMBIAR BASE", crafting, nameof(crafting.NextBase));
        AssertClick("ButtonCambiarEfecto", "CAMBIAR EFECTO", crafting, nameof(crafting.NextEffect));
        AssertClick("ButtonCambiarModificador", "CAMBIAR MOD.", crafting, nameof(crafting.ToggleModifier));
        AssertClick("ButtonElaborarFormula", "ELABORAR FÓRMULA", crafting, nameof(crafting.CraftSelectedFormula));
        AssertClick("Retirar carga", "RETIRAR 1 CARGA\nDEL EFECTO ELEGIDO", crafting,
            nameof(crafting.RemoveOneConflictingCharge));
        Assert.That(All<Button>().Any(b => b.name == "ButtonElaborarBomba"), Is.False);

        var ingredientsHUD = All<IngredientInventoryHUD>().Single();
        Assert.That(Field(ingredientsHUD, "inventory"), Is.SameAs(inventory));
        Assert.That(((Text)Field(ingredientsHUD, "fireText")).name, Is.EqualTo("TextIngredienteFuego"));
        Assert.That(((Text)Field(ingredientsHUD, "frostText")).name, Is.EqualTo("TextIngredienteEscarcha"));
        Assert.That(((Text)Field(ingredientsHUD, "sapText")).name, Is.EqualTo("TextIngredienteSavia"));
        var chargesHUD = All<PotionChargesHUD>().Single();
        Assert.That(Field(chargesHUD, "charges"), Is.SameAs(equipment));
        Assert.That(((Text)Field(chargesHUD, "fireText")).name, Is.EqualTo("TextCargaFuego"));
        Assert.That(((Text)Field(chargesHUD, "frostText")).name, Is.EqualTo("TextCargaEscarcha"));
        Assert.That(((Text)Field(chargesHUD, "sapText")).name, Is.EqualTo("TextCargaSavia"));

        var back = All<NavigationButton>().Single();
        Assert.That(back.Destination, Is.EqualTo(GameScene.Tienda));
    }

    [UnityTest]
    public IEnumerator WithSession_CraftFromUI_AddsChargeToSessionAndPrepares()
    {
        // Como en el juego: el Bosque ya entrego las cargas iniciales y se recolecto Fuego.
        GameSessionData session = GameSession.StartNew();
        Assert.That(session.TryClaimStartingCharges(), Is.True);
        Assert.That(session.FireSlot.TryAdd(new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego), 5), Is.True);
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 2), Is.True);
        yield return Load();

        All<Button>().Single(b => b.name == "ButtonElaborarFormula").onClick.Invoke();
        yield return null;

        Assert.That(session.FireSlot.Charges, Is.EqualTo(6));
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(1));
        Assert.That(session.Progression.Prepared, Is.True);
        Assert.That(TextNamed("TextResultadoElaboracion").text, Is.EqualTo("Bomba de Fuego preparada (+1)"));
        Assert.That(TextNamed("TextIngredienteFuego").text, Is.EqualTo("Fuego: 1"));
        Assert.That(TextNamed("TextCargaFuego").text, Is.EqualTo("Bomba · Fuego: 6"));
    }

    [UnityTest]
    public IEnumerator WithSession_SapLocked_RejectedFromUI()
    {
        GameSessionData session = GameSession.StartNew();
        Assert.That(session.Inventory.TryAdd(PotionEffect.Savia, 1), Is.True);
        yield return Load();

        var effect = All<Button>().Single(b => b.name == "ButtonCambiarEfecto");
        effect.onClick.Invoke();
        effect.onClick.Invoke(); // Bomba + Savia
        All<Button>().Single(b => b.name == "ButtonElaborarFormula").onClick.Invoke();

        Assert.That(TextNamed("TextResultadoElaboracion").text,
            Is.EqualTo("La bruja todavía no ha desbloqueado esta fórmula."));
        Assert.That(session.Inventory.GetQuantity(PotionEffect.Savia), Is.EqualTo(1));
        Assert.That(session.Progression.Prepared, Is.False);
    }

    [UnityTest]
    public IEnumerator WithoutSession_LoadsWithoutErrors()
    {
        yield return Load();
        yield return null;

        Assert.That(TextNamed("TextCargaFuego").text, Is.EqualTo("Bomba · Fuego: 5"), "Reservas propias.");
        LogAssert.NoUnexpectedReceived();
    }

    private IEnumerator Load()
    {
        yield return SceneManager.LoadSceneAsync(AlchemyPath, LoadSceneMode.Additive);
        loaded = SceneManager.GetSceneByPath(AlchemyPath);
        Assert.That(loaded.IsValid() && loaded.isLoaded, Is.True, AlchemyPath);
    }

    private void AssertClick(string name, string caption, Object target, string method)
    {
        var button = All<Button>().Single(b => b.name == name);
        Assert.That(button.GetComponentInChildren<Text>(true).text, Is.EqualTo(caption), name);
        Assert.That(button.onClick.GetPersistentEventCount(), Is.EqualTo(1), name);
        Assert.That(button.onClick.GetPersistentTarget(0), Is.SameAs(target), name);
        Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo(method), name);
    }

    private Text TextNamed(string name) => All<Text>().Single(t => t.name == name);

    private static object Field(Object owner, string name) =>
        owner.GetType().GetField(name, Private).GetValue(owner);

    private T[] All<T>() where T : Component => loaded.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
}
