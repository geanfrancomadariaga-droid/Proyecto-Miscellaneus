using System.Linq;
using NUnit.Framework;

[Category("Unit")]
public class WitchDialogueTests
{
    // Partida en la etapa pedida: 1 sin victorias, 2 tras el duelo 1, 3 tras el duelo 2.
    private static GameSessionData SessionAt(int stage)
    {
        var session = new GameSessionData();
        for (int duel = 1; duel < stage; duel++)
            session.Progression.RecordVictory(duel);
        session.CurrentDuel = stage;
        return session;
    }

    private static void Give(GameSessionData session, PotionEffect effect) =>
        Assert.That(session.Inventory.TryAdd(effect, 1), Is.True);

    private static string Hint(GameSessionData session) => WitchDialogue.LinesFor(session).Last();

    [Test]
    public void NoSession_OnlySilentLine()
    {
        Assert.That(WitchDialogue.LinesFor(null), Is.EqualTo(new[] { WitchDialogue.SinPartida }));
    }

    [Test]
    public void Stage1_DeliversBasesAndGrammar_ThenHint()
    {
        string[] lines = WitchDialogue.LinesFor(SessionAt(1));

        Assert.That(lines.Length, Is.EqualTo(3));
        Assert.That(lines[0], Is.EqualTo(WitchDialogue.EntregaBases));
        Assert.That(lines[1], Is.EqualTo(WitchDialogue.Gramatica));
    }

    [Test]
    public void Stage2_ExplainsSap_ThenHint()
    {
        string[] lines = WitchDialogue.LinesFor(SessionAt(2));

        Assert.That(lines.Length, Is.EqualTo(3));
        Assert.That(lines[0], Is.EqualTo(WitchDialogue.SaviaDesbloqueada));
        Assert.That(lines[1], Is.EqualTo(WitchDialogue.SaviaCura));
    }

    [Test]
    public void Stage3_DeliversDoubleRune_ThenHint()
    {
        string[] lines = WitchDialogue.LinesFor(SessionAt(3));

        Assert.That(lines.Length, Is.EqualTo(3));
        Assert.That(lines[0], Is.EqualTo(WitchDialogue.EntregaDoble));
        Assert.That(lines[1], Is.EqualTo(WitchDialogue.DobleExplicacion));
    }

    [Test]
    public void Deliveries_OnlyInTheirStage()
    {
        for (int stage = 1; stage <= 3; stage++)
        {
            string[] lines = WitchDialogue.LinesFor(SessionAt(stage));
            Assert.That(lines.Contains(WitchDialogue.EntregaBases), Is.EqualTo(stage == 1), $"Etapa {stage}");
            Assert.That(lines.Contains(WitchDialogue.SaviaCura), Is.EqualTo(stage == 2), $"Etapa {stage}");
            Assert.That(lines.Contains(WitchDialogue.EntregaDoble), Is.EqualTo(stage == 3), $"Etapa {stage}");
        }
    }

    [TestCase(1)]
    [TestCase(3)]
    public void NoFireOrFrost_AsksToGather(int stage)
    {
        Assert.That(Hint(SessionAt(stage)), Is.EqualTo(WitchDialogue.PistaFaltaFuegoOEscarcha));
    }

    [Test]
    public void Stage2_WithFireButNoSap_StillAsksForSap()
    {
        var session = SessionAt(2);
        Give(session, PotionEffect.Fuego);
        Give(session, PotionEffect.Escarcha);

        Assert.That(Hint(session), Is.EqualTo(WitchDialogue.PistaFaltaSavia));
    }

    [TestCase(1, PotionEffect.Fuego, WitchDialogue.PistaElaborarDuelo1)]
    [TestCase(1, PotionEffect.Escarcha, WitchDialogue.PistaElaborarDuelo1)]
    [TestCase(2, PotionEffect.Savia, WitchDialogue.PistaElaborarDuelo2)]
    [TestCase(3, PotionEffect.Fuego, WitchDialogue.PistaElaborarDuelo3)]
    [TestCase(3, PotionEffect.Escarcha, WitchDialogue.PistaElaborarDuelo3)]
    public void WithNeededIngredient_NotPrepared_SaysWhatToCraft(int stage, PotionEffect effect, string expected)
    {
        var session = SessionAt(stage);
        Give(session, effect);

        Assert.That(Hint(session), Is.EqualTo(expected));
    }

    [TestCase(1, PotionBase.Bomba, PotionEffect.Fuego, PotionModifier.Ninguno)]
    [TestCase(2, PotionBase.Vial, PotionEffect.Savia, PotionModifier.Ninguno)]
    [TestCase(3, PotionBase.Bomba, PotionEffect.Escarcha, PotionModifier.Doble)]
    public void Prepared_AsksToChallengeRival(int stage, PotionBase potionBase, PotionEffect effect,
        PotionModifier modifier)
    {
        var session = SessionAt(stage);
        Assert.That(session.Progression.RecordCraft(new PotionFormula(potionBase, effect, modifier)), Is.True);

        // Preparado tiene prioridad aunque el inventario este vacio.
        Assert.That(Hint(session), Is.EqualTo(string.Format(WitchDialogue.PistaPreparado, stage)));
        Assert.That(Hint(session), Does.EndWith($"reta al rival {stage}."));
    }

    [Test]
    public void Stage_FollowsUnlocks()
    {
        Assert.That(WitchDialogue.StageOf(SessionAt(1).Progression), Is.EqualTo(1));
        Assert.That(WitchDialogue.StageOf(SessionAt(2).Progression), Is.EqualTo(2));
        Assert.That(WitchDialogue.StageOf(SessionAt(3).Progression), Is.EqualTo(3));
    }

