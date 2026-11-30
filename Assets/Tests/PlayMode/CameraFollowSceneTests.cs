using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Escena guardada por "Integrar camara que sigue". No fija la posicion ni el tamano de
// "Limites del mapa": se pueden ajustar en el Editor.
[Category("Integration")]
public class CameraFollowSceneTests : SampleDuelTestFixture
{
    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.StartNew();
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        GameSession.End();
    }

    [Test]
    public void SavedScene_MainCameraFollowsPlayerWithinMapLimits()
    {
        var follow = All<CameraFollow2D>().Single();
        Assert.That(follow.name, Is.EqualTo("Main Camera"));
        Assert.That(follow.transform.parent, Is.Null);
        Assert.That(follow.GetComponent<Camera>().orthographic, Is.True);
        Assert.That(follow.transform.position.z, Is.EqualTo(-10f));

        var limits = sample.GetRootGameObjects().Single(go => go.name == "Límites del mapa");
        Assert.That(All<MapBounds2D>().Single(), Is.SameAs(limits.GetComponent<MapBounds2D>()));
        Assert.That(limits.GetComponent<Collider2D>(), Is.Null, "Los limites no usan fisica.");
        Assert.That(CameraFollowAssert.Field(follow, "target"), Is.SameAs(player.transform));
        Assert.That(CameraFollowAssert.Field(follow, "bounds"), Is.SameAs(limits.GetComponent<MapBounds2D>()));
    }

    [UnityTest]
    public IEnumerator AtStart_CameraIsOnPlayerWithinLimits()
    {
        yield return null; // Asegura que ya paso el primer LateUpdate.

        CameraFollowAssert.On(All<CameraFollow2D>().Single(), player.transform.position);
    }
}

// Volver de la Tienda: la partida trae un punto de retorno y el Bosque se carga de nuevo.
// El punto se lee de la escena ("Retorno de la tienda"): se carga una vez para leerlo y otra con él.
[Category("Integration")]
public class CameraFollowReturnTests : SampleDuelTestFixture
{
    private Vector2? returnPoint;

    protected override AsyncOperation LoadAdditive(int index)
    {
        var session = GameSession.StartNew();
        if (returnPoint.HasValue)
            session.SetReturnPoint(returnPoint.Value);
        return base.LoadAdditive(index);
    }

    [TearDown]
    public void EndSession()
    {
        returnPoint = null;
        GameSession.End();
    }

    [UnityTest]
    public IEnumerator FromShop_CameraAppearsOnReturnPointWithoutSweep()
    {
        Vector2 start = player.transform.position;
        Vector2 back = sample.GetRootGameObjects().Single(go => go.name == "Entrada a la tienda")
            .transform.Find("Retorno de la tienda").position;
        SceneManager.SetActiveScene(original);
        yield return SceneManager.UnloadSceneAsync(sample);
        returnPoint = back;
        yield return LoadCopy(SceneUtility.GetBuildIndexByScenePath(ScenePath));
        yield return null; // Asegura que ya paso el primer LateUpdate.

        var follow = All<CameraFollow2D>().Single();
        // Misma tolerancia que la camara: la interpolacion del cuerpo puede dejar ruido de decimales.
        Assert.That(Vector2.Distance(player.transform.position, back), Is.LessThan(1e-4f));
        CameraFollowAssert.On(follow, back);
        // Si hubiera barrido desde el inicio, la camara seguiria cerca de donde empieza el jugador.
        var view = follow.GetComponent<Camera>();
        Vector2 fromStart = CameraBoundsCalculator.Clamp(start,
            ((MapBounds2D)CameraFollowAssert.Field(follow, "bounds")).Area, view.orthographicSize, view.aspect);
        Assert.That(Vector2.Distance(follow.transform.position, fromStart), Is.GreaterThan(1f));
    }
}

public static class CameraFollowAssert
{
    // La camara debe estar donde la pone la funcion de limites, con su z de siempre.
    public static void On(CameraFollow2D follow, Vector2 point)
    {
        var view = follow.GetComponent<Camera>();
        Rect area = ((MapBounds2D)Field(follow, "bounds")).Area;
        Vector2 expected = CameraBoundsCalculator.Clamp(point, area, view.orthographicSize, view.aspect);

        Vector3 position = follow.transform.position;
        Assert.That(Vector2.Distance(position, expected), Is.LessThan(1e-4f), $"Camara en {expected}");
        Assert.That(position.z, Is.EqualTo(-10f));
    }

    public static object Field(CameraFollow2D follow, string name) =>
        typeof(CameraFollow2D).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(follow);
}
