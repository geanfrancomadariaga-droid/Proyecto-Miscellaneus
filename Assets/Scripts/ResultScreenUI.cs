using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pantalla de la escena Resultado. Solo lee la partida: la fase que guardo
/// DuelSequenceController decide si se muestra DERROTA o VICTORIA. No cambia ninguna regla.
/// </summary>
[DisallowMultipleComponent]
public sealed class ResultScreenUI : MonoBehaviour
{
    [SerializeField] private Text titleText;
    [SerializeField] private Text detailText;

    private void OnEnable()
    {
        if (titleText == null || detailText == null)
        {
            Debug.LogError("ResultScreenUI: asigna Title Text y Detail Text en el Inspector. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        GameSessionData session = GameSession.Current;
        if (!IsFinished(session))
            Debug.LogWarning("ResultScreenUI: no hay una partida terminada; se muestra un resultado neutro.", this);

        MessageFor(session, out string title, out string detail);
        titleText.text = title;
        detailText.text = detail;
    }

    /// <summary>La partida termino en derrota o en victoria final.</summary>
    public static bool IsFinished(GameSessionData session) =>
        session != null && (session.Phase == DuelPhase.Defeated || session.Phase == DuelPhase.Completed);

    /// <summary>Textos de la pantalla segun la partida. Funcion pura: no lee ni escribe nada mas.</summary>
    public static void MessageFor(GameSessionData session, out string title, out string detail)
    {
        if (session != null && session.Phase == DuelPhase.Defeated)
        {
            title = "DERROTA";
            detail = $"Has caído en el duelo {session.CurrentDuel}.";
        }
        else if (session != null && session.Phase == DuelPhase.Completed)
        {
            title = "VICTORIA";
            detail = "Has ganado los tres duelos.";
        }
        else
        {
            title = "RESULTADO";
            detail = "No hay una partida terminada.";
        }
    }
}
