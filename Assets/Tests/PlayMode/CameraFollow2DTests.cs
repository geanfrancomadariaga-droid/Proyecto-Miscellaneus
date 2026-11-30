using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// Objetos creados por codigo: camara de tamano 5 en 16:9 y mapa de 24 x 14 centrado en (0, 0).
// En 16:9 la camara puede ir de x = -3.111 a 3.111 y de y = -2 a 2.
[Category("Integration")]
public class CameraFollow2DTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float RightEdge = 12f - 5f * 16f / 9f;
    private GameObject targetObject, boundsObject, cameraObject, entryObject;
    private CameraFollow2D follow;
    private float originalScale;

    [SetUp]
    public void SetUp()
    {
        GameSession.End();
        originalScale = Time.timeScale;
        Time.timeScale = 1f;

        targetObject = new GameObject("Objetivo de prueba");
        boundsObject = new GameObject("Limites de prueba");
        var bounds = boundsObject.AddComponent<MapBounds2D>();

        cameraObject = new GameObject("Camara de prueba");
        cameraObject.SetActive(false);
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        var view = cameraObject.AddComponent<Camera>();
        view.orthographic = true;
        view.orthographicSize = 5f;
        view.aspect = 16f / 9f;
        follow = cameraObject.AddComponent<CameraFollow2D>();
        Set(follow, "target", targetObject.transform);
        Set(follow, "bounds", bounds);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = originalScale;
        GameSession.End();
        foreach (var go in new[] { entryObject, cameraObject, boundsObject, targetObject })
            if (go != null) Object.DestroyImmediate(go);
    }

    [Test]
    public void NewMapBounds_Is24By14CenteredOnItsObject_AndUsesScale()
    {
        var bounds = boundsObject.GetComponent<MapBounds2D>();
        Assert.That(bounds.Area, Is.EqualTo(new Rect(-12f, -7f, 24f, 14f)));

        boundsObject.transform.position = new Vector3(2f, 1f, 0f);
        boundsObject.transform.localScale = new Vector3(2f, 1f, 1f);
        Assert.That(bounds.Area.center, Is.EqualTo(new Vector2(2f, 1f)));
        Assert.That(bounds.Area.size, Is.EqualTo(new Vector2(48f, 14f)));
    }

    [UnityTest]
    public IEnumerator FirstFrame_SnapsOntoTargetWithoutSweep_AndKeepsZ()
    {
        targetObject.transform.position = new Vector3(3f, 1.5f, 0f);

        cameraObject.SetActive(true);
        yield return null;
        yield return null;

        // Con suavizado no llegaria exacto en dos fotogramas: solo es exacto si se coloco de golpe.
        Assert.That(cameraObject.transform.position, Is.EqualTo(new Vector3(3f, 1.5f, -10f)));
    }

    [UnityTest]
    public IEnumerator TargetMoves_CameraFollowsSmoothly()
    {
        yield return StartAtOrigin();

        targetObject.transform.position = new Vector3(2f, 1f, 0f);
        yield return null;
        float first = cameraObject.transform.position.x;
        Assert.That(first, Is.GreaterThan(0f).And.LessThan(2f), "Avanza sin saltar de golpe.");

        yield return new WaitForSeconds(1.5f);
        Assert.That(Vector2.Distance(cameraObject.transform.position, new Vector2(2f, 1f)), Is.LessThan(.01f));
        Assert.That(cameraObject.transform.position.z, Is.EqualTo(-10f));
    }

    [UnityTest]
    public IEnumerator TargetBeyondEdge_CameraStopsAtEdge()
    {
        yield return StartAtOrigin();

        targetObject.transform.position = new Vector3(50f, -50f, 0f);
        float end = Time.time + 1.5f;
        while (Time.time < end)
        {
            yield return null;
            Vector3 position = cameraObject.transform.position;
            Assert.That(position.x, Is.LessThanOrEqualTo(RightEdge + 1e-4f), "Nunca muestra fuera del mapa.");
            Assert.That(position.y, Is.GreaterThanOrEqualTo(-2f - 1e-4f));
        }

        Assert.That(cameraObject.transform.position.x, Is.EqualTo(RightEdge).Within(.01f));
        Assert.That(cameraObject.transform.position.y, Is.EqualTo(-2f).Within(.01f));
    }

    [UnityTest]
    public IEnumerator Paused_CameraDoesNotMove_ThenResumes()
    {
        yield return StartAtOrigin();

        // La corrutina sigue despues de Update: el deltaTime de este fotograma ya esta calculado.
        // La pausa se nota desde el fotograma siguiente, como al pulsar el boton de pausa.
        Time.timeScale = 0f;
        yield return null;
        Assert.That(Time.deltaTime, Is.EqualTo(0f));

        targetObject.transform.position = new Vector3(2f, 1f, 0f);
        for (int i = 0; i < 5; i++)
            yield return null;
        Assert.That(cameraObject.transform.position, Is.EqualTo(new Vector3(0f, 0f, -10f)), "Quieta en pausa.");

        Time.timeScale = 1f;
        yield return new WaitForSeconds(1.5f);
        Assert.That(Vector2.Distance(cameraObject.transform.position, new Vector2(2f, 1f)), Is.LessThan(.01f));
    }

    // Al volver de la Tienda, BosqueEntryPoint mueve al jugador en Start y la camara se coloca
    // en su primer LateUpdate: aparece sobre el jugador ya colocado, en cualquier orden.
    [UnityTest]
    public IEnumerator ReturnPoint_CameraCreatedFirst_AppearsOnPlacedPlayer()
    {
        yield return ReturnPointCase(cameraFirst: true);
    }

    [UnityTest]
    public IEnumerator ReturnPoint_CameraCreatedLast_AppearsOnPlacedPlayer()
    {
        yield return ReturnPointCase(cameraFirst: false);
    }

    [Test]
    public void MissingReferences_LogsErrorAndDisables()
    {
        Set(follow, "bounds", null);

        LogAssert.Expect(LogType.Error, "CameraFollow2D: asigna Target y Bounds en el Inspector. El componente se desactivara.");
        cameraObject.SetActive(true);

        Assert.That(follow.enabled, Is.False);
    }

    [Test]
    public void PerspectiveCamera_LogsErrorAndDisables()
    {
        cameraObject.GetComponent<Camera>().orthographic = false;

        LogAssert.Expect(LogType.Error, "CameraFollow2D: la camara debe ser ortografica. El componente se desactivara.");
        cameraObject.SetActive(true);

        Assert.That(follow.enabled, Is.False);
    }

    private IEnumerator ReturnPointCase(bool cameraFirst)
    {
        GameSessionData session = GameSession.StartNew();
        var point = new Vector2(-3f, 2f);
        session.SetReturnPoint(point);
        targetObject.transform.position = new Vector3(7f, 5f, 0f);
        var body = targetObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;

        entryObject = new GameObject("Llegada de prueba");
        entryObject.SetActive(false);
        var entry = entryObject.AddComponent<BosqueEntryPoint>();
        Set(entry, "player", body);

        // Como al cargar una escena, se activan antes de la fase Update: Unity ejecuta todos los
        // Start pendientes antes de Update y LateUpdate. WaitForFixedUpdate sigue justo despues de
        // la fisica, antes de Update. (Activados despues de Update, la camara haria su LateUpdate
        // antes de que llegue el Start de BosqueEntryPoint; en el juego eso no pasa.)
        yield return new WaitForFixedUpdate();
        if (cameraFirst) cameraObject.SetActive(true);
        entryObject.SetActive(true);
        if (!cameraFirst) cameraObject.SetActive(true);
        yield return null;
        yield return null;

        Assert.That((Vector2)targetObject.transform.position, Is.EqualTo(point));
        Assert.That(cameraObject.transform.position, Is.EqualTo(new Vector3(point.x, point.y, -10f)),
            "Sin barrido desde la posicion anterior del jugador.");
    }

    private IEnumerator StartAtOrigin()
    {
        cameraObject.SetActive(true);
        yield return null;
        yield return null;
        Assert.That(cameraObject.transform.position, Is.EqualTo(new Vector3(0f, 0f, -10f)));
    }

    private static void Set(object owner, string field, object value) =>
        owner.GetType().GetField(field, Private).SetValue(owner, value);
}
