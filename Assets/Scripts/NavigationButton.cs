using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boton que viaja a otra escena a traves del SceneNavigator de su escena.
/// Las reglas siguen en NavigationRule; este componente solo pide el viaje y avisa si se rechaza.
/// </summary>
[RequireComponent(typeof(Button)), DisallowMultipleComponent]
public sealed class NavigationButton : MonoBehaviour
{
    [SerializeField] private SceneNavigator navigator;
    [SerializeField] private GameScene destination;

    private Button subscribedButton;

    public GameScene Destination => destination;

    private void OnEnable()
    {
        if (navigator == null)
        {
            Debug.LogError("NavigationButton: asigna Navigator en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedButton = GetComponent<Button>();
        subscribedButton.onClick.AddListener(Go);
    }

    private void OnDisable()
    {
        if (subscribedButton != null)
            subscribedButton.onClick.RemoveListener(Go);
        subscribedButton = null;
    }

    private void Go()
    {
        if (!isActiveAndEnabled)
            return;

        NavigationResult result = navigator.TryGo(destination);
        // CargaEnCurso es solo un doble clic; EscenaNoDisponible ya lo informa SceneNavigator.
        if (result.Allowed || result.Rejection == NavigationRejection.CargaEnCurso ||
            result.Rejection == NavigationRejection.EscenaNoDisponible)
            return;

        string hint = result.Rejection == NavigationRejection.SinPartida
            ? " Abre MainMenu y pulsa JUGAR para empezar una partida." : "";
        Debug.LogWarning($"NavigationButton: no se puede ir a {destination} ({result.Rejection}).{hint}", this);
    }
}
