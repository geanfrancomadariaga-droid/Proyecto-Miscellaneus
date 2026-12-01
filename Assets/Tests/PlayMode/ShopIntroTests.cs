using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// El tiempo se avanza con Advance(segundos) en pasos pequenos para no depender de los frames.
// Tiempos por defecto: 1,0 s nitido, 0,6 s fundido, 0,3 s aparicion; paso maximo 1/30 s.
public class ShopIntroTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Step = 1f / 60f;
    private GameObject root;
    private ShopIntro intro;
    private Image blurred, shade;
    private CanvasGroup foreground;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("ShopIntroTest", typeof(Canvas));
        root.SetActive(false);
        blurred = NewImage("FondoDifuminado", Color.white);
        shade = NewImage("Sombra", Color.black);
        var front = new GameObject("PrimerPlano", typeof(RectTransform), typeof(CanvasGroup));
        front.transform.SetParent(root.transform, false);
        foreground = front.GetComponent<CanvasGroup>();
        intro = root.AddComponent<ShopIntro>();
        Set("blurred", blurred);
        Set("shade", shade);
        Set("foreground", foreground);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
    }

    private Image NewImage(string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root.transform, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private void Set(string field, object value) =>
        typeof(ShopIntro).GetField(field, Private).SetValue(intro, value);

    // Simula frames normales de 1/60 s.
    private void Run(float seconds)
    {
        for (float t = 0f; t < seconds - .0001f; t += Step)
            intro.Advance(Step);
    }

    private void AssertButtonsBlocked()
    {
        Assert.That(foreground.interactable, Is.False);
        Assert.That(foreground.blocksRaycasts, Is.False);
    }

    [Test]
    public void Enable_StartsSharp_WithForegroundHiddenAndBlocked()
    {
        root.SetActive(true);

        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Sharp));
        Assert.That(blurred.color.a, Is.Zero);
        Assert.That(shade.color.a, Is.Zero);
        Assert.That(foreground.alpha, Is.Zero);
        AssertButtonsBlocked();
    }

    [Test]
    public void Phases_InOrder_WithExpectedValues()
    {
        root.SetActive(true);

        Run(.5f);
        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Sharp));
        Assert.That(blurred.color.a, Is.Zero, "Nitido durante 1 s.");
        Assert.That(foreground.alpha, Is.Zero);

        Run(.8f); // t = 1,3 s: mitad del fundido
        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Fade));
        Assert.That(blurred.color.a, Is.EqualTo(.5f).Within(.03f));
        Assert.That(shade.color.a, Is.EqualTo(.275f).Within(.02f));
        Assert.That(foreground.alpha, Is.Zero, "El primer plano espera al fundido.");
        AssertButtonsBlocked();

        Run(.45f); // t = 1,75 s: mitad de la aparicion
        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Reveal));
        Assert.That(blurred.color.a, Is.EqualTo(1f));
        Assert.That(foreground.alpha, Is.EqualTo(.5f).Within(.06f));
        AssertButtonsBlocked();

        Run(.2f); // t = 1,95 s
        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Finished));
        Assert.That(intro.IsFinished, Is.True);
        Assert.That(foreground.alpha, Is.EqualTo(1f));
        Assert.That(shade.color.a, Is.EqualTo(.55f).Within(.001f));
        Assert.That(foreground.interactable && foreground.blocksRaycasts, Is.True, "Ya se pueden pulsar.");
    }

    [Test]
    public void HugeStep_IsLimitedToMaxStep()
    {
        root.SetActive(true);

        intro.Advance(5f); // por ejemplo, el frame de carga de la escena

        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Sharp), "Solo avanza 1/30 s.");
        Assert.That(blurred.color.a, Is.Zero);
        Assert.That(foreground.alpha, Is.Zero);
    }

    [Test]
    public void NegativeStep_DoesNothing()
    {
        root.SetActive(true);
        Run(1.3f);
        float before = blurred.color.a;

        intro.Advance(-1f);

        Assert.That(blurred.color.a, Is.EqualTo(before));
    }

    [Test]
    public void Skip_GoesToFinalState()
    {
        root.SetActive(true);
        Run(.2f);

        intro.Skip();

        Assert.That(intro.IsFinished, Is.True);
        Assert.That(blurred.color.a, Is.EqualTo(1f));
        Assert.That(shade.color.a, Is.EqualTo(.55f).Within(.001f));
        Assert.That(foreground.alpha, Is.EqualTo(1f));
        Assert.That(foreground.interactable && foreground.blocksRaycasts, Is.True);
    }

    [Test]
    public void Reenable_StartsAgain()
    {
        root.SetActive(true);
        intro.Skip();

        intro.enabled = false;
        intro.enabled = true;

        Assert.That(intro.CurrentPhase, Is.EqualTo(ShopIntro.Phase.Sharp));
        Assert.That(foreground.alpha, Is.Zero);
        AssertButtonsBlocked();
    }

    [Test]
    public void ZeroDurations_FinishAtOnce()
    {
        Set("sharpHold", 0f);
        Set("fadeDuration", 0f);
        Set("revealDuration", 0f);

        root.SetActive(true);

        Assert.That(intro.IsFinished, Is.True);
        Assert.That(foreground.alpha, Is.EqualTo(1f));
    }

    [TestCase("blurred")]
    [TestCase("shade")]
    [TestCase("foreground")]
    public void MissingReference_ReportsErrorAndDisables(string field)
    {
        Set(field, null);
        LogAssert.Expect(LogType.Error, "ShopIntro: asigna Blurred, Shade y Foreground en el Inspector. " +
            "El componente se desactivara.");

        root.SetActive(true);

        Assert.That(intro.enabled, Is.False);
    }
}
