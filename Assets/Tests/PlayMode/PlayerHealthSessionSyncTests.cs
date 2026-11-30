using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Simula cargas de escena creando y destruyendo al jugador, sin cargar escenas.
[Category("Integration")]
public class PlayerHealthSessionSyncTests
{
    private const string NonPositiveWarning =
        "PlayerHealthSessionSync: la vida guardada es 0 o menor; no se aplica.";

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

    [UnityTest]
    public IEnumerator NoSession_DoesNothing()
    {
        Health health = CreatePlayer();
        yield return null;
        Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));

        health.TakeDamage(30);
        Object.DestroyImmediate(health.gameObject);

        Assert.That(GameSession.HasSession, Is.False);
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator Damage_PersistsToNextInstance()
    {
        GameSessionData session = GameSession.StartNew();
        Health first = CreatePlayer();
        yield return null;
        first.TakeDamage(30);
        int expected = first.CurrentHealth;
        Object.DestroyImmediate(first.gameObject);

        Assert.That(session.PlayerHealth, Is.EqualTo(expected));

        Health second = CreatePlayer();
        yield return null;

        Assert.That(second.CurrentHealth, Is.EqualTo(expected));
    }

    [UnityTest]
    public IEnumerator NullSavedHealth_KeepsMaxHealth()
    {
        GameSessionData session = GameSession.StartNew();
        Assert.That(session.PlayerHealth, Is.Null);

        Health health = CreatePlayer();
        yield return null;

        Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
    }

    [UnityTest]
    public IEnumerator SavedZero_IsNotAppliedNorOverwritten_AndWarns()
    {
        GameSessionData session = GameSession.StartNew();
        session.PlayerHealth = 0;

        LogAssert.Expect(LogType.Warning, NonPositiveWarning);
        Health health = CreatePlayer();
        yield return null;

        Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
        Assert.That(health.IsDead, Is.False);

        Object.DestroyImmediate(health.gameObject);
        Assert.That(session.PlayerHealth, Is.EqualTo(0));
    }

    [UnityTest]
    public IEnumerator StartNewBeforeDestroy_DoesNotWriteAnySession()
    {
        GameSessionData oldSession = GameSession.StartNew();
        Health health = CreatePlayer();
        yield return null;
        health.TakeDamage(30);

        GameSessionData newSession = GameSession.StartNew();
        Object.DestroyImmediate(health.gameObject);

        Assert.That(newSession.PlayerHealth, Is.Null);
        Assert.That(oldSession.PlayerHealth, Is.Null);
    }

    [UnityTest]
    public IEnumerator EndBeforeDestroy_DoesNotWrite()
    {
        GameSessionData session = GameSession.StartNew();
        Health health = CreatePlayer();
        yield return null;
        health.TakeDamage(30);

        GameSession.End();
        Object.DestroyImmediate(health.gameObject);

        Assert.That(session.PlayerHealth, Is.Null);
    }

    [UnityTest]
    public IEnumerator SavedAboveMax_IsClampedToMax()
    {
        GameSessionData session = GameSession.StartNew();
        session.PlayerHealth = int.MaxValue;

        Health health = CreatePlayer();
        yield return null;

        Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
    }

    [UnityTest]
    public IEnumerator SavedValue_NeverHeals()
    {
        GameSessionData session = GameSession.StartNew();
        session.PlayerHealth = 80;

        Health health = CreatePlayer();
        // Dano recibido antes de Start: el valor guardado (80) no debe curarlo.
        health.TakeDamage(50);
        yield return null;

        Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth - 50));
    }

    [UnityTest]
    public IEnumerator DisabledBeforeStart_DoesNotOverwriteSavedHealth()
    {
        GameSessionData session = GameSession.StartNew();
        session.PlayerHealth = 40;

        Health health = CreatePlayer();
        // Destruido antes de su primer Start: guardar ahora escribiria la vida maxima.
        Object.DestroyImmediate(health.gameObject);
        yield return null;

        Assert.That(session.PlayerHealth, Is.EqualTo(40));
    }

    private Health CreatePlayer()
    {
        var gameObject = new GameObject("PlayerHealthSessionSyncPlayer");
        created.Add(gameObject);
        Health health = gameObject.AddComponent<Health>();
        gameObject.AddComponent<PlayerHealthSessionSync>();
        return health;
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
