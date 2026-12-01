using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Muestra el dialogo de la bruja linea a linea. SIGUIENTE avanza y OMITIR salta a la
/// pista final. En la ultima linea se ocultan los dos botones. Las lineas salen de
/// WitchDialogue.LinesFor; este componente no decide nada del progreso.
/// </summary>
[DisallowMultipleComponent]
public sealed class WitchDialogueUI : MonoBehaviour
{
    [SerializeField] private Text dialogueText;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button skipButton;

    private Button subscribedNext, subscribedSkip;
    private string[] lines;
    private int index;

    public int CurrentIndex => index;
    public int LineCount => lines != null ? lines.Length : 0;

    private void OnEnable()
    {
        if (dialogueText == null || nextButton == null || skipButton == null)
        {
            Debug.LogError("WitchDialogueUI: asigna Dialogue Text, Next Button y Skip Button " +
                "en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        // Cada vez que se entra en la Tienda se vuelve a empezar el dialogo de la etapa.
        lines = WitchDialogue.LinesFor(GameSession.Current);
        index = 0;
        subscribedNext = nextButton;
        subscribedSkip = skipButton;
        subscribedNext.onClick.AddListener(Next);
        subscribedSkip.onClick.AddListener(Skip);
        Show();
    }

    private void Next()
    {
        if (!isActiveAndEnabled || index >= lines.Length - 1)
            return;
        index++;
        Show();
    }

    private void Skip()
    {
        if (!isActiveAndEnabled)
            return;
        index = lines.Length - 1;
        Show();
    }

    private void Show()
    {
        dialogueText.text = lines[index];
        bool more = index < lines.Length - 1;
        nextButton.gameObject.SetActive(more);
        skipButton.gameObject.SetActive(more);
    }

    private void OnDisable()
    {
        // Retirar de los botones originales aunque cambien los campos del Inspector.
        if (subscribedNext != null) subscribedNext.onClick.RemoveListener(Next);
        if (subscribedSkip != null) subscribedSkip.onClick.RemoveListener(Skip);
        subscribedNext = null;
        subscribedSkip = null;
    }
}
