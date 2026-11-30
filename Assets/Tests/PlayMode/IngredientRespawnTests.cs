using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Reaparición de un punto de recolección: física real y aislada, como IngredientPickupTests.
[Category("Integration")]
public class IngredientRespawnTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Id = "Pickup_Prueba_01";
    private Scene testScene;
    private PhysicsScene2D physicsScene;
    private GameObject player, pickupObject;
    private Rigidbody2D playerBody;
    private PlayerIngredientInventory inventory;
    private IngredientPickup pickup;
    private float originalScale;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        originalScale = Time.timeScale;
        Time.timeScale = 1f;
        testScene = SceneManager.CreateScene("IngredientRespawnTests", new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physicsScene = testScene.GetPhysicsScene2D();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = originalScale;
        GameSession.End();
        if (testScene.IsValid() && testScene.isLoaded)
            yield return SceneManager.UnloadSceneAsync(testScene);
    }

    [Test]
    public void Collect_GivesOne_AndHidesSpriteAndTrigger()
    {
        CreatePlayer();
        CreatePickup(30f);

        Enter();

        Assert.That(inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(1));
        Assert.That(pickup.IsAvailable, Is.False);
        Assert.That(pickupObject.GetComponent<SpriteRenderer>().enabled, Is.False);
        Assert.That(pickupObject.GetComponent<Collider2D>().enabled, Is.False);
        Assert.That(pickupObject.activeSelf, Is.True, "No se desactiva el objeto: la Savia usa SetActive.");
    }

    [UnityTest]
    public IEnumerator Hidden_CannotCollectAgain_UntilItRespawns()
    {
        CreatePlayer();
        CreatePickup(.3f);
        Enter();
        MovePlayer(Vector2.left * 4f);
        MovePlayer(Vector2.zero);
        Assert.That(inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(1), "Oculto: no se recoge.");

        yield return new WaitForSeconds(.4f);
        Assert.That(pickup.IsAvailable, Is.True);
        Assert.That(pickupObject.GetComponent<SpriteRenderer>().enabled, Is.True);

        MovePlayer(Vector2.left * 4f);
        MovePlayer(Vector2.zero);
        Assert.That(inventory.GetQuantity(PotionEffect.Fuego), Is.EqualTo(2));
    }

    // Volver de la Tienda: la escena crea otro punto con el mismo id y la partida conserva el tiempo.
    [UnityTest]
    public IEnumerator WithSession_NewInstanceWithSameId_StaysHiddenUntilTime()
    {
        GameSessionData session = GameSession.StartNew();
        CreatePlayer();
        CreatePickup(.4f);
        Enter();
        Assert.That(session.TryGetIngredientRespawn(Id, out float at), Is.True);
        Assert.That(at, Is.EqualTo(Time.time + .4f).Within(.05f));

        Object.DestroyImmediate(pickupObject);
        CreatePickup(.4f);
        Assert.That(pickup.IsAvailable, Is.False, "Sigue esperando al volver a la escena.");

        yield return new WaitForSeconds(.5f);
        Assert.That(pickup.IsAvailable, Is.True);
        Assert.That(session.TryGetIngredientRespawn(Id, out _), Is.False, "El temporizador se olvida al reaparecer.");
    }

    [Test]
    public void WithSession_ExpiredTime_AppearsAtOnce()
    {
        GameSessionData session = GameSession.StartNew();
        session.SetIngredientRespawn(Id, Time.time - 1f);

        CreatePickup(30f);

        Assert.That(pickup.IsAvailable, Is.True);
        Assert.That(session.TryGetIngredientRespawn(Id, out _), Is.False);
    }

    [UnityTest]
    public IEnumerator Paused_DoesNotRespawn_UntilResumed()
    {
        CreatePlayer();
        CreatePickup(.2f);
        Enter();

        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(pickup.IsAvailable, Is.False, "Time.time no avanza en pausa.");

        Time.timeScale = 1f;
        yield return new WaitForSeconds(.3f);
        Assert.That(pickup.IsAvailable, Is.True);
    }

    // Como la Savia: el punto está inactivo cuando vence el tiempo y se activa después.
    [UnityTest]
    public IEnumerator InactiveWhenTimeExpires_AppearsWhenActivated()
    {
        GameSession.StartNew();
        CreatePlayer();
        CreatePickup(.2f);
        Enter();
        pickupObject.SetActive(false);

        yield return new WaitForSeconds(.3f);
        pickupObject.SetActive(true);

        Assert.That(pickup.IsAvailable, Is.True);
        Assert.That(pickupObject.GetComponent<Collider2D>().enabled, Is.True);
    }

    [Test]
    public void SessionTable_IgnoresEmptyIds()
    {
        var session = new GameSessionData();
        session.SetIngredientRespawn("", 5f);
        session.SetIngredientRespawn(null, 5f);

        Assert.That(session.TryGetIngredientRespawn("", out _), Is.False);
        Assert.That(session.TryGetIngredientRespawn(null, out _), Is.False);
        Assert.DoesNotThrow(() => session.ClearIngredientRespawn(null));
    }

    private void CreatePlayer()
    {
        player = Create("Jugador de prueba");
        player.transform.position = Vector2.left * 4f;
        playerBody = player.AddComponent<Rigidbody2D>();
        playerBody.gravityScale = 0f;
        player.AddComponent<BoxCollider2D>();
        inventory = player.AddComponent<PlayerIngredientInventory>();
    }

    private void CreatePickup(float seconds)
    {
        pickupObject = Create("Punto de prueba");
        pickupObject.SetActive(false);
        pickupObject.AddComponent<SpriteRenderer>();
        var area = pickupObject.AddComponent<BoxCollider2D>();
        area.isTrigger = true;
        // Sin sprite, Unity ajustaría el collider a tamaño cero: se fija como en IngredientPickupTests.
        area.size = Vector2.one;
        pickup = pickupObject.AddComponent<IngredientPickup>();
        typeof(IngredientPickup).GetField("renewable", Private).SetValue(pickup, true);
        typeof(IngredientPickup).GetField("respawnSeconds", Private).SetValue(pickup, seconds);
        typeof(IngredientPickup).GetField("pointId", Private).SetValue(pickup, Id);
        pickupObject.SetActive(true); // Awake captura la partida y OnEnable recupera su tiempo.
    }

    private GameObject Create(string name)
    {
        var created = new GameObject(name);
        SceneManager.MoveGameObjectToScene(created, testScene);
        return created;
    }

    private void Enter()
    {
        Step();
        MovePlayer(Vector2.zero);
    }

    private void MovePlayer(Vector2 position)
    {
        playerBody.position = position;
        playerBody.WakeUp();
        Step();
    }

    private void Step()
    {
        Physics2D.SyncTransforms();
        Assert.That(physicsScene.Simulate(0.02f), Is.True);
    }
}

// Los nueve puntos de la escena guardada tienen id único (su nombre) y reaparecen a los 30 s.
[Category("Integration")]
public class IngredientRespawnSceneTests : SampleDuelTestFixture
{
    [Test]
    public void SavedScene_EveryPointHasUniqueIdAndThirtySeconds()
    {
        var pickups = All<IngredientPickup>();
        Assert.That(pickups.Length, Is.EqualTo(9));
        foreach (var pickup in pickups)
        {
            Assert.That(pickup.PointId, Is.EqualTo(pickup.name));
            Assert.That(typeof(IngredientPickup).GetField("respawnSeconds", Private).GetValue(pickup), Is.EqualTo(30f), pickup.name);
            Assert.That(typeof(IngredientPickup).GetField("renewable", Private).GetValue(pickup), Is.True, pickup.name);
        }
        Assert.That(pickups.Select(p => p.PointId).Distinct().Count(), Is.EqualTo(pickups.Length));
    }
}
