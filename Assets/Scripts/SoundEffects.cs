using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Efectos de sonido (2D). Un solo objeto "Sonidos" en MainMenu, que sigue vivo entre escenas
/// (DontDestroyOnLoad, como MusicPlayer: es presentacion, no estado de la partida).
/// Los demas componentes solo llaman a SoundEffects.Play o StartLoop/StopLoop. Si falta el
/// objeto o un clip (por ejemplo, al dar Play en otra escena o en las pruebas), no suena nada
/// y no hay errores. Usa sus propios AudioSource: nunca corta la musica.
/// </summary>
[DisallowMultipleComponent]
public sealed class SoundEffects : MonoBehaviour
{
    [Serializable]
    public sealed class Entry
    {
        public SoundEffect effect;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [SerializeField] private Entry[] sounds = Array.Empty<Entry>();
    [Tooltip("Por debajo de este nivel se considera silencio al recortar los bucles.")]
    [SerializeField, Range(0f, .1f)] private float silenceThreshold = .002f;

    private sealed class LoopRequest
    {
        public SoundEffect effect;
        public float volumeScale;
        public bool pausesWithGame;
    }

    private sealed class LoopVoice
    {
        public AudioSource source;
        public bool paused;
    }

    private static SoundEffects instance;
    // Bucles pedidos (dueno -> sonido), aunque no haya objeto de sonidos: asi las pruebas los ven.
    private static readonly Dictionary<object, LoopRequest> loops = new Dictionary<object, LoopRequest>();

    private AudioSource oneShots;
    private readonly Dictionary<object, LoopVoice> voices = new Dictionary<object, LoopVoice>();
    private readonly Dictionary<SoundEffect, AudioClip> loopClips = new Dictionary<SoundEffect, AudioClip>();
    private readonly HashSet<int> hookedButtons = new HashSet<int>();
    private readonly List<object> scratch = new List<object>();

    /// <summary>Se avisa en cada peticion de sonido (un efecto suelto o el inicio de un bucle).</summary>
    public static event Action<SoundEffect> Requested;

    public static SoundEffects Instance => instance;
    public static bool IsLoopRequested(object owner) => owner != null && loops.ContainsKey(owner);
    public static float LoopVolumeScale(object owner) =>
        owner != null && loops.TryGetValue(owner, out var request) ? request.volumeScale : 0f;

    // El Domain Reload esta desactivado: los campos static sobreviven entre Play y Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLoad()
    {
        instance = null;
        loops.Clear();
        Requested = null;
    }

    /// <summary>Sonido de impacto de una bomba segun su elemento.</summary>
    public static SoundEffect ImpactFor(PotionEffect element)
    {
        switch (element)
        {
            case PotionEffect.Escarcha: return SoundEffect.ImpactoEscarcha;
            case PotionEffect.Savia: return SoundEffect.ImpactoSavia;
            default: return SoundEffect.ImpactoFuego;
        }
    }

    /// <summary>Reproduce un efecto suelto. Sin objeto de sonidos o sin clip, no hace nada.</summary>
    public static void Play(SoundEffect effect)
    {
        Requested?.Invoke(effect);
        if (instance != null)
            instance.PlayNow(effect);
    }

    /// <summary>
    /// Empieza (o mantiene) un bucle de este dueno. volumeScale multiplica el volumen del sonido;
    /// pausesWithGame lo silencia mientras Time.timeScale sea 0.
    /// </summary>
    public static void StartLoop(object owner, SoundEffect effect, float volumeScale = 1f, bool pausesWithGame = true)
    {
        if (owner == null)
            return;
        if (loops.TryGetValue(owner, out var current) && current.effect == effect &&
            Mathf.Approximately(current.volumeScale, volumeScale) && current.pausesWithGame == pausesWithGame)
            return; // ya suena: no se reinicia
        loops[owner] = new LoopRequest { effect = effect, volumeScale = volumeScale, pausesWithGame = pausesWithGame };
        Requested?.Invoke(effect);
        if (instance != null)
            instance.StartVoice(owner);
    }

