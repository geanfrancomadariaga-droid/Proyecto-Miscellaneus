using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Escena guardada por "Integrar entrada a la tienda" y viaje de ida y vuelta con la misma partida.
// Las comprobaciones no fijan posiciones: los objetos colocables se pueden mover en el Editor.
[Category("Integration")]
public class ShopRoundTripTests : SampleDuelTestFixture
{
    private GameSessionData session;
    private bool reusingSession;

    protected override AsyncOperation LoadAdditive(int index)
    {
        if (!reusingSession)
            session = GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        reusingSession = false;
        GameSession.End();
    }

    [Test]
    public void SavedScene_HasEntranceReturnArrivalAndSingleNavigator()
    {
        var navigators = All<SceneNavigator>();
        Assert.That(navigators.Length, Is.EqualTo(1), "Un unico SceneNavigator en el Bosque.");

        GameObject entranceObject = RootNamed("Entrada a la tienda");
        var area = entranceObject.GetComponent<BoxCollider2D>();
        Assert.That(area.isTrigger, Is.True);
        Assert.That(area.size, Is.EqualTo(new Vector2(2f, 2f)));
        var zone = entranceObject.GetComponent<PlayerProximityZone>();
        var entrance = entranceObject.GetComponent<ShopEntrancePoint>();
        Assert.That(Field(entrance, typeof(InteractionPoint), "zone"), Is.SameAs(zone));
        Assert.That(Field(entrance, typeof(ShopEntrancePoint), "sequence"), Is.SameAs(sequence));
        Assert.That(Field(entrance, typeof(ShopEntrancePoint), "navigator"), Is.SameAs(navigators[0]));
        var back = (Transform)Field(entrance, typeof(ShopEntrancePoint), "returnPoint");
        Assert.That(back.name, Is.EqualTo("Retorno de la tienda"));
        Assert.That(back.parent, Is.SameAs(entranceObject.transform));
        var door = (SpriteRenderer)Field(entrance, typeof(ShopEntrancePoint), "marker");
        Assert.That(door.transform.parent, Is.SameAs(entranceObject.transform));

        // Un jugador de 1x1 en el punto de retorno no toca la zona de la entrada.
        var playerBox = new Bounds(back.position, new Vector3(1f, 1f, 10f));
        Assert.That(area.bounds.Intersects(playerBox), Is.False, "El retorno debe quedar fuera de la zona.");

        var arrival = RootNamed("Llegada al Bosque").GetComponent<BosqueEntryPoint>();
        Assert.That(Field(arrival, typeof(BosqueEntryPoint), "player"), Is.SameAs(player.GetComponent<Rigidbody2D>()));
        Assert.That(player.GetComponent<PlayerHealthSessionSync>(), Is.Not.Null);

        var prompt = All<InteractionPromptUI>().Single();
        var points = (InteractionPoint[])Field(prompt, typeof(InteractionPromptUI), "points");
        Assert.That(points.Take(3).All(p => p is RivalInteractionPoint), Is.True, "Los tres retos siguen primero.");
        Assert.That(points.Last(), Is.SameAs(entrance));

        // Retirados en T16.
        Assert.That(All<Button>().Any(b => b.name == "Comenzar duelo"), Is.False);
        Assert.That(All<Button>().Any(b => b.name == "Acción de campo"), Is.False);
    }

    [UnityTest]
    public IEnumerator RoundTrip_KeepsInventoryChargesHealthProgress_AndUsesReturnPoint()
    {
        // Partida en curso: recolectar, recibir dano, elaborar y ganar el duelo 1.
        Supply();
        player.TakeDamage(30);
        crafting.CraftFireBomb();
        sequence.BeginDuel();
        DefeatOpponent();
        sequence.ContinueToPreparation();
        int[] quantities = Quantities();
        int[] charged = Charges();
        int health = player.CurrentHealth;
        Assert.That(health, Is.LessThan(player.MaxHealth));

        // Ir a la entrada y pulsar ENTRAR A LA TIENDA en el boton contextual real.
        var entrance = All<ShopEntrancePoint>().Single();
        var navigator = new GameObject("Navegador de prueba").AddComponent<SceneNavigatorTestDouble>();
        typeof(ShopEntrancePoint).GetField("navigator", Private).SetValue(entrance, navigator);
        yield return MoveBody(entrance.transform.position);
        var prompt = All<InteractionPromptUI>().Single();
        var button = (Button)Field(prompt, typeof(InteractionPromptUI), "button");
        button.onClick.Invoke();
        Assert.That(navigator.LastLoaded, Is.EqualTo("Tienda"));
        Vector2 expectedReturn = ((Transform)Field(entrance, typeof(ShopEntrancePoint), "returnPoint")).position;

        // Tienda y Alquimia no tocan la partida: volver al Bosque es cargar SampleScene con la misma sesion.
        SceneManager.SetActiveScene(original);
        yield return SceneManager.UnloadSceneAsync(sample);
        reusingSession = true;
        yield return LoadCopy(SceneUtility.GetBuildIndexByScenePath(ScenePath));
        reusingSession = false;

        var body = player.GetComponent<Rigidbody2D>();
        Assert.That(Vector2.Distance(body.position, expectedReturn), Is.LessThan(.001f), "Aparece en el retorno.");
        Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
        Assert.That(session.HasReturnPoint, Is.False, "El punto se consume una sola vez.");
        Assert.That(Quantities(), Is.EqualTo(quantities), "Ingredientes");
        Assert.That(Charges(), Is.EqualTo(charged), "Cargas");
        Assert.That(player.CurrentHealth, Is.EqualTo(health), "Vida reducida");
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(sequence.CurrentDuel, Is.EqualTo(2));
        Assert.That(sequence.SapUnlocked, Is.True);

        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        var newEntrance = All<ShopEntrancePoint>().Single();
        Assert.That(newEntrance.GetComponent<PlayerProximityZone>().PlayerInside, Is.False,
            "El jugador colocado no queda dentro de la entrada.");
    }

    private int[] Quantities() => new[] { PotionEffect.Fuego, PotionEffect.Escarcha, PotionEffect.Savia }
        .Select(stock.GetQuantity).ToArray();

    private int[] Charges() => new[] { PotionEffect.Fuego, PotionEffect.Escarcha, PotionEffect.Savia }
        .Select(charges.GetCharges).ToArray();

    private IEnumerator MoveBody(Vector2 position)
    {
        var body = player.GetComponent<Rigidbody2D>();
        body.position = position;
        body.linearVelocity = Vector2.zero;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }

    private GameObject RootNamed(string name) => sample.GetRootGameObjects().Single(go => go.name == name);

    private static object Field(object owner, System.Type type, string name) =>
        type.GetField(name, Private).GetValue(owner);
}
