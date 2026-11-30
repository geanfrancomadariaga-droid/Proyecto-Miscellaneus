#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// En edicion, antes de Play: mueve los objetos colocables en una copia de SampleScene,
// vuelve a ejecutar los menus de integracion y guarda la copia. SampleScene no se guarda.
public class MovedPlacementTestScene : IPrebuildSetup, IPostBuildCleanup
{
    private const string Key = "Miscellaneus.Tests.MovedPlacementScene";
    public static readonly Vector3 MovedPlace = new Vector3(-4f, -3f, 0f);
    public static readonly Vector3 MovedEntrance = new Vector3(-6f, 2f, 0f);
    public static readonly Vector3 MovedReturnLocal = new Vector3(0f, -2f, 0f);
    public static readonly Vector3 MovedLimits = new Vector3(5f, -2f, 0f);
    public static readonly Vector2 ResizedLimits = new Vector2(40f, 30f);
    // Celda del suelo "repintada a mano" con una roca: el menú del mapa no debe tocarla.
    public static readonly Vector3Int RepaintedCell = new Vector3Int(3, 3, 0);
    public static string Path => SessionState.GetString(Key, "");

    public void Setup()
    {
        var previous = SceneManager.GetActiveScene();
        var sample = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(sample);
            Root(sample, "Lugar del duelo").transform.position = MovedPlace;
            var entrance = Root(sample, "Entrada a la tienda").transform;
            entrance.position = MovedEntrance;
            entrance.Find("Retorno de la tienda").localPosition = MovedReturnLocal;
            var limits = Root(sample, "Límites del mapa");
            limits.transform.position = MovedLimits;
            var size = new SerializedObject(limits.GetComponent<MapBounds2D>());
            size.FindProperty("size").vector2Value = ResizedLimits;
            size.ApplyModifiedPropertiesWithoutUndo();
            var ground = Root(sample, "Mapa").transform.Find("Suelo").GetComponent<UnityEngine.Tilemaps.Tilemap>();
            ground.SetTile(RepaintedCell, AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>("Assets/Art/Tiles/Roca.asset"));

            Assert.That(EditorApplication.ExecuteMenuItem("Tools/Miscellaneus/Integrar reto al rival"), Is.True);
            Assert.That(EditorApplication.ExecuteMenuItem("Tools/Miscellaneus/Integrar entrada a la tienda"), Is.True);
            Assert.That(EditorApplication.ExecuteMenuItem("Tools/Miscellaneus/Integrar cámara que sigue"), Is.True);
            Assert.That(EditorApplication.ExecuteMenuItem("Tools/Miscellaneus/Integrar mapa del bosque"), Is.True);
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Tests/PlayMode/MovedPlacementTest.unity");
            Assert.That(EditorSceneManager.SaveScene(sample, path, true), Is.True);
            SessionState.SetString(Key, path);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(sample, true);
        }
    }

    public void Cleanup()
    {
        if (Path.Length == 0) return;
        Assert.That(AssetDatabase.DeleteAsset(Path), Is.True, Path);
        SessionState.EraseString(Key);
    }

    private static GameObject Root(Scene scene, string name) =>
        scene.GetRootGameObjects().Single(go => go.name == name);
}

[Category("Integration")]
[PrebuildSetup(typeof(MovedPlacementTestScene)), PostBuildCleanup(typeof(MovedPlacementTestScene))]
public class IntegrationPlacementTests : SampleDuelTestFixture
{
    protected override string ScenePath => MovedPlacementTestScene.Path;

    protected override AsyncOperation LoadAdditive(int index)
    {
        GameSession.End();
        return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
    }

    [Test]
    public void RerunningIntegration_KeepsMovedPositions()
    {
        var place = RootNamed("Lugar del duelo").transform;
        var entrance = RootNamed("Entrada a la tienda").transform;
        var back = entrance.Find("Retorno de la tienda");

        Assert.That(place.position, Is.EqualTo(MovedPlacementTestScene.MovedPlace));
        Assert.That(place.position, Is.Not.EqualTo(rivals[0].transform.position),
            "La posicion del rival 1 solo se usa al crear el lugar.");
        Assert.That(entrance.position, Is.EqualTo(MovedPlacementTestScene.MovedEntrance));
        Assert.That(back.localPosition, Is.EqualTo(MovedPlacementTestScene.MovedReturnLocal));
    }

    [Test]
    public void RerunningCameraIntegration_KeepsMovedAndResizedMapLimits()
    {
        var limits = RootNamed("Límites del mapa").GetComponent<MapBounds2D>();

        Assert.That(limits.transform.position, Is.EqualTo(MovedPlacementTestScene.MovedLimits));
        Assert.That(limits.Area.center, Is.EqualTo((Vector2)MovedPlacementTestScene.MovedLimits));
        Assert.That(limits.Area.size, Is.EqualTo(MovedPlacementTestScene.ResizedLimits));

        var follow = All<CameraFollow2D>().Single();
        Assert.That(All<MapBounds2D>().Length, Is.EqualTo(1), "Sin duplicados.");
        Assert.That(typeof(CameraFollow2D).GetField("bounds", Private).GetValue(follow), Is.SameAs(limits));
        Assert.That(typeof(CameraFollow2D).GetField("target", Private).GetValue(follow), Is.SameAs(player.transform));
    }

    [Test]
    public void RerunningMapIntegration_KeepsHandPaintedTilesAndLimits()
    {
        var ground = RootNamed("Mapa").transform.Find("Suelo").GetComponent<UnityEngine.Tilemaps.Tilemap>();

        Assert.That(ground.GetTile(MovedPlacementTestScene.RepaintedCell).name, Is.EqualTo("Roca"),
            "Un Tilemap con tiles no se vuelve a pintar.");
        Assert.That(RootNamed("Límites del mapa").GetComponent<MapBounds2D>().Area.size,
            Is.EqualTo(MovedPlacementTestScene.ResizedLimits), "Los límites solo se ajustan al crear el mapa.");
        Assert.That(sample.GetRootGameObjects().Count(go => go.name == "Mapa"), Is.EqualTo(1));
    }

    [Test]
    public void RerunningIntegration_KeepsWiringAndChildrenOnTheirParent()
    {
        var place = RootNamed("Lugar del duelo").transform;
        var entrance = RootNamed("Entrada a la tienda").transform;

        // Los hijos sin posicion propia siguen en el origen de su padre.
        Assert.That(place.Find("Marca del rival").localPosition, Is.EqualTo(Vector3.zero));
        Assert.That(entrance.Find("Marca de la tienda").localPosition, Is.EqualTo(Vector3.zero));
        foreach (var point in All<RivalInteractionPoint>())
            Assert.That(point.transform.localPosition, Is.EqualTo(Vector3.zero));

        var prompt = All<InteractionPromptUI>().Single();
        var points = (InteractionPoint[])typeof(InteractionPromptUI).GetField("points", Private).GetValue(prompt);
        Assert.That(points.Length, Is.EqualTo(4), "Tres retos y la Tienda, sin duplicados.");
        Assert.That(points.Last(), Is.SameAs(entrance.GetComponent<ShopEntrancePoint>()));
        Assert.That(All<SceneNavigator>().Length, Is.EqualTo(1));
    }

    private GameObject RootNamed(string name) => sample.GetRootGameObjects().Single(go => go.name == name);
}
#endif
