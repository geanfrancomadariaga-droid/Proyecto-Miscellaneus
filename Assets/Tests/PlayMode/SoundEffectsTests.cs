using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Cuenta las peticiones de sonido mientras existe (usar con using).</summary>
public sealed class SoundCounter : IDisposable
{
    private readonly Dictionary<SoundEffect, int> counts = new Dictionary<SoundEffect, int>();

    public SoundCounter() => SoundEffects.Requested += OnRequested;

    public int this[SoundEffect effect] => counts.TryGetValue(effect, out int n) ? n : 0;

    private void OnRequested(SoundEffect effect) => counts[effect] = this[effect] + 1;

    public void Dispose() => SoundEffects.Requested -= OnRequested;
}

[Category("Unit")]
public class AudioSilenceTrimTests
{
    [Test]
    public void SkipsLeadingAndTrailingSilence()
    {
        float[] samples = { 0f, .0005f, 0f, .3f, -.2f, .1f, 0f, 0f };

        Assert.That(AudioSilenceTrim.AudibleRange(samples, 1, .002f), Is.EqualTo((3, 5)));
    }

    [Test]
    public void Stereo_AnyChannelCounts()
    {
        // Frames: (0,0) (0,.5) (.4,0) (0,0)
        float[] samples = { 0f, 0f, 0f, .5f, .4f, 0f, 0f, 0f };

        Assert.That(AudioSilenceTrim.AudibleRange(samples, 2, .01f), Is.EqualTo((1, 2)));
    }

    [Test]
    public void AllSilence_KeepsWholeClip()
    {
        Assert.That(AudioSilenceTrim.AudibleRange(new float[6], 1, .01f), Is.EqualTo((0, 5)));
    }
}