    [Test]
    public void LinesFor_DoesNotChangeSession()
    {
        var session = SessionAt(2);
        Give(session, PotionEffect.Savia);

        WitchDialogue.LinesFor(session);

        Assert.That(session.Inventory.GetQuantity(PotionEffect.Savia), Is.EqualTo(1));
        Assert.That(session.Progression.Prepared, Is.False);
        Assert.That(session.Phase, Is.EqualTo(DuelPhase.Preparation));
    }

    [Test]
    public void LinesFor_ReturnsNewArrayEachTime()
    {
        var session = SessionAt(1);
        string[] first = WitchDialogue.LinesFor(session);
        first[0] = "cambiado";

        Assert.That(WitchDialogue.LinesFor(session)[0], Is.EqualTo(WitchDialogue.EntregaBases));
    }

    // ---- Visitas (T15b) ----

    // Todas las pistas posibles para la etapa: la ultima linea debe ser una de estas.
    private static string[] HintsFor(int stage) => new[]
    {
        string.Format(WitchDialogue.PistaPreparado, stage), WitchDialogue.PistaFaltaFuegoOEscarcha,
        WitchDialogue.PistaFaltaSavia, WitchDialogue.PistaElaborarDuelo1, WitchDialogue.PistaElaborarDuelo2,
        WitchDialogue.PistaElaborarDuelo3
    };

    // Situaciones de inventario: vacio, cada ingrediente, todos, y preparado.
    private static GameSessionData Situation(int stage, string situation)
    {
        var session = SessionAt(stage);
        switch (situation)
        {
            case "Fuego": Give(session, PotionEffect.Fuego); break;
            case "Escarcha": Give(session, PotionEffect.Escarcha); break;
            case "Savia": Give(session, PotionEffect.Savia); break;
            case "Todos":
                Give(session, PotionEffect.Fuego);
                Give(session, PotionEffect.Escarcha);
                Give(session, PotionEffect.Savia);
                break;
            case "Preparado":
                var formula = stage == 1 ? new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego)
                    : stage == 2 ? new PotionFormula(PotionBase.Vial, PotionEffect.Savia)
                    : new PotionFormula(PotionBase.Bomba, PotionEffect.Escarcha, PotionModifier.Doble);
                Assert.That(session.Progression.RecordCraft(formula), Is.True);
                break;
        }
        return session;
    }

    private static readonly string[] Situations = { "Vacio", "Fuego", "Escarcha", "Savia", "Todos", "Preparado" };

    [Test]
    public void LastLine_IsAlwaysTheHint_AndOnlyTheLast([Values(1, 2, 3)] int stage,
        [ValueSource(nameof(Situations))] string situation)
    {
        string[] lines = WitchDialogue.LinesFor(Situation(stage, situation));
        string[] hints = HintsFor(stage);

        Assert.That(hints, Does.Contain(lines[lines.Length - 1]));
        for (int i = 0; i < lines.Length - 1; i++)
            Assert.That(hints, Does.Not.Contain(lines[i]), $"La linea {i} no debe ser una pista.");
    }

    [Test]
    public void LinesForVisit_FirstVisit_IsTheWholeDialogue([Values(1, 2, 3)] int stage)
    {
        var session = SessionAt(stage);

        Assert.That(WitchDialogue.LinesForVisit(session), Is.EqualTo(WitchDialogue.LinesFor(session)));
    }

    [Test]
    public void LinesForVisit_StageSeen_OnlyTheHint([Values(1, 2, 3)] int stage,
        [ValueSource(nameof(Situations))] string situation)
    {
        var session = Situation(stage, situation);
        session.MarkWitchStageSeen(stage);

        Assert.That(WitchDialogue.LinesForVisit(session), Is.EqualTo(new[] { Hint(session) }));
    }

    [Test]
    public void LinesForVisit_HintFollowsCurrentInventory()
    {
        var session = SessionAt(1);
        session.MarkWitchStageSeen(1);
        Assert.That(WitchDialogue.LinesForVisit(session), Is.EqualTo(new[] { WitchDialogue.PistaFaltaFuegoOEscarcha }));

        Give(session, PotionEffect.Escarcha);

        Assert.That(WitchDialogue.LinesForVisit(session), Is.EqualTo(new[] { WitchDialogue.PistaElaborarDuelo1 }));
    }

    [Test]
    public void LinesForVisit_SeenOtherStage_StillWholeDialogue()
    {
        var session = SessionAt(2);
        session.MarkWitchStageSeen(1);

        Assert.That(WitchDialogue.LinesForVisit(session).Length, Is.EqualTo(3));
    }

    [Test]
    public void LinesForVisit_NoSession_SilentLine()
    {
        Assert.That(WitchDialogue.LinesForVisit(null), Is.EqualTo(new[] { WitchDialogue.SinPartida }));
    }

    [Test]
    public void LinesForVisit_DoesNotMarkStage()
    {
        var session = SessionAt(1);

        WitchDialogue.LinesForVisit(session);

        Assert.That(session.HasSeenWitchStage(1), Is.False);
    }

    // El dialogo usa rich text (<color>) para la parte aun no escrita: un "<" o ">" en un texto
    // podria romper las etiquetas.
    [Test]
    public void Texts_HaveNoAngleBrackets()
    {
        var texts = typeof(WitchDialogue)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()).ToArray();

        Assert.That(texts.Length, Is.GreaterThanOrEqualTo(13));
        foreach (string text in texts)
            Assert.That(text.IndexOfAny(new[] { '<', '>' }), Is.EqualTo(-1), text);
    }
}
