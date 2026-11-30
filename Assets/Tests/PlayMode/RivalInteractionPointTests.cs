using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Usa la escena real del Bosque (SampleScene) con partida, como en el juego multiescena.
[Category("Integration")]
public class RivalInteractionPointTests : SampleDuelTestFixture
{
    private const string ConfigurationError =
        "RivalInteractionPoint: asigna Sequence y un duelo entre 1 y 3. El componente se desactivara.";

    private GameSessionData session;
    private PlayerProximityZone zone;

    protected override AsyncOperation LoadAdditive(int index)
    {
        session = GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [UnityTest]
    public IEnumerator DuelOnePrepared_PlayerInside_ClickStartsCombat()
    {
        yield return CreateZone(player.transform.position);
        RivalInteractionPoint point = CreatePoint(1);
        Button button = CreatePrompt(point, out Text label);
        Assert.That(button.gameObject.activeSelf, Is.False, "Sin preparacion no se puede retar.");

        Supply();
        crafting.CraftFireBomb();

        Assert.That(point.CanInteract, Is.True);
        Assert.That(button.gameObject.activeSelf, Is.True);
        Assert.That(label.text, Is.EqualTo("RETAR AL RIVAL 1/3"));

        button.onClick.Invoke();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        Assert.That(session.DuelActive, Is.True);
        AssertOpponents(1);
        Assert.That(point.CanInteract, Is.False);
        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [UnityTest]
    public IEnumerator DuelTwoPoint_NotAvailableWhileCurrentDuelIsOne()
    {
        yield return CreateZone(player.transform.position);
        RivalInteractionPoint first = CreatePoint(1);
        RivalInteractionPoint second = CreatePoint(2);
        Supply();
        crafting.CraftFireBomb();

        Assert.That(sequence.CurrentDuel, Is.EqualTo(1));
        Assert.That(first.CanInteract, Is.True);
        Assert.That(second.CanInteract, Is.False);

        second.Interact();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
    }

    [UnityTest]
    public IEnumerator NotPrepared_NotAvailableAndInteractDoesNothing()
    {
        yield return CreateZone(player.transform.position);
        RivalInteractionPoint point = CreatePoint(1);

        Assert.That(sequence.CanBeginDuel, Is.False);
        Assert.That(point.CanInteract, Is.False);

        point.Interact();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        AssertOpponents(0);
    }

    [UnityTest]
    public IEnumerator CombatAndPaused_NotAvailable()
    {
        yield return CreateZone(player.transform.position);
        RivalInteractionPoint point = CreatePoint(1);
        Supply();
        crafting.CraftFireBomb();
        point.Interact();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        Assert.That(point.CanInteract, Is.False);

        sequence.Pause();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Paused));
        Assert.That(point.CanInteract, Is.False);
    }

    [UnityTest]
    public IEnumerator AfterFirstVictory_PointOneOff_PointTwoOnWhenPrepared()
    {
        yield return CreateZone(player.transform.position);
        RivalInteractionPoint first = CreatePoint(1);
        RivalInteractionPoint second = CreatePoint(2);
        Button button = CreatePrompt(second, out _);
        Supply();
        crafting.CraftFireBomb();
        first.Interact();
        DefeatOpponent();
        sequence.ContinueToPreparation();

        Assert.That(sequence.CurrentDuel, Is.EqualTo(2));
        Assert.That(first.CanInteract, Is.False);
        Assert.That(second.CanInteract, Is.False, "Falta elaborar Savia.");
        Assert.That(button.gameObject.activeSelf, Is.False);

        crafting.NextEffect();
        crafting.NextEffect();
        crafting.CraftSelectedFormula(); // Bomba + Savia

        Assert.That(first.CanInteract, Is.False);
        Assert.That(second.CanInteract, Is.True);
        Assert.That(button.gameObject.activeSelf, Is.True, "Changed del controlador actualiza el boton.");
    }

    [UnityTest]
    public IEnumerator EnteringZoneWithoutPressing_DoesNotStartDuel()
    {
        yield return CreateZone((Vector2)player.transform.position + Vector2.right * 20f);
        RivalInteractionPoint point = CreatePoint(1);
        Supply();
        crafting.CraftFireBomb();
        Assert.That(zone.PlayerInside, Is.False);

        // La zona llega hasta el jugador: entra por fisica real, sin pulsar nada.
        zone.transform.position = player.transform.position;
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(point.CanInteract, Is.True);
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));
        AssertOpponents(0);
    }

    // La subclase valida antes que la base: no hace falta zona para el error.
    [TestCase(0)]
    [TestCase(4)]
    [TestCase(-1)]
    public void InvalidDuel_LogsErrorAndDisables(int invalidDuel)
    {
        LogAssert.Expect(LogType.Error, ConfigurationError);
        RivalInteractionPoint point = CreatePoint(invalidDuel);

        Assert.That(point.enabled, Is.False);
        Assert.That(point.CanInteract, Is.False);
    }

    [Test]
    public void MissingSequence_LogsErrorAndDisables()
    {
        LogAssert.Expect(LogType.Error, ConfigurationError);
        RivalInteractionPoint point = CreatePoint(1, withSequence: false);

        Assert.That(point.enabled, Is.False);
    }

    private IEnumerator CreateZone(Vector2 position)
    {
        var zoneObject = new GameObject("Zona de reto");
        zoneObject.transform.position = position;
        zoneObject.AddComponent<BoxCollider2D>().size = Vector2.one * 2f;
        zoneObject.GetComponent<BoxCollider2D>().isTrigger = true;
        zone = zoneObject.AddComponent<PlayerProximityZone>();
        // Un paso de fisica registra el solapamiento si la zona empieza sobre el jugador.
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }

    private RivalInteractionPoint CreatePoint(int duel, bool withSequence = true)
    {
        var pointObject = new GameObject($"Punto de reto {duel}");
        pointObject.SetActive(false);
        var point = pointObject.AddComponent<RivalInteractionPoint>();
        typeof(InteractionPoint).GetField("zone", Private).SetValue(point, zone);
        typeof(RivalInteractionPoint).GetField("sequence", Private)
            .SetValue(point, withSequence ? sequence : null);
        typeof(RivalInteractionPoint).GetField("duel", Private).SetValue(point, duel);
        pointObject.SetActive(true);
        return point;
    }

    private static Button CreatePrompt(InteractionPoint point, out Text label)
    {
        var buttonObject = new GameObject("Boton de reto");
        Button button = buttonObject.AddComponent<Button>();
        var textObject = new GameObject("Texto");
        textObject.transform.SetParent(buttonObject.transform, false);
        label = textObject.AddComponent<Text>();

        var promptObject = new GameObject("Indicador de reto");
        promptObject.SetActive(false);
        var prompt = promptObject.AddComponent<InteractionPromptUI>();
        typeof(InteractionPromptUI).GetField("points", Private).SetValue(prompt, new[] { point });
        typeof(InteractionPromptUI).GetField("button", Private).SetValue(prompt, button);
        typeof(InteractionPromptUI).GetField("label", Private).SetValue(prompt, label);
        promptObject.SetActive(true);
        return button;
    }
}
