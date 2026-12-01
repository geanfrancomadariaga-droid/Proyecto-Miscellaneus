using NUnit.Framework;

[Category("Unit")]
public class TypewriterRevealTests
{
    [Test]
    public void Begin_StartsWithNothingVisible()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("Hola");

        Assert.That(reveal.VisibleCount, Is.Zero);
        Assert.That(reveal.IsComplete, Is.False);
        Assert.That(reveal.Text, Is.EqualTo("Hola"));
    }

    [Test]
    public void Advance_RevealsAtConfiguredSpeed_AndReturnsNewLetters()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abcdefghij");

        Assert.That(reveal.Advance(.25f), Is.EqualTo(2));
        Assert.That(reveal.VisibleCount, Is.EqualTo(2));
        Assert.That(reveal.Advance(.25f), Is.EqualTo(3), "El tiempo se acumula entre frames.");
        Assert.That(reveal.VisibleCount, Is.EqualTo(5));
    }

    [Test]
    public void ManySmallFrames_AccumulateTime()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abcdefghij");

        for (int i = 0; i < 6; i++)
            reveal.Advance(.05f); // ninguno llega a una letra entera solo

        Assert.That(reveal.VisibleCount, Is.EqualTo(2).Or.EqualTo(3));
    }

    [Test]
    public void Advance_NeverPassesTheEnd()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abc");

        Assert.That(reveal.Advance(100f), Is.EqualTo(3));
        Assert.That(reveal.IsComplete, Is.True);
        Assert.That(reveal.Advance(1f), Is.Zero);
        Assert.That(reveal.VisibleCount, Is.EqualTo(3));
    }

    [Test]
    public void NegativeTime_DoesNothing()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abc");

        Assert.That(reveal.Advance(-5f), Is.Zero);
        Assert.That(reveal.VisibleCount, Is.Zero);
    }

    [Test]
    public void Complete_ShowsEverything_AndReturnsMissingLetters()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abcdef");
        reveal.Advance(.2f);

        Assert.That(reveal.Complete(), Is.EqualTo(4));
        Assert.That(reveal.IsComplete, Is.True);
        Assert.That(reveal.Complete(), Is.Zero);
    }

    [Test]
    public void Begin_RestartsWithNewText()
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin("abc");
        reveal.Complete();

        reveal.Begin("xyz");

        Assert.That(reveal.VisibleCount, Is.Zero);
        Assert.That(reveal.Advance(.1f), Is.EqualTo(1), "El tiempo anterior no se arrastra.");
    }

    [TestCase(0f)]
    [TestCase(-3f)]
    public void ZeroOrNegativeSpeed_ShowsAllAtOnce(float speed)
    {
        var reveal = new TypewriterReveal(speed);
        reveal.Begin("abc");

        Assert.That(reveal.IsComplete, Is.True);
        Assert.That(reveal.VisibleCount, Is.EqualTo(3));
    }

    [TestCase("")]
    [TestCase(null)]
    public void EmptyOrNullText_IsCompleteAtOnce(string text)
    {
        var reveal = new TypewriterReveal(10f);
        reveal.Begin(text);

        Assert.That(reveal.Text, Is.Empty);
        Assert.That(reveal.IsComplete, Is.True);
        Assert.That(reveal.Advance(1f), Is.Zero);
    }
}
