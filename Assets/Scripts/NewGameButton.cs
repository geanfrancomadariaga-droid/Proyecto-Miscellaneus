using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boton JUGAR: empieza una partida nueva y carga el Bosque mediante SceneNavigator.
/// La sesion solo se crea si el viaje es posible (lo garantiza TryStartNewGame).
/// </summary>
[RequireComponent(typeof(Button)), DisallowMultipleComponent]
public sealed class NewGameButton : MonoBehaviour
{
    [SerializeField] private SceneNavigator navigator;

    private Button subscribedButton;

    private void OnEnable()
    {
        if (navigator == null)
        {
            Debug.LogError("NewGameButton: asigna Navigator en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedButton = GetComponent<Button>();
        subscribedButton.onClick.AddListener(StartGame);
    }

    private void OnDisable()
    {
        if (subscribedButton != null)
            subscribedButton.onClick.RemoveListener(StartGame);
        subscribedButton = null;
    }

    private void StartGame()
    {
        if (!isActiveAndEnabled)
            return;

        NavigationResult result = navigator.TryStartNewGame();
        // CargaEnCurso es solo un doble clic; EscenaNoDisponible ya lo informa SceneNavigator.
        if (result.Allowed || result.Rejection == NavigationRejection.CargaEnCurso ||
            result.Rejection == NavigationRejection.EscenaNoDisponible)
            return;

        Debug.LogWarning($"NewGameButton: no se puede empezar una partida ({result.Rejection}). " +
            "Solo se puede desde MainMenu.", this);
    }
}
