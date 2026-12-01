using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// El tiempo se avanza con Advance(segundos) para no depender de los frames.
public class ShopBackdropFadeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private ShopBackdropFade fade;
    private Image blurred, shade;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("ShopBackdropFadeTest", typeof(Canvas));
        root.SetActive(false);
        blurred = NewImage("FondoDifuminado", Color.white);
        shade = NewImage("Sombra", Color.black);
        fade = root.AddComponent<ShopBackdropFade>();
        Set("blurred", blurred);
        Set("shade", shade);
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
        typeof(ShopBackdropFade).GetField(field, Private).SetValue(fade, value);

    [Test]
    public void Enable_StartsSharp()
    {
        root.SetActive(true);

        Assert.That(fade.Progress, Is.Zero);
        Assert.That(blurred.color.a, Is.Zero);
        Assert.That(shade.color.a, Is.Zero);
    }

    [Test]
    public void HalfDuration_HalfBlurred()
    {
        root.SetActive(true);

        fade.Advance(.3f);

        Assert.That(blurred.color.a, Is.EqualTo(.5f).Within(.001f));
        Assert.That(shade.color.a, Is.EqualTo(.275f).Within(.001f));
    }

    [Test]
    public void AfterDuration_FullyBlurredWithShade_AndStays()
    {
        root.SetActive(true);

        fade.Advance(.6f);
        fade.Advance(5f);

        Assert.That(fade.Progress, Is.EqualTo(1f));
        Assert.That(blurred.color.a, Is.EqualTo(1f));
        Assert.That(shade.color.a, Is.EqualTo(.55f).Within(.001f));
        Assert.That(new Color(shade.color.r, shade.color.g, shade.color.b), Is.EqualTo(Color.black),
            "Solo cambia el alfa.");
    }

    [Test]
    public void Reenable_StartsSharpAgain()
    {
        root.SetActive(true);
        fade.Advance(1f);

        fade.enabled = false;
        fade.enabled = true;

        Assert.That(blurred.color.a, Is.Zero);
    }

    [TestCase("blurred")]
    [TestCase("shade")]
    public void MissingReference_ReportsErrorAndDisables(string field)
    {
        Set(field, null);
        LogAssert.Expect(LogType.Error, "ShopBackdropFade: asigna Blurred y Shade en el Inspector. " +
            "El componente se desactivara.");

        root.SetActive(true);

        Assert.That(fade.enabled, Is.False);
    }
}
