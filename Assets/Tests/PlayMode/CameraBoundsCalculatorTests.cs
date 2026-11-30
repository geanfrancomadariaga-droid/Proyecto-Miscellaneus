using NUnit.Framework;
using UnityEngine;

// Mapa de 24 x 14 centrado en (0, 0) y camara de tamano 5, como en SampleScene.
[Category("Unit")]
public class CameraBoundsCalculatorTests
{
    private const float Size = 5f;
    private const float Wide = 16f / 9f;
    private const float Tolerance = 1e-4f;
    private static readonly Rect Map = new Rect(-12f, -7f, 24f, 14f);

    [Test]
    public void InsideMap_FollowsTarget()
    {
        var target = new Vector2(1f, .5f);

        Assert.That(CameraBoundsCalculator.Clamp(target, Map, Size, Wide), Is.EqualTo(target));
    }

    // Media anchura en 16:9 = 8.889: la camara se detiene en 12 - 8.889 = 3.111. Media altura = 5: 7 - 5 = 2.
    [TestCase(50f, 0f, 3.1111f, 0f, TestName = "Borde derecho")]
    [TestCase(-50f, 0f, -3.1111f, 0f, TestName = "Borde izquierdo")]
    [TestCase(0f, 50f, 0f, 2f, TestName = "Borde superior")]
    [TestCase(0f, -50f, 0f, -2f, TestName = "Borde inferior")]
    [TestCase(50f, -50f, 3.1111f, -2f, TestName = "Esquina inferior derecha")]
    public void AtEachEdge_Stops(float targetX, float targetY, float expectedX, float expectedY)
    {
        Vector2 result = CameraBoundsCalculator.Clamp(new Vector2(targetX, targetY), Map, Size, Wide);

        Assert.That(result.x, Is.EqualTo(expectedX).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(expectedY).Within(Tolerance));
    }

    // 18.5:9 (Galaxy J6+) ensena mas ancho: la camara se detiene antes que en 16:9.
    [TestCase(16f / 9f, 3.1111f, TestName = "Aspect 16:9")]
    [TestCase(18.5f / 9f, 1.7222f, TestName = "Aspect 18.5:9")]
    public void Aspect_ChangesWhereRightEdgeStops(float aspect, float expectedX)
    {
        Vector2 result = CameraBoundsCalculator.Clamp(new Vector2(50f, 0f), Map, Size, aspect);

        Assert.That(result.x, Is.EqualTo(expectedX).Within(Tolerance));
    }

    [Test]
    public void MapNarrowerThanView_CentersOnThatAxis_FollowsOnTheOther()
    {
        // 16 de ancho (< 17.78 de la vista) centrado en x = 1; 30 de alto.
        var narrow = new Rect(-7f, -15f, 16f, 30f);

        Vector2 result = CameraBoundsCalculator.Clamp(new Vector2(5f, 6f), narrow, Size, Wide);

        Assert.That(result.x, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(6f).Within(Tolerance));
    }

    [Test]
    public void MapSmallerThanView_CentersOnBothAxes()
    {
        var small = new Rect(2f, 3f, 4f, 4f);

        Vector2 result = CameraBoundsCalculator.Clamp(new Vector2(-20f, 20f), small, Size, Wide);

        Assert.That(result.x, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void MapExactlyTheSizeOfView_StaysCentered()
    {
        var exact = new Rect(-Size * Wide, -Size, 2f * Size * Wide, 2f * Size);

        Vector2 result = CameraBoundsCalculator.Clamp(new Vector2(3f, -2f), exact, Size, Wide);

        Assert.That(result.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void InvalidData_ReturnsTargetUnchanged()
    {
        var target = new Vector2(40f, -40f);

        Assert.That(CameraBoundsCalculator.Clamp(target, Map, Size, 0f), Is.EqualTo(target), "aspect 0");
        Assert.That(CameraBoundsCalculator.Clamp(target, Map, -1f, Wide), Is.EqualTo(target), "tamano negativo");
        Assert.That(CameraBoundsCalculator.Clamp(target, Map, float.NaN, Wide), Is.EqualTo(target), "tamano NaN");
        Assert.That(CameraBoundsCalculator.Clamp(target, new Rect(0f, 0f, 0f, 10f), Size, Wide),
            Is.EqualTo(target), "mapa sin ancho");
        Assert.That(CameraBoundsCalculator.Clamp(target, new Rect(0f, 0f, float.PositiveInfinity, 10f), Size, Wide),
            Is.EqualTo(target), "mapa infinito");
    }
}
