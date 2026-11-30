using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

[Category("Integration")]
public class PlayerProximityZoneTests
{
    private const string MissingTriggerError =
        "PlayerProximityZone: necesita un Collider2D con Is Trigger activado " +
        "en el mismo objeto. El componente se desactivara.";

    private Scene testScene;
    private PhysicsScene2D physicsScene;
    private GameObject player;
    private Rigidbody2D playerBody;
    private GameObject zoneObject;
    private PlayerProximityZone zone;
    private int changes;

    [SetUp]
    public void SetUp()
    {
        changes = 0;
        // Fisica real y aislada: no simula ni modifica SampleScene.
        testScene = SceneManager.CreateScene("PlayerProximityZoneTests",
            new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physicsScene = testScene.GetPhysicsScene2D();

        player = CreateObject("Player");
        player.transform.position = Vector2.left * 4f;
        playerBody = AddBody(player);
        player.AddComponent<BoxCollider2D>();
        player.AddComponent<PlayerIngredientInventory>();

        zoneObject = CreateObject("Zone");
        zoneObject.AddComponent<BoxCollider2D>().isTrigger = true;
        zone = zoneObject.AddComponent<PlayerProximityZone>();
        zone.Changed += () => changes++;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        // Descargar la escena destruye todos los objetos creados.
        if (testScene.IsValid() && testScene.isLoaded)
            yield return SceneManager.UnloadSceneAsync(testScene);
    }

    [Test]
    public void PlayerEnters_InsideAndChangedOnce()
    {
        Step();
        Assert.That(zone.PlayerInside, Is.False);

        MoveBody(playerBody, Vector2.zero);
        Step(); // Seguir dentro no repite el evento.

        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void PlayerLeaves_OutsideAndChangedAgain()
    {
        Step();
        MoveBody(playerBody, Vector2.zero);

        MoveBody(playerBody, Vector2.right * 4f);

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public void EnemyBody_DoesNotChangeAnything()
    {
        GameObject enemy = CreateObject("Enemy");
        enemy.transform.position = Vector2.down * 4f;
        Rigidbody2D enemyBody = AddBody(enemy);
        enemy.AddComponent<BoxCollider2D>();
        enemy.AddComponent<Health>();
        Step();

        MoveBody(enemyBody, Vector2.zero);

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void PlayerTriggerCollider_IsIgnored()
    {
        // Un trigger del jugador (por ejemplo, un area de ataque) no es su cuerpo.
        GameObject reach = CreateChild(player, "AttackArea", Vector2.right * 3f);
        reach.AddComponent<BoxCollider2D>().isTrigger = true;
        Step();

        MoveBody(playerBody, Vector2.left * 3f); // Solo el area de ataque toca la zona.

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void PlayerWithTwoColliders_LeavesOnlyWhenLastExits()
    {
        // Zona ancha (-1.5..1.5) y dos colliders hijos pequenos separados por 2 unidades.
        zoneObject.GetComponent<BoxCollider2D>().size = new Vector2(3f, 1f);
        Object.DestroyImmediate(player.GetComponent<BoxCollider2D>());
        CreateChild(player, "LeftBody", Vector2.left).AddComponent<BoxCollider2D>().size = Vector2.one * 0.5f;
        CreateChild(player, "RightBody", Vector2.right).AddComponent<BoxCollider2D>().size = Vector2.one * 0.5f;
        Step();

        MoveBody(playerBody, Vector2.left * 2f); // Entra el derecho.
        Assert.That(zone.PlayerInside, Is.True);
        MoveBody(playerBody, Vector2.zero); // Entra tambien el izquierdo.
        MoveBody(playerBody, Vector2.right * 2f); // Sale el derecho; el izquierdo sigue dentro.
        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(changes, Is.EqualTo(1));

        MoveBody(playerBody, Vector2.right * 4f); // Sale el ultimo.

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public void ZoneDisabledWithPlayerInside_ClearsAndRaisesChanged()
    {
        Step();
        MoveBody(playerBody, Vector2.zero);

        zone.enabled = false;

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(2));
    }

    [Test]
    public void ZoneReenabledWithPlayerInside_DetectsPlayerAgain()
    {
        Step();
        MoveBody(playerBody, Vector2.zero);
        zone.enabled = false;

        // Unity no repite OnTriggerEnter2D: la zona debe recuperar el solapamiento.
        zone.enabled = true;

        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(changes, Is.EqualTo(3));
    }

    [UnityTest]
    public IEnumerator PlayerDeactivatedInside_IsNotInsideForever()
    {
        Step();
        MoveBody(playerBody, Vector2.zero);

        player.SetActive(false);
        yield return null; // Update revisa los contactos aunque no llegue OnTriggerExit2D.

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(2), "La salida se notifica una sola vez.");

        player.SetActive(true);
        Step();
        Assert.That(zone.PlayerInside, Is.True);
    }

    [UnityTest]
    public IEnumerator PlayerDestroyedInside_IsNotInsideForever()
    {
        Step();
        MoveBody(playerBody, Vector2.zero);

        Object.Destroy(player);
        yield return null; // Destroy se procesa al terminar el fotograma.
        yield return null; // Update del fotograma siguiente.

        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(changes, Is.EqualTo(2), "La salida se notifica una sola vez.");
    }

    [Test]
    public void ColliderWithoutTrigger_LogsErrorAndDisables()
    {
        GameObject solid = CreateObject("SolidZone");
        solid.AddComponent<BoxCollider2D>();

        LogAssert.Expect(LogType.Error, MissingTriggerError);
        var invalid = solid.AddComponent<PlayerProximityZone>();

        Assert.That(invalid.enabled, Is.False);
        Assert.That(invalid.PlayerInside, Is.False);
    }

    [Test]
    public void MissingCollider_LogsErrorAndDisables()
    {
        GameObject empty = CreateObject("EmptyZone");

        LogAssert.Expect(LogType.Error, MissingTriggerError);
        var invalid = empty.AddComponent<PlayerProximityZone>();

        Assert.That(invalid.enabled, Is.False);
    }

    private GameObject CreateObject(string name)
    {
        var gameObject = new GameObject(name);
        SceneManager.MoveGameObjectToScene(gameObject, testScene);
        return gameObject;
    }

    private static GameObject CreateChild(GameObject parent, string name, Vector2 localPosition)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent.transform, false);
        child.transform.localPosition = localPosition;
        return child;
    }

    private static Rigidbody2D AddBody(GameObject gameObject)
    {
        var body = gameObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        return body;
    }

    private void MoveBody(Rigidbody2D body, Vector2 position)
    {
        body.position = position;
        body.WakeUp();
        Step();
    }

    private void Step()
    {
        Physics2D.SyncTransforms();
        Assert.That(physicsScene.Simulate(0.02f), Is.True);
    }
}