    /// <summary>Para el bucle de este dueno (si no sonaba, no hace nada).</summary>
    public static void StopLoop(object owner)
    {
        if (owner == null || !loops.Remove(owner))
            return;
        if (instance != null)
            instance.StopVoice(owner);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        oneShots = gameObject.AddComponent<AudioSource>();
        Configure(oneShots);
        SceneManager.sceneLoaded += OnSceneLoaded;
        HookButtonsIn(gameObject.scene);
        // Bucles pedidos antes de que existiera el objeto.
        foreach (var owner in loops.Keys)
            StartVoice(owner);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => HookButtonsIn(scene);

    /// <summary>
    /// Anade el sonido de seleccion a los botones de la escena (menus y navegacion). Se hace en
    /// tiempo de ejecucion para no editar cada escena. Quedan fuera el ataque cercano, el vial
    /// (tiene su propio sonido al beber) y el apuntado de bombas; el joystick no es un Button.
    /// </summary>
    public void HookButtonsIn(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return;
        var excluded = new HashSet<Button>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var attack in root.GetComponentsInChildren<PlayerMeleeAttack>(true))
                if (attack.AttackButton != null) excluded.Add(attack.AttackButton);
            foreach (var controls in root.GetComponentsInChildren<PotionCombatControls>(true))
                if (controls.UseVialButton != null) excluded.Add(controls.UseVialButton);
        }
        foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (excluded.Contains(button) || button.GetComponent<PotionAimInput>() != null ||
                    !hookedButtons.Add(button.GetInstanceID()))
                    continue;
                button.onClick.AddListener(PlayButtonSound);
            }
    }

    private static void PlayButtonSound() => Play(SoundEffect.SeleccionBoton);

    private void Update()
    {
        // Duenos destruidos sin parar su bucle, y pausa de los bucles que se paran con el juego.
        scratch.Clear();
        foreach (var pair in voices)
        {
            if (pair.Key is UnityEngine.Object unityOwner && unityOwner == null)
            {
                scratch.Add(pair.Key);
                continue;
            }
            if (!loops.TryGetValue(pair.Key, out var request) || !request.pausesWithGame)
                continue;
            bool shouldPause = Time.timeScale <= 0f;
            if (shouldPause == pair.Value.paused)
                continue;
            pair.Value.paused = shouldPause;
            if (shouldPause) pair.Value.source.Pause();
            else pair.Value.source.UnPause();
        }
        foreach (var owner in scratch)
        {
            loops.Remove(owner);
            StopVoice(owner);
        }
    }

    /// <summary>True si el bucle de este dueno esta en pausa por el juego (solo con objeto de sonidos).</summary>
    public bool IsLoopPaused(object owner) => owner != null && voices.TryGetValue(owner, out var voice) && voice.paused;

    private void PlayNow(SoundEffect effect)
    {
        Entry entry = Find(effect);
        if (entry == null || entry.clip == null)
            return;
        oneShots.PlayOneShot(entry.clip, Mathf.Clamp01(entry.volume));
    }

    private void StartVoice(object owner)
    {
        if (!loops.TryGetValue(owner, out var request))
            return;
        Entry entry = Find(request.effect);
        if (!voices.TryGetValue(owner, out var voice))
        {
            var source = gameObject.AddComponent<AudioSource>();
            Configure(source);
            source.loop = true;
            voice = new LoopVoice { source = source };
            voices[owner] = voice;
        }
        AudioClip clip = entry != null ? LoopClip(entry) : null;
        voice.source.volume = entry != null ? Mathf.Clamp01(entry.volume * request.volumeScale) : 0f;
        voice.paused = false;
        if (clip == null)
        {
            voice.source.Stop();
            voice.source.clip = null;
            return;
        }
        if (voice.source.clip != clip || !voice.source.isPlaying)
        {
            voice.source.clip = clip;
            voice.source.Play();
        }
    }

    private void StopVoice(object owner)
    {
        if (!voices.TryGetValue(owner, out var voice))
            return;
        voices.Remove(owner);
        if (voice.source != null)
            Destroy(voice.source);
    }

    // Clip del bucle sin el silencio del principio y del final (se calcula una vez por sonido).
    private AudioClip LoopClip(Entry entry)
    {
        if (entry.clip == null)
            return null;
        if (loopClips.TryGetValue(entry.effect, out var cached) && cached != null)
            return cached;

        AudioClip clip = entry.clip;
        AudioClip result = clip;
        // GetData solo funciona con clips descomprimidos al cargar (Decompress On Load).
        if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.LoadAudioData())
        {
            var samples = new float[clip.samples * clip.channels];
            if (clip.GetData(samples, 0))
            {
                var (first, last) = AudioSilenceTrim.AudibleRange(samples, clip.channels, silenceThreshold);
                int frames = last - first + 1;
                if (frames > 0 && (first > 0 || last < clip.samples - 1))
                {
                    var trimmed = new float[frames * clip.channels];
                    Array.Copy(samples, first * clip.channels, trimmed, 0, trimmed.Length);
                    result = AudioClip.Create(clip.name + " (bucle)", frames, clip.channels, clip.frequency, false);
                    result.SetData(trimmed, 0);
                }
            }
        }
        loopClips[entry.effect] = result;
        return result;
    }

    private Entry Find(SoundEffect effect)
    {
        foreach (var entry in sounds)
            if (entry != null && entry.effect == effect)
                return entry;
        return null;
    }

    private static void Configure(AudioSource source)
    {
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        // Como la musica: el audio no depende de Time.timeScale.
        source.ignoreListenerPause = true;
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;
        instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        foreach (var clip in loopClips.Values)
            if (clip != null && sounds != null && Array.TrueForAll(sounds, e => e == null || e.clip != clip))
                Destroy(clip);
    }
}
