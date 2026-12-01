using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Se crea el objeto desactivado para asignar el clip antes de Awake, como en la escena.
public class MusicPlayerTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private AudioClip clip;

    [SetUp]
    public void SetUp()
    {
        DestroyAllPlayers();
        clip = AudioClip.Create("MusicaDePrueba", 44100 * 2, 1, 44100, false);
    }

    [TearDown]
    public void TearDown()
    {
        DestroyAllPlayers();
        Object.DestroyImmediate(clip);
    }

    private static void DestroyAllPlayers()
    {
        foreach (var player in Object.FindObjectsByType<MusicPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(player.gameObject);
    }

    private MusicPlayer NewPlayer(AudioClip music, string name = "Música")
    {
        var go = new GameObject(name, typeof(AudioSource));
        go.SetActive(false);
        var player = go.AddComponent<MusicPlayer>();
        typeof(MusicPlayer).GetField("music", Private).SetValue(player, music);
        go.SetActive(true);
        return player;
    }

    [Test]
    public void Awake_ConfiguresLooping2DSource_AndPlays()
    {
        var player = NewPlayer(clip);
        AudioSource source = player.GetComponent<AudioSource>();

        Assert.That(MusicPlayer.Instance, Is.SameAs(player));
        Assert.That(player.Started, Is.True, "Llamo a Play.");
        Assert.That(source.clip, Is.SameAs(clip));
        Assert.That(source.loop, Is.True);
        Assert.That(source.spatialBlend, Is.Zero, "Sonido 2D.");
        Assert.That(source.volume, Is.EqualTo(.5f));
        Assert.That(source.playOnAwake, Is.False);
        Assert.That(source.ignoreListenerPause, Is.True);
    }

    [Test]
    public void Awake_MovesToDontDestroyOnLoad()
    {
        var player = NewPlayer(clip);

        Assert.That(player.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
    }

    [Test]
    public void ChildObject_IsMovedToRoot()
    {
        var parent = new GameObject("Padre");
        var go = new GameObject("Música", typeof(AudioSource));
        go.SetActive(false);
        go.transform.SetParent(parent.transform);
        var player = go.AddComponent<MusicPlayer>();
        typeof(MusicPlayer).GetField("music", Private).SetValue(player, clip);

        go.SetActive(true);

        Assert.That(go.transform.parent, Is.Null);
        Object.DestroyImmediate(parent);
    }

    [UnityTest]
    public IEnumerator SecondPlayer_IsDestroyed_FirstKeepsPlayingWithoutRestart()
    {
        var first = NewPlayer(clip);
        AudioSource source = first.GetComponent<AudioSource>();
        source.time = .5f;

        var second = NewPlayer(clip, "Música (otra)");
        yield return null; // Destroy se completa al final del frame

        Assert.That(second == null, Is.True, "El duplicado desaparece.");
        Assert.That(MusicPlayer.Instance, Is.SameAs(first));
        Assert.That(source.clip, Is.SameAs(clip));
        Assert.That(source.time, Is.GreaterThanOrEqualTo(.5f), "No vuelve al principio.");
        Assert.That(Object.FindObjectsByType<MusicPlayer>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator SurvivesSceneLoad()
    {
        // El objeto nace en una escena que despues se descarga, como MainMenu al ir al Bosque.
        Scene previous = SceneManager.GetActiveScene();
        var scene = SceneManager.CreateScene("EscenaNuevaMusica");
        SceneManager.SetActiveScene(scene);
        var player = NewPlayer(clip);
        SceneManager.SetActiveScene(previous);

        yield return SceneManager.UnloadSceneAsync(scene);

        Assert.That(player != null, Is.True);
        Assert.That(MusicPlayer.Instance, Is.SameAs(player));
    }

    [Test]
    public void Destroying_ReleasesInstance_SoANewOneCanPlay()
    {
        var first = NewPlayer(clip);
        Object.DestroyImmediate(first.gameObject);
        Assert.That(MusicPlayer.Instance == null, Is.True);

        var second = NewPlayer(clip);

        Assert.That(MusicPlayer.Instance, Is.SameAs(second));
        Assert.That(second.Started, Is.True);
    }

    [Test]
    public void MissingClip_ReportsErrorAndDisables()
    {
        LogAssert.Expect(LogType.Error, "MusicPlayer: asigna Music en el Inspector. El componente se desactivara.");

        var player = NewPlayer(null);

        Assert.That(player.enabled, Is.False);
        Assert.That(player.Started, Is.False);
        Assert.That(MusicPlayer.Instance == null, Is.True);
    }

    [Test]
    public void ResetOnLoad_ClearsInstanceAndUsesSubsystemRegistration()
    {
        NewPlayer(clip);
        MethodInfo method = typeof(MusicPlayer).GetMethod("ResetOnLoad", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);
        var attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
        Assert.That(attribute, Is.Not.Null);
        Assert.That(attribute.loadType, Is.EqualTo(RuntimeInitializeLoadType.SubsystemRegistration));

        method.Invoke(null, null);

        Assert.That(MusicPlayer.Instance == null, Is.True);
    }
}
