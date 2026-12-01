using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Entrada a la Tienda, en este orden:
/// 1. Escenario nitido solo (sharpHold segundos); el primer plano no se ve.
/// 2. Fundido a la version difuminada + capa oscura (fadeDuration).
/// 3. El primer plano (bruja, globo y botones) aparece de alfa 0 a 1 (revealDuration).
/// Al terminar, los botones ya se pueden pulsar y el dialogo empieza a escribir
/// (WitchDialogueUI mira IsFinished). Se repite en cada visita porque la escena se carga de nuevo.
/// El difuminado viene ya hecho en la imagen: no se calcula en tiempo real.
/// </summary>
[DisallowMultipleComponent]
public sealed class ShopIntro : MonoBehaviour
{
    public enum Phase { Sharp, Fade, Reveal, Finished }

    [SerializeField] private Image blurred;
    [SerializeField] private Image shade;
    [Tooltip("CanvasGroup con la bruja, el globo y los botones.")]
    [SerializeField] private CanvasGroup foreground;
    [SerializeField, Min(0f)] private float sharpHold = 1f;
    [SerializeField, Min(0f)] private float fadeDuration = .6f;
    [SerializeField, Min(0f)] private float revealDuration = .3f;
    [SerializeField, Range(0f, 1f)] private float shadeAlpha = .55f;
    [Tooltip("Paso de tiempo maximo por frame: un frame lento (por ejemplo, el de carga) no se come la animacion.")]
    [SerializeField, Min(.001f)] private float maxStep = 1f / 30f;

    private float elapsed;

    private float FadeStart => sharpHold;
    private float RevealStart => sharpHold + fadeDuration;
    private float TotalDuration => sharpHold + fadeDuration + revealDuration;

    public bool IsFinished => elapsed >= TotalDuration;

    public Phase CurrentPhase
    {
        get
        {
            if (IsFinished) return Phase.Finished;
            if (elapsed >= RevealStart) return Phase.Reveal;
            if (elapsed >= FadeStart) return Phase.Fade;
            return Phase.Sharp;
        }
    }

    /// <summary>De 0 (nitido) a 1 (difuminado y oscurecido).</summary>
    public float FadeProgress => Progress(FadeStart, fadeDuration);

    /// <summary>De 0 (primer plano invisible) a 1 (visible).</summary>
    public float RevealProgress => Progress(RevealStart, revealDuration);

    private void OnEnable()
    {
        if (blurred == null || shade == null || foreground == null)
        {
            Debug.LogError("ShopIntro: asigna Blurred, Shade y Foreground en el Inspector. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        elapsed = 0f;
        Apply();
    }

    private void Update()
    {
        // Tiempo no escalado: la entrada no depende de Time.timeScale.
        Advance(Time.unscaledDeltaTime);
    }

    /// <summary>
    /// Avanza la entrada como mucho maxStep segundos. Lo llama Update; las pruebas lo llaman directamente.
    /// </summary>
    public void Advance(float seconds)
    {
        if (IsFinished)
            return;
        elapsed += Mathf.Clamp(seconds, 0f, maxStep);
        Apply();
    }

    /// <summary>Salta al estado final (lo usa el toque durante la entrada).</summary>
    public void Skip()
    {
        elapsed = TotalDuration;
        Apply();
    }

    private float Progress(float start, float duration)
    {
        if (duration <= 0f)
            return elapsed >= start ? 1f : 0f;
        return Mathf.Clamp01((elapsed - start) / duration);
    }

    private void Apply()
    {
        float fade = FadeProgress;
        SetAlpha(blurred, fade);
        SetAlpha(shade, fade * shadeAlpha);

        foreground.alpha = RevealProgress;
        // Los botones no se pueden pulsar hasta que el primer plano termina de aparecer.
        bool ready = IsFinished;
        foreground.interactable = ready;
        foreground.blocksRaycasts = ready;
    }

    private static void SetAlpha(Image image, float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}
