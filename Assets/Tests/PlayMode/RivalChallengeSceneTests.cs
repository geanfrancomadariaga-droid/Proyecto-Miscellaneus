using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Comprueba lo que guardo "Integrar reto al rival" en SampleScene y el flujo real con fisica.
[Category("Integration")]
public class RivalChallengeSceneTests : SampleDuelTestFixture
{
    private GameObject place;
    private PlayerProximityZone zone;
    private InteractionPromptUI prompt;
    private Button promptButton;
    private Text promptLabel;
    private RivalMarker marker;

    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [SetUp]
    public void FindChallenge()
    {
        place = sample.GetRootGameObjects().Single(go => go.name == "Lugar del duelo");
        zone = place.GetComponent<PlayerProximityZone>();
        prompt = All<InteractionPromptUI>().Single();
        promptButton = (Button)typeof(InteractionPromptUI).GetField("button", Private).GetValue(prompt);
        promptLabel = (Text)typeof(InteractionPromptUI).GetField("label", Private).GetValue(prompt);
        marker = All<RivalMarker>().Single();
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void SavedScene_HasPlaceZonePointsAndPrompt()
    {
        Assert.That(zone, Is.Not.Null);
        var area = place.GetComponent<BoxCollider2D>();
        Assert.That(area.isTrigger, Is.True);
        Assert.That(area.size, Is.EqualTo(new Vector2(2f, 1.2f)));
        // La zona de RETAR queda por encima del rival: desde cualquier punto de la zona,
        // el jugador no se solapa con ningún rival al empezar el duelo (se leen de la escena).
        Assert.That(area.offset, Is.EqualTo(new Vector2(0f, 2.5f)));
        foreach (var rival in rivals)
            Assert.That(PlayerInZoneCanTouch(area, rival), Is.False, rival.name);

        var points = (InteractionPoint[])typeof(InteractionPromptUI).GetField("points", Private).GetValue(prompt);
        // Los tres retos van primero; T12 añade la entrada a la Tienda al final.
        Assert.That(points.Length, Is.EqualTo(4));
        Assert.That(points[3], Is.InstanceOf<ShopEntrancePoint>());
        for (int i = 0; i < 3; i++)
        {
            var point = (RivalInteractionPoint)points[i];
            Assert.That(typeof(RivalInteractionPoint).GetField("duel", Private).GetValue(point), Is.EqualTo(i + 1));
            Assert.That(typeof(InteractionPoint).GetField("zone", Private).GetValue(point), Is.SameAs(zone));
            Assert.That(typeof(RivalInteractionPoint).GetField("sequence", Private).GetValue(point), Is.SameAs(sequence));
            Assert.That(point.transform.parent, Is.SameAs(place.transform));
        }
        Assert.That(marker.transform.parent, Is.SameAs(place.transform));
        Assert.That(prompt.transform.IsChildOf(promptButton.transform), Is.False);

        // Retirados en T16: el duelo empieza con este reto.
        Assert.That(All<Button>().Any(b => b.name == "Comenzar duelo"), Is.False);
        Assert.That(All<Button>().Any(b => b.name == "Acción de campo"), Is.False);
    }

    [UnityTest]
    public IEnumerator PlayerApproachesRival_ButtonAppears_PressStartsDuel()
    {
        Supply();
        crafting.CraftFireBomb();
        // En el punto de inicio el jugador no esta junto al rival.
        Assert.That(zone.PlayerInside, Is.False);
        Assert.That(promptButton.gameObject.activeSelf, Is.False);
        Assert.That(marker.Visible, Is.True);

        yield return MovePlayerToRival();

        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(promptButton.gameObject.activeSelf, Is.True);
        Assert.That(promptLabel.text, Is.EqualTo("RETAR AL RIVAL 1/3"));
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation), "Acercarse no inicia el duelo.");

        promptButton.onClick.Invoke();

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        AssertOpponents(1);
        Assert.That(marker.Visible, Is.False);
        Assert.That(promptButton.gameObject.activeSelf, Is.False);
    }

    [UnityTest]
    public IEnumerator AfterFirstVictory_ButtonShowsSecondRival()
    {
        Supply();
        crafting.CraftFireBomb();
        sequence.BeginDuel();
        DefeatOpponent();
        sequence.ContinueToPreparation();
        crafting.NextEffect();
        crafting.NextEffect();
        crafting.CraftSelectedFormula(); // Bomba + Savia

        yield return MovePlayerToRival();

        Assert.That(promptButton.gameObject.activeSelf, Is.True);
        Assert.That(promptLabel.text, Is.EqualTo("RETAR AL RIVAL 2/3"));
    }

    [UnityTest]
    public IEnumerator NotPrepared_PlayerNearRival_NoButtonButMarkerVisible()
    {
        yield return MovePlayerToRival();

        Assert.That(zone.PlayerInside, Is.True);
        Assert.That(sequence.CanBeginDuel, Is.False);
        Assert.That(promptButton.gameObject.activeSelf, Is.False);
        Assert.That(marker.Visible, Is.True);
    }

    // El jugador "entra" en cuanto su caja de 1 x 1 toca la zona: puede llegar 1 unidad más allá de ella.
    private static bool PlayerInZoneCanTouch(BoxCollider2D area, EnemyVictoryController rival)
    {
        var reach = new Bounds(area.bounds.center, new Vector3(area.bounds.size.x + 2f, area.bounds.size.y + 2f, 1f));
        var box = rival.GetComponent<BoxCollider2D>();
        Vector3 size = Vector3.Scale(box.size, rival.transform.lossyScale);
        var body = new Bounds(rival.transform.TransformPoint(box.offset), new Vector3(size.x, size.y, 1f));
        return reach.Intersects(body);
    }

    private IEnumerator MovePlayerToRival()
    {
        var body = player.GetComponent<Rigidbody2D>();
        // Al centro de la zona de RETAR (posición del lugar + desplazamiento de su trigger).
        body.position = place.GetComponent<BoxCollider2D>().bounds.center;
        body.linearVelocity = Vector2.zero;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }
}
