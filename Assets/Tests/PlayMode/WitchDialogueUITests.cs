using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Componente sin escena: la partida se crea antes de activarlo, como al cargar la Tienda.
public class WitchDialogueUITests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject canvasObject;
    private WitchDialogueUI ui;
    private Text text;
    private Button next, skip;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        canvasObject = new GameObject("WitchDialogueTestCanvas", typeof(Canvas));
        canvasObject.SetActive(false);
        text = new GameObject("Diálogo", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(canvasObject.transform, false);
        next = NewButton("Siguiente");
        skip = NewButton("Omitir");
        ui = canvasObject.AddComponent<WitchDialogueUI>();
        Set("dialogueText", text);
        Set("nextButton", next);
        Set("skipButton", skip);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(canvasObject);
        GameSession.End();
    }

    private Button NewButton(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Button));
        go.transform.SetParent(canvasObject.transform, false);
        return go.GetComponent<Button>();
    }

    private void Set(string field, object value) =>
        typeof(WitchDialogueUI).GetField(field, Private).SetValue(ui, value);

    private string[] StartWithStage1Session()
    {
        GameSession.StartNew();
        canvasObject.SetActive(true);
        return WitchDialogue.LinesFor(GameSession.Current);
    }

    [Test]
    public void Enable_ShowsFirstLine_WithButtonsVisible()
    {
        string[] lines = StartWithStage1Session();

        Assert.That(text.text, Is.EqualTo(lines[0]));
        Assert.That(ui.CurrentIndex, Is.Zero);
        Assert.That(next.gameObject.activeSelf && skip.gameObject.activeSelf, Is.True);
    }

    [Test]
    public void Next_AdvancesLineByLine_AndHidesButtonsOnHint()
    {
        string[] lines = StartWithStage1Session();

        next.onClick.Invoke();
        Assert.That(text.text, Is.EqualTo(lines[1]));
        Assert.That(next.gameObject.activeSelf, Is.True);

        next.onClick.Invoke();
        Assert.That(text.text, Is.EqualTo(lines[2]));
        Assert.That(text.text, Is.EqualTo(WitchDialogue.PistaFaltaFuegoOEscarcha));
        Assert.That(next.gameObject.activeSelf || skip.gameObject.activeSelf, Is.False);

        // Un clic de mas (por ejemplo, un evento retrasado) no sale del array.
        next.onClick.Invoke();
        Assert.That(ui.CurrentIndex, Is.EqualTo(lines.Length - 1));
    }

    [Test]
    public void Skip_JumpsToHint()
    {
        string[] lines = StartWithStage1Session();

        skip.onClick.Invoke();

        Assert.That(text.text, Is.EqualTo(lines[lines.Length - 1]));
        Assert.That(next.gameObject.activeSelf || skip.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void Reenable_StartsAgainFromFirstLine()
    {
        string[] lines = StartWithStage1Session();
        skip.onClick.Invoke();

        ui.enabled = false;
        ui.enabled = true;

        Assert.That(text.text, Is.EqualTo(lines[0]));
        Assert.That(next.gameObject.activeSelf && skip.gameObject.activeSelf, Is.True);
    }

    [Test]
    public void NoSession_SingleLine_ButtonsHidden()
    {
        canvasObject.SetActive(true);

        Assert.That(text.text, Is.EqualTo(WitchDialogue.SinPartida));
        Assert.That(ui.LineCount, Is.EqualTo(1));
        Assert.That(next.gameObject.activeSelf || skip.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void RepeatedEnable_DoesNotAccumulateListeners()
    {
        StartWithStage1Session();
        for (int i = 0; i < 3; i++)
        {
            ui.enabled = false;
            ui.enabled = true;
        }

        next.onClick.Invoke();

        // Con oyentes duplicados se saltaria mas de una linea.
        Assert.That(ui.CurrentIndex, Is.EqualTo(1));
    }

    [Test]
    public void Disable_RemovesListeners()
    {
        StartWithStage1Session();
        ui.enabled = false;

        next.onClick.Invoke();
        skip.onClick.Invoke();

        Assert.That(ui.CurrentIndex, Is.Zero);
    }

    [TestCase("dialogueText")]
    [TestCase("nextButton")]
    [TestCase("skipButton")]
    public void MissingReference_ReportsErrorAndDisables(string field)
    {
        Set(field, null);
        LogAssert.Expect(LogType.Error, "WitchDialogueUI: asigna Dialogue Text, Next Button y Skip Button " +
            "en el Inspector. El componente se desactivara.");

        canvasObject.SetActive(true);

        Assert.That(ui.enabled, Is.False);
    }
}
