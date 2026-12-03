using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Componente sin escena: la partida se crea antes de activarlo, como al cargar la Tienda.
// El tiempo se avanza con Advance(segundos) para no depender de los frames.
public class WitchDialogueUITests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Speed = 40f;
    private GameObject canvasObject;
    private WitchDialogueUI ui;
    private Text text, indicator;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        canvasObject = new GameObject("WitchDialogueTestCanvas", typeof(Canvas));
        canvasObject.SetActive(false);
        text = NewText("Diálogo");
        text.supportRichText = false;
        indicator = NewText("Avance");
        ui = canvasObject.AddComponent<WitchDialogueUI>();
        Set("dialogueText", text);
        Set("advanceIndicator", indicator);
        Set("charactersPerSecond", Speed);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        Object.DestroyImmediate(canvasObject);
        GameSession.End();
    }

    private Text NewText(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvasObject.transform, false);
        return go.GetComponent<Text>();
    }

    private void Set(string field, object value) =>
        typeof(WitchDialogueUI).GetField(field, Private).SetValue(ui, value);

    private string[] StartWithStage1Session()
    {
        GameSession.StartNew();
        string[] lines = WitchDialogue.LinesFor(GameSession.Current);
        canvasObject.SetActive(true);
        return lines;
    }

    private static PointerEventData Click(PointerEventData.InputButton button) =>
        new PointerEventData(null) { button = button };

    private void Tap() => ui.OnPointerClick(Click(PointerEventData.InputButton.Left));

    private bool IndicatorShown => indicator.gameObject.activeSelf;

    private const float Step = 1f / 60f;

    // Simula frames normales de 1/60 s (Advance limita cada paso a 1/30 s).
    private void Run(float seconds)
    {
        for (float t = 0f; t < seconds - .0001f; t += Step)
            ui.Advance(Step);
    }

    // Entrada de la Tienda con sus referencias; el dialogo la espera.
    private ShopIntro AddIntro()
    {
        var front = new GameObject("PrimerPlano", typeof(RectTransform), typeof(CanvasGroup));
        front.transform.SetParent(canvasObject.transform, false);
        var intro = canvasObject.AddComponent<ShopIntro>();
        SetIntro(intro, "blurred", NewImage("FondoDifuminado"));
        SetIntro(intro, "shade", NewImage("Sombra"));
        SetIntro(intro, "foreground", front.GetComponent<CanvasGroup>());
        Set("intro", intro);
        return intro;
    }

    private Image NewImage(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvasObject.transform, false);
        return go.GetComponent<Image>();
    }

    private static void SetIntro(ShopIntro intro, string field, object value) =>
        typeof(ShopIntro).GetField(field, Private).SetValue(intro, value);

    // Frames con la entrada y el dialogo, en ese orden.
    private void RunBoth(ShopIntro intro, float seconds)
    {
        for (float t = 0f; t < seconds - .0001f; t += Step)
        {
            intro.Advance(Step);
            ui.Advance(Step);
        }
    }

    private static string Hidden(string line) => "<color=#00000000>" + line + "</color>";

    [Test]
    public void WithIntro_LineWaitsHidden_AndTypesOnlyAfterIntro()
    {
        var intro = AddIntro();
        string[] lines = StartWithStage1Session();

        RunBoth(intro, 1.8f); // la entrada dura 1,0 + 0,6 + 0,3 = 1,9 s
        Assert.That(intro.IsFinished, Is.False);
        Assert.That(text.text, Is.EqualTo(Hidden(lines[0])), "Nada escrito durante la entrada.");
        Assert.That(IndicatorShown, Is.False);

        RunBoth(intro, .2f);
        Assert.That(intro.IsFinished, Is.True);
        RunBoth(intro, .26f);
        Assert.That(text.text, Does.StartWith(lines[0].Substring(0, 5)), "Ya escribe tras la entrada.");
        Assert.That(ui.LineComplete, Is.False);
    }

    [Test]
    public void TapDuringIntro_SkipsIt_AndStartsTypingWithoutCompleting()
    {
        var intro = AddIntro();
        string[] lines = StartWithStage1Session();
        RunBoth(intro, .5f);

        Tap();

        Assert.That(intro.IsFinished, Is.True, "El toque salta la entrada.");
        Assert.That(ui.CurrentIndex, Is.Zero);
        Assert.That(ui.LineComplete, Is.False, "Ese toque no completa la linea.");
        Assert.That(text.text, Is.EqualTo(Hidden(lines[0])), "Empieza a escribir desde cero.");

        Run(.26f);
        Assert.That(text.text, Does.StartWith(lines[0].Substring(0, 10) + "<color=#00000000>"));
    }

    [Test]
    public void HugeStep_TypesAtMostMaxStep()
    {
        string[] lines = StartWithStage1Session();

        ui.Advance(5f); // por ejemplo, el frame de carga: 1/30 s a 40 letras/s = 1 letra

        Assert.That(text.text, Is.EqualTo(lines[0].Substring(0, 1) + Hidden(lines[0].Substring(1))));
    }

    [Test]
    public void DisabledIntro_DoesNotBlockTheDialogue()
    {
        var intro = AddIntro();
        SetIntro(intro, "foreground", null);
        LogAssert.Expect(LogType.Error, "ShopIntro: asigna Blurred, Shade y Foreground en el Inspector. " +
            "El componente se desactivara.");
        string[] lines = StartWithStage1Session();

        Run(.26f);

        Assert.That(text.text, Does.StartWith(lines[0].Substring(0, 5)));
    }

    [Test]
    public void Enable_StartsTypingFirstLine_WithHiddenRest()
    {
        string[] lines = StartWithStage1Session();

        Assert.That(ui.CurrentIndex, Is.Zero);
        Assert.That(ui.LineComplete, Is.False);
        Assert.That(text.supportRichText, Is.True, "Sin rich text se verian las etiquetas.");
        Assert.That(text.text, Is.EqualTo("<color=#00000000>" + lines[0] + "</color>"));
        Assert.That(IndicatorShown, Is.False);
    }

    [Test]
    public void Advance_RevealsLettersAtConfiguredSpeed()
    {
        string[] lines = StartWithStage1Session();

        Run(.26f); // 10 letras a 40 por segundo

        Assert.That(text.text, Does.StartWith(lines[0].Substring(0, 10) + "<color=#00000000>"));
        Assert.That(text.text, Does.EndWith(lines[0].Substring(10) + "</color>"));

        Run(10f);
        Assert.That(text.text, Is.EqualTo(lines[0]));
        Assert.That(ui.LineComplete, Is.True);
    }

    [Test]
    public void FirstTapCompletes_SecondTapGoesToNextLine()
    {
        string[] lines = StartWithStage1Session();

        Tap();
        Assert.That(text.text, Is.EqualTo(lines[0]));
        Assert.That(ui.CurrentIndex, Is.Zero);

        Tap();
        Assert.That(ui.CurrentIndex, Is.EqualTo(1));
        Assert.That(ui.LineComplete, Is.False);
    }

    [Test]
    public void LastLine_FirstTapCompletes_ThenTapsDoNothing()
    {
        string[] lines = StartWithStage1Session();
        for (int i = 0; i < 4; i++)
            Tap(); // completa 0, pasa a 1, completa 1, pasa a 2 (pista)
        Assert.That(ui.CurrentIndex, Is.EqualTo(2));
        Assert.That(ui.LineComplete, Is.False);

        Tap();
        Assert.That(text.text, Is.EqualTo(lines[2]));
        Assert.That(text.text, Is.EqualTo(WitchDialogue.PistaFaltaFuegoOEscarcha));

        Tap();
        Tap();
        Assert.That(ui.CurrentIndex, Is.EqualTo(2));
        Assert.That(text.text, Is.EqualTo(lines[2]));
    }

    [Test]
    public void Indicator_OnlyWhenLineCompleteAndMoreLines()
    {
        StartWithStage1Session();
        Assert.That(IndicatorShown, Is.False, "Linea a medias.");

        Tap();
        Assert.That(IndicatorShown, Is.True, "Linea completa y quedan mas.");

        Tap();
        Assert.That(IndicatorShown, Is.False, "Nueva linea a medias.");

        Run(10f);
        Assert.That(IndicatorShown, Is.True, "Completa por tiempo y quedan mas.");

        Tap();
        Tap();
        Assert.That(ui.CurrentIndex, Is.EqualTo(2));
        Assert.That(ui.LineComplete, Is.True);
        Assert.That(IndicatorShown, Is.False, "Ultima linea: no hay a donde avanzar.");
    }

    [Test]
    public void Indicator_BlinksWithElapsedTime()
    {
        StartWithStage1Session();
        Tap();
        Assert.That(indicator.enabled, Is.True, "Empieza visible.");

        Run(.5f); // intervalo de parpadeo por defecto: 0,4 s
        Assert.That(indicator.enabled, Is.False);

        Run(.4f);
        Assert.That(indicator.enabled, Is.True);
        Assert.That(IndicatorShown, Is.True, "Parpadear no lo oculta del todo.");
    }

    [Test]
    public void RightClick_IsIgnored()
    {
        StartWithStage1Session();

        ui.OnPointerClick(Click(PointerEventData.InputButton.Right));
        ui.OnPointerClick(Click(PointerEventData.InputButton.Middle));

        Assert.That(ui.LineComplete, Is.False);
        Assert.That(ui.CurrentIndex, Is.Zero);
    }

    [Test]
    public void FirstVisit_MarksStageSeen()
    {
        StartWithStage1Session();

        Assert.That(GameSession.Current.HasSeenWitchStage(1), Is.True);
        Assert.That(GameSession.Current.HasSeenWitchStage(2), Is.False);
    }

    [Test]
    public void SecondVisit_ShowsOnlyCurrentHint()
    {
        StartWithStage1Session();
        canvasObject.SetActive(false);
        Assert.That(GameSession.Current.Inventory.TryAdd(PotionEffect.Fuego, 1), Is.True);

        canvasObject.SetActive(true);

        Assert.That(ui.LineCount, Is.EqualTo(1));
        Tap();
        Assert.That(text.text, Is.EqualTo(WitchDialogue.PistaElaborarDuelo1), "Pista actualizada.");
        Assert.That(IndicatorShown, Is.False);
    }

    [Test]
    public void NoSession_SingleSilentLine()
    {
        canvasObject.SetActive(true);
        Tap();

        Assert.That(text.text, Is.EqualTo(WitchDialogue.SinPartida));
        Assert.That(ui.LineCount, Is.EqualTo(1));
        Assert.That(IndicatorShown, Is.False);
    }

    [Test]
    public void Disabled_TapDoesNothing()
    {
        StartWithStage1Session();
        ui.enabled = false;

        Tap();

        Assert.That(ui.LineComplete, Is.False);
    }

    [Test]
    public void ZeroSpeed_ShowsWholeLineAtOnce()
    {
        Set("charactersPerSecond", 0f);
        string[] lines = StartWithStage1Session();

        Assert.That(text.text, Is.EqualTo(lines[0]));
        Assert.That(IndicatorShown, Is.True);
    }

    [Test]
    public void WithoutSoundObject_TypesWithoutErrors()
    {
        StartWithStage1Session();

        ui.Advance(.5f);

        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator Update_UsesUnscaledTime_EvenWhenPaused()
    {
        StartWithStage1Session();
        Time.timeScale = 0f;

        float start = Time.realtimeSinceStartup;
        while (!ui.LineComplete && Time.realtimeSinceStartup - start < 10f)
            yield return null;

        Assert.That(ui.LineComplete, Is.True, "Con timeScale 0 la linea debe terminar de escribirse.");
    }

    [TestCase("dialogueText")]
    [TestCase("advanceIndicator")]
    public void MissingReference_ReportsErrorAndDisables(string field)
    {
        Set(field, null);
        LogAssert.Expect(LogType.Error, "WitchDialogueUI: asigna Dialogue Text y Advance Indicator en el " +
            "Inspector. El componente se desactivara.");

        canvasObject.SetActive(true);

        Assert.That(ui.enabled, Is.False);
    }

    // ---- T23: sonido de la bruja en bucle mientras escribe ----

    [Test]
    public void TypingSound_LoopsWhileTyping_StopsWhenLineComplete()
    {
        StartWithStage1Session();
        Assert.That(SoundEffects.IsLoopRequested(ui), Is.True, "Escribiendo.");

        Tap(); // completa
        Assert.That(SoundEffects.IsLoopRequested(ui), Is.False);

        Tap(); // siguiente linea
        Assert.That(SoundEffects.IsLoopRequested(ui), Is.True);
        Run(10f); // se completa por tiempo
        Assert.That(SoundEffects.IsLoopRequested(ui), Is.False);
    }

    [Test]
    public void TypingSound_SilentDuringIntro_StartsAfterSkip()
    {
        AddIntro();
        StartWithStage1Session();
        Assert.That(SoundEffects.IsLoopRequested(ui), Is.False, "Durante la entrada no escribe.");

        Tap(); // salta la entrada

        Assert.That(SoundEffects.IsLoopRequested(ui), Is.True);
    }

    [Test]
    public void TypingSound_StopsWhenLeavingTheShop()
    {
        StartWithStage1Session();

        canvasObject.SetActive(false);

        Assert.That(SoundEffects.IsLoopRequested(ui), Is.False);
    }
}
