using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Sin partida: EquippedPotionCharges empieza con 5 Bomba + Fuego propias.
[Category("Integration")]
public class PotionChargesHUDTests
{
    private GameObject stockObject, hudObject;
    private EquippedPotionCharges equipment;
    private PotionChargesHUD hud;
    private Text fire, frost, sap;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        stockObject = new GameObject("Reservas de prueba");
        equipment = stockObject.AddComponent<EquippedPotionCharges>();

        hudObject = new GameObject("HUD de cargas", typeof(RectTransform));
        hudObject.SetActive(false);
        hud = hudObject.AddComponent<PotionChargesHUD>();
        fire = NewText("Fuego");
        frost = NewText("Escarcha");
        sap = NewText("Savia");
        Set("charges", equipment);
        Set("fireText", fire);
        Set("frostText", frost);
        Set("sapText", sap);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(hudObject);
        Object.DestroyImmediate(stockObject);
    }

    [Test]
    public void ShowsTheThreeReserves()
    {
        hudObject.SetActive(true);

        Assert.That(fire.text, Is.EqualTo("Bomba · Fuego: 5"));
        Assert.That(frost.text, Is.EqualTo("Escarcha: 0"));
        Assert.That(sap.text, Is.EqualTo("Savia: 0"));
    }

    [UnityTest]
    public IEnumerator ChargesChange_TextsUpdate()
    {
        hudObject.SetActive(true);

        Assert.That(equipment.TryAdd(new PotionFormula(PotionBase.Vial, PotionEffect.Escarcha, PotionModifier.Doble), 2),
            Is.True);
        Assert.That(equipment.TryConsumeCharge(), Is.True);
        yield return null;

        Assert.That(fire.text, Is.EqualTo("Bomba · Fuego: 4"));
        Assert.That(frost.text, Is.EqualTo("Vial · Escarcha Doble: 2"));
    }

    [UnityTest]
    public IEnumerator EmptiedReserve_ShowsZero()
    {
        hudObject.SetActive(true);

        while (equipment.TryConsumeCharge()) { }
        yield return null;

        Assert.That(fire.text, Is.EqualTo("Fuego: 0"));
    }

    [UnityTest]
    public IEnumerator MissingChargesOrText_IsSafe()
    {
        Set("charges", null);
        Set("sapText", null);
        hudObject.SetActive(true);
        yield return null;

        Assert.That(fire.text, Is.EqualTo("Fuego: 0"));
        Assert.That(sap.text, Is.Empty);
        LogAssert.NoUnexpectedReceived();
    }

    private Text NewText(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(hudObject.transform, false);
        return go.GetComponent<Text>();
    }

    private void Set(string field, object value) =>
        typeof(PotionChargesHUD).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hud, value);
}
