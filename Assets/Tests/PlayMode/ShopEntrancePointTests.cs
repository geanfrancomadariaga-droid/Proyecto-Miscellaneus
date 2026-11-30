using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Entrada a la Tienda de la escena guardada, con partida. El navegador de la escena se
// sustituye por SceneNavigatorTestDouble para no descargar el Test Runner.
[Category("Integration")]
public class ShopEntrancePointTests : SampleDuelTestFixture
{
    private GameSessionData session;
    private ShopEntrancePoint entrance;
    private SpriteRenderer door;
    private Transform returnPoint;
    private SceneNavigatorTestDouble navigator;

    protected override AsyncOperation LoadAdditive(int index)
    {
        session = GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [SetUp]
    public void FindEntrance()
    {
        entrance = All<ShopEntrancePoint>().Single();
        door = (SpriteRenderer)typeof(ShopEntrancePoint).GetField("marker", Private).GetValue(entrance);
        returnPoint = (Transform)typeof(ShopEntrancePoint).GetField("returnPoint", Private).GetValue(entrance);
        navigator = new GameObject("Navegador de prueba").AddComponent<SceneNavigatorTestDouble>();
        typeof(ShopEntrancePoint).GetField("navigator", Private).SetValue(entrance, navigator);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [UnityTest]
    public IEnumerator Preparation_PlayerAtEntrance_AvailableAndDoorVisible()
    {
        yield return MovePlayerToEntrance();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(entrance.CanInteract, Is.True);
        Assert.That(door.enabled, Is.True);
        Assert.That(entrance.Label, Is.EqualTo("ENTRAR A LA TIENDA"));
    }

    [UnityTest]
    public IEnumerator CombatPausedAndReward_NotAvailableAndDoorHidden()
    {
        yield return MovePlayerToEntrance();

        ReachCombat(1);
        AssertUnavailable("Combat");
        sequence.Pause();
        AssertUnavailable("Paused");
        sequence.Resume();
        DefeatOpponent();
        AssertUnavailable("Reward");

        sequence.ContinueToPreparation();
        Assert.That(entrance.CanInteract, Is.True, "Preparation del duelo 2");
        Assert.That(door.enabled, Is.True);
    }

    [UnityTest]
    public IEnumerator Defeated_NotAvailable()
    {
        yield return MovePlayerToEntrance();
        ReachCombat(1);

        player.TakeDamage(player.MaxHealth);

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Defeated));
        AssertUnavailable("Defeated");
    }

    [UnityTest]
    public IEnumerator Completed_NotAvailable()
    {
        yield return MovePlayerToEntrance();
        ReachCombat(3);

        DefeatOpponent();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Completed));
        AssertUnavailable("Completed");
    }

    [UnityTest]
    public IEnumerator Press_SavesReturnPointAndRequestsTiendaOnce()
    {
        yield return MovePlayerToEntrance();
        Button button = PromptButton(out Text label);
        Assert.That(button.gameObject.activeSelf, Is.True);
        Assert.That(label.text, Is.EqualTo("ENTRAR A LA TIENDA"));

        button.onClick.Invoke();
        button.onClick.Invoke(); // Doble clic durante la carga: no repite ni toca el punto.

        Assert.That(navigator.Loads, Is.EqualTo(1));
        Assert.That(navigator.LastLoaded, Is.EqualTo("Tienda"));
        Assert.That(session.HasReturnPoint, Is.True);
        Assert.That(session.ConsumeReturnPoint(), Is.EqualTo((Vector2)returnPoint.position));
    }

    [UnityTest]
    public IEnumerator RejectedTrip_DoesNotLeaveReturnPoint()
    {
        yield return MovePlayerToEntrance();
        navigator.Available = false;

        LogAssert.Expect(LogType.Error, "SceneNavigator: no se puede cargar la escena 'Tienda'. Incluyela y " +
            "habilitala en la Scene List del Build Profile activo o en su lista compartida.");
        entrance.Interact();

        Assert.That(navigator.Loads, Is.EqualTo(0));
        Assert.That(session.HasReturnPoint, Is.False);
    }

    [Test]
    public void MissingReferences_LogsErrorAndDisables()
    {
        var invalidObject = new GameObject("Entrada incompleta");
        invalidObject.SetActive(false);
        var invalid = invalidObject.AddComponent<ShopEntrancePoint>();

        LogAssert.Expect(LogType.Error, "ShopEntrancePoint: asigna Sequence, Navigator, Return Point y Marker " +
            "en el Inspector. El componente se desactivara.");
        invalidObject.SetActive(true);

        Assert.That(invalid.enabled, Is.False);
    }

    private void AssertUnavailable(string phase)
    {
        Assert.That(entrance.CanInteract, Is.False, phase);
        Assert.That(door.enabled, Is.False, $"Puerta oculta en {phase}");
    }

    private Button PromptButton(out Text label)
    {
        var prompt = All<InteractionPromptUI>().Single();
        label = (Text)typeof(InteractionPromptUI).GetField("label", Private).GetValue(prompt);
        return (Button)typeof(InteractionPromptUI).GetField("button", Private).GetValue(prompt);
    }

    private IEnumerator MovePlayerToEntrance()
    {
        var body = player.GetComponent<Rigidbody2D>();
        body.position = entrance.transform.position;
        body.linearVelocity = Vector2.zero;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(entrance.GetComponent<PlayerProximityZone>().PlayerInside, Is.True);
    }
}

// Sin partida (SampleScene abierta sola): la entrada nunca se ofrece.
[Category("Integration")]
public class ShopEntranceNoSessionTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        return base.LoadAdditive(index);
    }

    [UnityTest]
    public IEnumerator WithoutSession_NotAvailableAndDoorHidden()
    {
        var entrance = All<ShopEntrancePoint>().Single();
        var door = (SpriteRenderer)typeof(ShopEntrancePoint).GetField("marker", Private).GetValue(entrance);
        var navigator = new GameObject("Navegador de prueba").AddComponent<SceneNavigatorTestDouble>();
        typeof(ShopEntrancePoint).GetField("navigator", Private).SetValue(entrance, navigator);
        sequence.BeginGame();
        var body = player.GetComponent<Rigidbody2D>();
        body.position = entrance.transform.position;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        Assert.That(entrance.CanInteract, Is.False);
        Assert.That(door.enabled, Is.False);

        entrance.Interact();
        Assert.That(navigator.Loads, Is.EqualTo(0));
    }
}