public class SoundEffectsTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<Object> created = new List<Object>();

    [SetUp]
    public void SetUp() => DestroyAll();

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        DestroyAll();
        foreach (var item in created)
            if (item != null) Object.DestroyImmediate(item);
        created.Clear();
    }

    private static void DestroyAll()
    {
        foreach (var sounds in Object.FindObjectsByType<SoundEffects>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(sounds.gameObject);
    }

    private SoundEffects NewSounds(params SoundEffect[] withClips)
    {
        var go = new GameObject("Sonidos");
        go.SetActive(false);
        var sounds = go.AddComponent<SoundEffects>();
        var entries = new List<SoundEffects.Entry>();
        foreach (var effect in withClips)
        {
            var clip = AudioClip.Create(effect.ToString(), 4410, 1, 44100, false);
            created.Add(clip);
            entries.Add(new SoundEffects.Entry { effect = effect, clip = clip, volume = .8f });
        }
        typeof(SoundEffects).GetField("sounds", Private).SetValue(sounds, entries.ToArray());
        go.SetActive(true);
        return sounds;
    }

    private static void Tick(SoundEffects sounds) =>
        typeof(SoundEffects).GetMethod("Update", Private).Invoke(sounds, null);

    [Test]
    public void WithoutSoundObject_EverythingIsSilent_NoErrors()
    {
        var owner = new object();
        using (var counter = new SoundCounter())
        {
            SoundEffects.Play(SoundEffect.ObtenerObjeto);
            SoundEffects.StartLoop(owner, SoundEffect.Caminata);
            Assert.That(SoundEffects.IsLoopRequested(owner), Is.True);
            SoundEffects.StopLoop(owner);

            Assert.That(counter[SoundEffect.ObtenerObjeto], Is.EqualTo(1));
            Assert.That(counter[SoundEffect.Caminata], Is.EqualTo(1));
        }
        Assert.That(SoundEffects.IsLoopRequested(owner), Is.False);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void StartLoop_Repeated_DoesNotRestartOrCountAgain()
    {
        var owner = new object();
        using (var counter = new SoundCounter())
        {
            for (int i = 0; i < 5; i++)
                SoundEffects.StartLoop(owner, SoundEffect.Caminata);

            Assert.That(counter[SoundEffect.Caminata], Is.EqualTo(1));
        }
        SoundEffects.StopLoop(owner);
    }

    [Test]
    public void Loop_UsesItsOwnSource_AndStops()
    {
        var sounds = NewSounds(SoundEffect.Caminata);
        int before = sounds.GetComponents<AudioSource>().Length;
        var owner = new object();

        SoundEffects.StartLoop(owner, SoundEffect.Caminata, .5f);
        var sources = sounds.GetComponents<AudioSource>();
        Assert.That(sources.Length, Is.EqualTo(before + 1), "Un AudioSource por bucle.");
        AudioSource loop = sources[sources.Length - 1];
        Assert.That(loop.loop, Is.True);
        Assert.That(loop.spatialBlend, Is.Zero, "2D.");
        Assert.That(loop.volume, Is.EqualTo(.4f).Within(.001f), "Volumen del sonido x 0,5.");

        SoundEffects.StopLoop(owner);
        Assert.That(SoundEffects.IsLoopRequested(owner), Is.False);
    }

    [Test]
    public void Pause_SilencesGameLoops_ButNotTheWitch()
    {
        var sounds = NewSounds(SoundEffect.Caminata, SoundEffect.DialogoBruja);
        object walker = new object(), witch = new object();
        SoundEffects.StartLoop(walker, SoundEffect.Caminata);
        SoundEffects.StartLoop(witch, SoundEffect.DialogoBruja, 1f, pausesWithGame: false);

        Time.timeScale = 0f;
        Tick(sounds);
        Assert.That(sounds.IsLoopPaused(walker), Is.True);
        Assert.That(sounds.IsLoopPaused(witch), Is.False);

        Time.timeScale = 1f;
        Tick(sounds);
        Assert.That(sounds.IsLoopPaused(walker), Is.False);
        SoundEffects.StopLoop(walker);
        SoundEffects.StopLoop(witch);
    }

    [Test]
    public void MissingClip_IsSilent_NoErrors()
    {
        NewSounds(); // sin ningun clip
        var owner = new object();

        SoundEffects.Play(SoundEffect.LanzarPocion);
        SoundEffects.StartLoop(owner, SoundEffect.Caminata);
        SoundEffects.StopLoop(owner);

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void DestroyedOwner_LoopIsRemoved()
    {
        var sounds = NewSounds(SoundEffect.Caminata);
        var owner = new GameObject("Dueno");
        SoundEffects.StartLoop(owner, SoundEffect.Caminata);

        Object.DestroyImmediate(owner);
        Tick(sounds);

        Assert.That(SoundEffects.IsLoopRequested(owner), Is.False);
    }

    [UnityTest]
    public System.Collections.IEnumerator SecondSoundObject_IsDestroyed()
    {
        var first = NewSounds();
        var second = NewSounds();
        yield return null;

        Assert.That(second == null, Is.True);
        Assert.That(SoundEffects.Instance, Is.SameAs(first));
        Assert.That(first.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
    }

    [Test]
    public void Buttons_GetSelectionSound_ExceptMeleeAndVial()
    {
        var sounds = NewSounds();
        var scene = SceneManager.CreateScene("BotonesSonido");
        var previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        try
        {
            Button menu = NewButton("Menú");
            Button melee = NewButton("MeleeButtonX");
            var playerObject = new GameObject("Player");
            playerObject.SetActive(false);
            playerObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            playerObject.AddComponent<PlayerController>().enabled = false;
            var attack = playerObject.AddComponent<PlayerMeleeAttack>();
            typeof(PlayerMeleeAttack).GetField("attackButton", Private).SetValue(attack, melee);

            sounds.HookButtonsIn(scene);
            sounds.HookButtonsIn(scene); // dos veces: no se duplica

            using (var counter = new SoundCounter())
            {
                menu.onClick.Invoke();
                melee.onClick.Invoke();
                Assert.That(counter[SoundEffect.SeleccionBoton], Is.EqualTo(1));
            }
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            SceneManager.UnloadSceneAsync(scene);
        }
    }

    private static Button NewButton(string name) =>
        new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();

    [Test]
    public void ResetOnLoad_UsesSubsystemRegistration()
    {
        var method = typeof(SoundEffects).GetMethod("ResetOnLoad", BindingFlags.Static | BindingFlags.NonPublic);
        var attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();

        Assert.That(attribute.loadType, Is.EqualTo(RuntimeInitializeLoadType.SubsystemRegistration));
    }

    [Test]
    public void ImpactFor_EachElement()
    {
        Assert.That(SoundEffects.ImpactFor(PotionEffect.Fuego), Is.EqualTo(SoundEffect.ImpactoFuego));
        Assert.That(SoundEffects.ImpactFor(PotionEffect.Escarcha), Is.EqualTo(SoundEffect.ImpactoEscarcha));
        Assert.That(SoundEffects.ImpactFor(PotionEffect.Savia), Is.EqualTo(SoundEffect.ImpactoSavia));
    }
}

// Pasos del jugador: se prueba la decision directamente (sin dispositivo de entrada).
public class PlayerWalkingSoundTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject playerObject;
    private PlayerController controller;

    [SetUp]
    public void SetUp()
    {
        playerObject = new GameObject("Player");
        playerObject.SetActive(false);
        playerObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        controller = playerObject.AddComponent<PlayerController>();
        controller.enabled = false; // sin accion de movimiento asignada
        playerObject.SetActive(true);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        SoundEffects.StopLoop(controller);
        Object.DestroyImmediate(playerObject);
    }

    private void Decide(Vector2 input)
    {
        typeof(PlayerController).GetField("movementInput", Private).SetValue(controller, input);
        typeof(PlayerController).GetMethod("UpdateWalkingSound", Private).Invoke(controller, null);
    }

    [Test]
    public void Moving_LoopsSteps_StoppingStopsThem()
    {
        Decide(Vector2.right);
        Assert.That(SoundEffects.IsLoopRequested(controller), Is.True);
        Assert.That(SoundEffects.LoopVolumeScale(controller), Is.EqualTo(1f));

        Decide(Vector2.zero);
        Assert.That(SoundEffects.IsLoopRequested(controller), Is.False);
    }

    [Test]
    public void Paused_NoSteps()
    {
        Time.timeScale = 0f;

        Decide(Vector2.right);

        Assert.That(SoundEffects.IsLoopRequested(controller), Is.False);
    }
}
