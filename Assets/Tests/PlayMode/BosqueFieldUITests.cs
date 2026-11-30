using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// T16: el Bosque ya no tiene la mesa de la bruja ni "Acción de campo"; la pausa es el botón II.
[Category("Integration")]
public class BosqueFieldUITests : SampleDuelTestFixture
{
    [Test]
    public void Preparation_NoWitchTableOrFieldAction_AndReadyTextSaysChallenge()
    {
        Click("Acción de partida"); // INICIAR PARTIDA
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Preparation));

        foreach (string retired in new[] { "Acción de campo", "Comenzar duelo", "Recolectar", "ButtonElaborarBomba" })
            Assert.That(All<Button>().Any(b => b.name == retired), Is.False, retired);
        Assert.That(All<Transform>().Any(t => t.name == "Mesa de la bruja"), Is.False);
        Assert.That(All<Text>().Any(t => t.text.Contains("VISITAR BRUJA")), Is.False);
        Assert.That(typeof(DuelFlowUI).GetField("fieldAction", Private), Is.Null);
        Assert.That(typeof(DuelFlowUI).GetField("workshop", Private), Is.Null);
        Assert.That(PauseButton().gameObject.activeInHierarchy, Is.False, "II solo en combate.");

        var status = Named<Text>("TargetHealth");
        Assert.That(status.text, Is.EqualTo("Duelo 1/3 · Elabora una poción. Recoge ingredientes."));
        Supply();
        crafting.CraftFireBomb();
        Assert.That(status.text, Is.EqualTo("Duelo 1/3 · Todo listo. Reta al rival."));
    }

    [Test]
    public void PauseButton_OnlyInCombat_PausesWithModalAndResumes()
    {
        Assert.That(PauseButton().gameObject.activeInHierarchy, Is.False, "Menu");
        ReachCombat(1);

        Button pause = PauseButton();
        Assert.That(pause.isActiveAndEnabled && pause.IsInteractable(), Is.True, "Combat");
        Assert.That(pause.GetComponentInChildren<Text>(true).text, Is.EqualTo("II"));
        Click("Pausa");

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Paused));
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(pause.gameObject.activeInHierarchy, Is.False, "Paused");
        Assert.That(Named<Text>("Mensaje").text, Is.EqualTo("Duelo 1/3 en pausa"));
        Assert.That(Named<Button>("Acción de partida").GetComponentInChildren<Text>(true).text, Is.EqualTo("REANUDAR"));

        Click("Acción de partida");

        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        Assert.That(pause.isActiveAndEnabled, Is.True);
    }

    [TestCase(DuelPhase.Reward)]
    [TestCase(DuelPhase.Defeated)]
    [TestCase(DuelPhase.Completed)]
    public void PauseButton_HiddenAfterCombat(DuelPhase phase)
    {
        ReachCombat(phase == DuelPhase.Completed ? 3 : 1);

        if (phase == DuelPhase.Defeated) player.TakeDamage(player.MaxHealth);
        else DefeatOpponent();

        Assert.That(sequence.Phase, Is.EqualTo(phase));
        Assert.That(PauseButton().gameObject.activeInHierarchy, Is.False);
    }

    [Test]
    public void PauseButton_SixtyBySixty_InsideSafeArea_WithoutOverlappingCombatControls()
    {
        ReachCombat(1);
        Canvas.ForceUpdateCanvases();
        float scale = PauseButton().GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
        Rect pause = ScreenRect(PauseButton().transform);

        Assert.That(pause.width / scale, Is.EqualTo(60f).Within(.01f));
        Assert.That(pause.height / scale, Is.EqualTo(60f).Within(.01f));
        Rect safe = Screen.safeArea;
        Assert.That(pause.xMin >= safe.xMin && pause.yMin >= safe.yMin &&
            pause.xMax <= safe.xMax && pause.yMax <= safe.yMax, Is.True, $"{pause} dentro de {safe}");
        foreach (string other in new[]
            { "PotionSelectionButtonUI", "PotionAimControl", "MeleeButtonX", "Usar vial", "Estado de efectos", "TargetHealth" })
        {
            Rect rect = ScreenRect(All<RectTransform>().Single(r => r.name == other));
            Assert.That(pause.Overlaps(rect), Is.False, $"II se solapa con {other}");
        }
    }

    // Ninguna referencia local de la escena guardada apunta a un objeto que ya no existe.
    [Test]
    public void SavedScene_HasNoBrokenLocalReferences()
    {
        string yaml = File.ReadAllText(ScenePath);
        var ids = new System.Collections.Generic.HashSet<string>(
            Regex.Matches(yaml, @"--- !u!\d+ &(\d+)").Cast<Match>().Select(m => m.Groups[1].Value));
        var broken = Regex.Matches(yaml, @"\{fileID: (\d+)\}").Cast<Match>()
            .Select(m => m.Groups[1].Value).Where(id => id != "0" && !ids.Contains(id)).Distinct().ToArray();

        Assert.That(broken, Is.Empty);
    }

    private Button PauseButton() => Named<Button>("Pausa");

    private static Rect ScreenRect(Transform transform)
    {
        var corners = new Vector3[4];
        ((RectTransform)transform).GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}

// Ciclo completo: preparado en Alquimia (con la partida), RETAR AL RIVAL en el Bosque y pausa con II.
[Category("Integration")]
public class BosqueFieldUICycleTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        GameSessionData session = GameSession.StartNew();
        var rig = CraftingRig.Create();
        Assert.That(session.Inventory.TryAdd(PotionEffect.Fuego, 1), Is.True);
        rig.Controller.CraftSelectedFormula();
        rig.Destroy();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [UnityTest]
    public IEnumerator PreparedInAlchemy_ChallengeRival_ThenPauseAndResume()
    {
        Assert.That(Named<Text>("TargetHealth").text, Is.EqualTo("Duelo 1/3 · Todo listo. Reta al rival."));
        var place = sample.GetRootGameObjects().Single(go => go.name == "Lugar del duelo");
        var body = player.GetComponent<Rigidbody2D>();
        body.position = place.GetComponent<BoxCollider2D>().bounds.center; // Zona de RETAR.
        body.linearVelocity = Vector2.zero;
        body.WakeUp();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        var prompt = All<InteractionPromptUI>().Single();
        var challenge = (Button)typeof(InteractionPromptUI).GetField("button", Private).GetValue(prompt);
        Assert.That(challenge.GetComponentInChildren<Text>(true).text, Is.EqualTo("RETAR AL RIVAL 1/3"));
        challenge.onClick.Invoke();
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));

        Click("Pausa");
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Paused));
        Click("Acción de partida"); // REANUDAR
        Assert.That(sequence.Phase, Is.EqualTo(DuelPhase.Combat));
    }
}
