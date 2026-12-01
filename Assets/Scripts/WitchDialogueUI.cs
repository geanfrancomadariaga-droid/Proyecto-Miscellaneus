using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Muestra el dialogo de la bruja linea a linea con efecto maquina de escribir.
/// Va en la zona de toque transparente que cubre la pantalla: un toque completa la linea
/// y el siguiente pasa a la otra. Los botones de navegacion estan por encima de esa zona,
/// asi que sus toques no llegan aqui. Las lineas salen de WitchDialogue.LinesForVisit;
/// este componente solo recuerda en la partida que la etapa ya se vio.
/// </summary>
[DisallowMultipleComponent]
public sealed class WitchDialogueUI : MonoBehaviour, IPointerClickHandler
{
    // Etiquetas de rich text: el resto del texto se escribe transparente para que las
    // palabras no salten de linea mientras aparecen.
    private const string HiddenOpen = "<color=#00000000>";
    private const string HiddenClose = "</color>";

    [SerializeField] private Text dialogueText;
    [Tooltip("Indicador pequeno (\">>\") que parpadea cuando se puede pasar a la siguiente linea.")]
    [SerializeField] private Text advanceIndicator;
    [SerializeField, Min(0f)] private float charactersPerSecond = 40f;
    [SerializeField, Min(.05f)] private float blinkInterval = .4f;
    [Tooltip("Opcional: AudioSource con un sonido corto que suena al aparecer las letras. Vacio = sin sonido.")]
    [SerializeField] private AudioSource letterSound;

    private readonly TypewriterReveal reveal = new TypewriterReveal(0f);
    private string[] lines;
    private int index;
    private float blinkTime;

    public int CurrentIndex => index;
    public int LineCount => lines != null ? lines.Length : 0;
    public bool LineComplete => reveal.IsComplete;
    /// <summary>True si toca mostrar el indicador: linea completa y quedan mas lineas.</summary>
    public bool CanAdvance => lines != null && reveal.IsComplete && index < lines.Length - 1;

    private void OnEnable()
    {
        if (dialogueText == null || advanceIndicator == null)
        {
            Debug.LogError("WitchDialogueUI: asigna Dialogue Text y Advance Indicator en el Inspector. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        // Sin rich text se verian las etiquetas <color> en pantalla.
        dialogueText.supportRichText = true;

        GameSessionData session = GameSession.Current;
        lines = WitchDialogue.LinesForVisit(session);
        // La primera vez en la etapa se dice todo; en las visitas siguientes, solo la pista.
        if (session != null)
            session.MarkWitchStageSeen(WitchDialogue.StageOf(session.Progression));

        index = 0;
        BeginLine();
    }

    private void Update()
    {
        // Tiempo no escalado: el dialogo avanza aunque el juego este pausado (timeScale 0).
        Advance(Time.unscaledDeltaTime);
    }

    /// <summary>Avanza el efecto y el parpadeo. Lo llama Update; las pruebas lo llaman directamente.</summary>
    public void Advance(float seconds)
    {
        if (lines == null)
            return;
        bool wasComplete = reveal.IsComplete;
        int start = reveal.VisibleCount;
        int added = reveal.Advance(seconds);
        if (added > 0 && HasLetter(reveal.Text, start, added))
            PlayLetterSound();
        // El parpadeo empieza visible justo cuando la linea se completa.
        blinkTime = wasComplete ? blinkTime + seconds : 0f;
        Render();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Raton: solo el boton izquierdo. Un toque en pantalla llega como boton izquierdo.
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;
        Tap();
    }

    /// <summary>Primer toque: completa la linea. Segundo: pasa a la siguiente. En la ultima, nada.</summary>
    public void Tap()
    {
        if (!isActiveAndEnabled || lines == null)
            return;

        if (!reveal.IsComplete)
        {
            reveal.Complete();
            blinkTime = 0f;
            Render();
            return;
        }

        if (index < lines.Length - 1)
        {
            index++;
            BeginLine();
        }
    }

    private void BeginLine()
    {
        reveal.CharactersPerSecond = charactersPerSecond;
        reveal.Begin(lines[index]);
        blinkTime = 0f;
        Render();
    }

    private void Render()
    {
        string text = reveal.Text;
        int visible = reveal.VisibleCount;
        dialogueText.text = visible >= text.Length
            ? text
            : text.Substring(0, visible) + HiddenOpen + text.Substring(visible) + HiddenClose;

        bool show = CanAdvance;
        advanceIndicator.gameObject.SetActive(show);
        // Parpadeo: visible la primera mitad de cada ciclo.
        advanceIndicator.enabled = show && blinkTime % (2f * blinkInterval) < blinkInterval;
    }

    private static bool HasLetter(string text, int start, int count)
    {
        for (int i = start; i < start + count; i++)
            if (!char.IsWhiteSpace(text[i]))
                return true;
        return false;
    }

    private void PlayLetterSound()
    {
        if (letterSound != null && letterSound.clip != null)
            letterSound.PlayOneShot(letterSound.clip);
    }
}
