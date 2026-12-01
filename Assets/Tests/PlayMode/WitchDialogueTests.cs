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
}
