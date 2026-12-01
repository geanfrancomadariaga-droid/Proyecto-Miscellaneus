using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Al entrar en la Tienda el fondo se ve nitido y, en unos 0,6 s, se funde con su version
/// difuminada y una capa oscura, para que el globo de dialogo se lea mejor.
/// El difuminado viene ya hecho en la imagen: no se calcula en tiempo real.
/// </summary>
[DisallowMultipleComponent]
public sealed class ShopBackdropFade : MonoBehaviour
{
    [SerializeField] private Image blurred;
    [SerializeField] private Image shade;
    [SerializeField, Min(0f)] private float duration = .6f;
    [SerializeField, Range(0f, 1f)] private float shadeAlpha = .55f;

    private float elapsed;

    /// <summary>De 0 (todo nitido) a 1 (todo difuminado y oscurecido).</summary>
    public float Progress => duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);

    private void OnEnable()
    {
        if (blurred == null || shade == null)
        {
            Debug.LogError("ShopBackdropFade: asigna Blurred y Shade en el Inspector. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        elapsed = 0f;
        Apply();
    }

    private void Update()
    {
        // Tiempo no escalado: el fundido no depende de Time.timeScale.
        Advance(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza el fundido. Lo llama Update; las pruebas lo llaman directamente.</summary>
    public void Advance(float seconds)
    {
        if (Progress >= 1f)
            return;
        elapsed += Mathf.Max(0f, seconds);
        Apply();
    }

    private void Apply()
    {
        float t = Progress;
        SetAlpha(blurred, t);
        SetAlpha(shade, t * shadeAlpha);
    }

    private static void SetAlpha(Image image, float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}
