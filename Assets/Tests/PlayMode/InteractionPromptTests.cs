using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Subclase minima: la condicion y el texto se controlan desde la prueba.
public class TestInteractionPoint : InteractionPoint
{
    public bool Available = true;
    public string LabelText = "PROBAR";
    public int Interactions;

    public override string Label => LabelText;
    protected override bool IsAvailable() => Available;
    protected override void PerformInteraction() => Interactions++;

    // Cambia la condicion y avisa, como hara una subclase real.
    public void SetAvailable(bool available)
    {
        Available = available;
        Refresh();
    }
}

[Category("Integration")]
public class InteractionPromptTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string PromptError =
        "InteractionPromptUI: asigna Button, Label y al menos un InteractionPoint " +
        "sin repetir en el Inspector. El componente se desactivara.";

    private Scene testScene;
    private PhysicsScene2D physicsScene;
    private Rigidbody2D playerBody;
    private PlayerProximityZone zone;
    private Button button;
    private Text label;

    [SetUp]
    public void SetUp()
    {
        // Fisica real y aislada, como en PlayerProximityZoneTests.
        testScene = SceneManager.CreateScene("InteractionPromptTests",
            new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physicsScene = testScene.GetPhysicsScene2D();

        GameObject player = CreateObject("Player");
        player.transform.position = Vector2.left * 4f;
        playerBody = player.AddComponent<Rigidbody2D>();
        playerBody.gravityScale = 0f;
        player.AddComponent<BoxCollider2D>();
        player.AddComponent<PlayerIngredientInventory>();

        GameObject zoneObject = CreateObject("Zone");
        zoneObject.AddComponent<BoxCollider2D>().isTrigger = true;
        zone = zoneObject.AddComponent<PlayerProximityZone>();

        GameObject buttonObject = CreateObject("PromptButton");
        button = buttonObject.AddComponent<Button>();
        var text = new GameObject("Label");
        text.transform.SetParent(buttonObject.transform, false);
        label = text.AddComponent<Text>();
        Step();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        // Descargar la escena destruye todos los objetos creados.
        if (testScene.IsValid() && testScene.isLoaded)
            yield return SceneManager.UnloadSceneAsync(testScene);
    }

    [Test]
    public void NoPlayerInZone_ButtonHidden()
    {
        TestInteractionPoint point = CreatePoint("Tienda");
        CreatePrompt(point);

        Assert.That(point.CanInteract, Is.False);
        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void PlayerInsideAndAvailable_ShowsButtonWithLabel()
    {
        TestInteractionPoint point = CreatePoint("ENTRAR A LA TIENDA");
        CreatePrompt(point);

        EnterZone();

        Assert.That(point.CanInteract, Is.True);
        Assert.That(button.gameObject.activeSelf, Is.True);
        Assert.That(label.text, Is.EqualTo("ENTRAR A LA TIENDA"));
    }

    [Test]
    public void PlayerInsideButUnavailable_ButtonHidden()
    {
        TestInteractionPoint point = CreatePoint("RETAR", available: false);
        CreatePrompt(point);

        EnterZone();

        Assert.That(point.CanInteract, Is.False);
        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void ConditionChangesWhilePlayerInside_ButtonUpdates()
    {
        TestInteractionPoint point = CreatePoint("RETAR", available: false);
        CreatePrompt(point);
        EnterZone();

        point.SetAvailable(true);
        Assert.That(button.gameObject.activeSelf, Is.True);

        point.SetAvailable(false);
        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void PlayerLeavesZone_ButtonHidden()
    {
        TestInteractionPoint point = CreatePoint("RETAR");
        CreatePrompt(point);
        EnterZone();

        MovePlayer(Vector2.right * 4f);

        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void TwoAvailablePoints_ShowsFirstInList()
    {
        TestInteractionPoint first = CreatePoint("PRIMERO");
        TestInteractionPoint second = CreatePoint("SEGUNDO");
        CreatePrompt(first, second);
        EnterZone();

        Assert.That(label.text, Is.EqualTo("PRIMERO"));

        first.SetAvailable(false);
        Assert.That(label.text, Is.EqualTo("SEGUNDO"));
    }

    [Test]
    public void Click_InteractsOnceWithShownPointOnly()
    {
        TestInteractionPoint first = CreatePoint("PRIMERO");
        TestInteractionPoint second = CreatePoint("SEGUNDO");
        CreatePrompt(first, second);
        EnterZone();

        button.onClick.Invoke();

        Assert.That(first.Interactions, Is.EqualTo(1));
        Assert.That(second.Interactions, Is.EqualTo(0));
    }

    [Test]
    public void Click_WhenCanInteractBecameFalse_DoesNothing()
    {
        TestInteractionPoint first = CreatePoint("PRIMERO");
        TestInteractionPoint second = CreatePoint("SEGUNDO");
        CreatePrompt(first, second);
        EnterZone();
        // Cambia sin avisar: el boton sigue visible, pero ya no se puede interactuar.
        first.Available = false;
        Assert.That(button.gameObject.activeSelf, Is.True);

        button.onClick.Invoke();

        Assert.That(first.Interactions, Is.EqualTo(0));
        Assert.That(second.Interactions, Is.EqualTo(0), "No se ejecuta otro punto en su lugar.");
        Assert.That(label.text, Is.EqualTo("SEGUNDO"), "El boton se corrige tras la pulsacion.");
    }

    [Test]
    public void Interact_OutsideZone_DoesNothing()
    {
        TestInteractionPoint point = CreatePoint("RETAR");

        point.Interact();

        Assert.That(point.Interactions, Is.EqualTo(0));
    }

    [Test]
    public void PointDisabled_ButtonHidden()
    {
        TestInteractionPoint point = CreatePoint("RETAR");
        CreatePrompt(point);
        EnterZone();

        point.enabled = false;

        Assert.That(point.CanInteract, Is.False);
        Assert.That(button.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void PromptDisabled_StopsListeningAndHidesButton()
    {
        TestInteractionPoint point = CreatePoint("RETAR");
        InteractionPromptUI prompt = CreatePrompt(point);
        EnterZone();

        prompt.enabled = false;
        button.onClick.Invoke();

        Assert.That(button.gameObject.activeSelf, Is.False);
        Assert.That(point.Interactions, Is.EqualTo(0));
    }

    [Test]
    public void PointWithoutZone_LogsErrorAndDisables()
    {
        GameObject pointObject = CreateObject("PointWithoutZone");

        LogAssert.Expect(LogType.Error,
            "TestInteractionPoint: asigna Zone en el Inspector. El componente se desactivara.");
        var point = pointObject.AddComponent<TestInteractionPoint>();

        Assert.That(point.enabled, Is.False);
        Assert.That(point.CanInteract, Is.False);
    }

    [TestCase("button")]
    [TestCase("label")]
    [TestCase("points")]
    public void PromptMissingReference_LogsErrorAndDisables(string missingField)
    {
        TestInteractionPoint point = CreatePoint("RETAR");
        GameObject promptObject = CreateObject("Prompt");
        promptObject.SetActive(false);
        var prompt = promptObject.AddComponent<InteractionPromptUI>();
        Set(prompt, "points", new InteractionPoint[] { point });
        Set(prompt, "button", button);
        Set(prompt, "label", label);
        Set(prompt, missingField, null);

        LogAssert.Expect(LogType.Error, PromptError);
        promptObject.SetActive(true);

        Assert.That(prompt.enabled, Is.False);
    }

    [Test]
    public void PromptWithRepeatedPoint_LogsErrorAndDisables()
    {
        TestInteractionPoint point = CreatePoint("RETAR");

        LogAssert.Expect(LogType.Error, PromptError);
        InteractionPromptUI prompt = CreatePrompt(point, point);

        Assert.That(prompt.enabled, Is.False);
    }

    private TestInteractionPoint CreatePoint(string labelText, bool available = true)
    {
        GameObject pointObject = CreateObject("Point " + labelText);
        pointObject.SetActive(false);
        var point = pointObject.AddComponent<TestInteractionPoint>();
        point.LabelText = labelText;
        point.Available = available;
        typeof(InteractionPoint).GetField("zone", Private).SetValue(point, zone);
        pointObject.SetActive(true);
        return point;
    }

    private InteractionPromptUI CreatePrompt(params InteractionPoint[] points)
    {
        GameObject promptObject = CreateObject("Prompt");
        promptObject.SetActive(false);
        var prompt = promptObject.AddComponent<InteractionPromptUI>();
        Set(prompt, "points", points);
        Set(prompt, "button", button);
        Set(prompt, "label", label);
        promptObject.SetActive(true);
        return prompt;
    }

    private static void Set(InteractionPromptUI prompt, string field, object value) =>
        typeof(InteractionPromptUI).GetField(field, Private).SetValue(prompt, value);

    private GameObject CreateObject(string name)
    {
        var gameObject = new GameObject(name);
        SceneManager.MoveGameObjectToScene(gameObject, testScene);
        return gameObject;
    }

    private void EnterZone()
    {
        MovePlayer(Vector2.zero);
        Assert.That(zone.PlayerInside, Is.True);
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
