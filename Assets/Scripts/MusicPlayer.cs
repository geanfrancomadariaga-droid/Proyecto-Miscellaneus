using UnityEngine;

/// <summary>
/// Musica de fondo en bucle que empieza en MainMenu y sigue sonando, sin cortarse ni
/// reiniciarse, al cambiar de escena. Usa DontDestroyOnLoad: la regla "sin DontDestroyOnLoad"
/// del proyecto es para el estado de la partida (GameSession); esto es solo presentacion
/// y no guarda datos de la partida. Para quitar la musica basta con borrar el objeto
/// "Música" de MainMenu.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class MusicPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField, Range(0f, 1f)] private float volume = .5f;

    // La musica que ya suena. Si al volver a MainMenu aparece otra, la nueva se destruye.
    private static MusicPlayer instance;

    private AudioSource source;

    public static MusicPlayer Instance => instance;
    /// <summary>True si este componente es el que suena (llamo a Play).</summary>
    public bool Started { get; private set; }
    public AudioSource Source => source;

    // El Domain Reload esta desactivado: los campos static sobreviven entre Play y Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLoad()
    {
        instance = null;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            // Ya hay musica sonando: este duplicado no hace nada y desaparece.
            Destroy(gameObject);
            return;
        }

        source = GetComponent<AudioSource>();
        if (music == null)
        {
            Debug.LogError("MusicPlayer: asigna Music en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        instance = this;
        // DontDestroyOnLoad solo funciona con objetos raiz.
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        source.clip = music;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        // El audio no depende de Time.timeScale; esto ademas ignora AudioListener.pause.
        source.ignoreListenerPause = true;
        source.volume = volume;
        source.Play();
        Started = true;
    }

    private void OnValidate()
    {
        // Permite ajustar el volumen desde el Inspector mientras suena.
        if (source != null)
            source.volume = volume;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
