using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Objetos creados por codigo: no dependen de donde este el jugador en el mapa.
[Category("Integration")]
public class BosqueEntryPointTests
{
    private static readonly Vector2 StartPosition = new Vector2(7f, 7f);
    private GameObject playerObject, entryObject;
    private Rigidbody2D body;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        playerObject = new GameObject("Jugador de prueba");
        playerObject.transform.position = new Vector3(StartPosition.x, StartPosition.y, 2f);
        body = playerObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
    }

    [TearDown]
    public void TearDown()
    {
        GameSession.End();
        if (entryObject != null) Object.DestroyImmediate(entryObject);
        if (playerObject != null) Object.DestroyImmediate(playerObject);
    }

    [UnityTest]
    public IEnumerator WithReturnPoint_PlacesPlayerWithZeroVelocity_AndConsumesPoint()
    {
        GameSessionData session = GameSession.StartNew();
        var point = new Vector2(-3f, 2f);
        session.SetReturnPoint(point);
        body.linearVelocity = new Vector2(5f, -5f);

        CreateEntry(body);
        yield return null; // Start

        Assert.That(body.position, Is.EqualTo(point));
        Assert.That((Vector2)playerObject.transform.position, Is.EqualTo(point));
        Assert.That(playerObject.transform.position.z, Is.EqualTo(2f), "Conserva la profundidad.");
        Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
        Assert.That(session.HasReturnPoint, Is.False);
    }

    [UnityTest]
    public IEnumerator WithoutReturnPoint_DoesNotMovePlayer()
    {
        GameSession.StartNew();

        CreateEntry(body);
        yield return null;

        Assert.That((Vector2)playerObject.transform.position, Is.EqualTo(StartPosition));
    }

    [UnityTest]
    public IEnumerator WithoutSession_DoesNotMovePlayer()
    {
        CreateEntry(body);
        yield return null;

        Assert.That((Vector2)playerObject.transform.position, Is.EqualTo(StartPosition));
    }

    [Test]
    public void MissingPlayer_LogsErrorAndDisables()
    {
        LogAssert.Expect(LogType.Error, "BosqueEntryPoint: asigna Player en el Inspector. El componente se desactivara.");
        BosqueEntryPoint entry = CreateEntry(null);

        Assert.That(entry.enabled, Is.False);
    }

    private BosqueEntryPoint CreateEntry(Rigidbody2D player)
    {
        entryObject = new GameObject("Llegada de prueba");
        entryObject.SetActive(false);
        var entry = entryObject.AddComponent<BosqueEntryPoint>();
        typeof(BosqueEntryPoint).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(entry, player);
        entryObject.SetActive(true);
        return entry;
    }
}
