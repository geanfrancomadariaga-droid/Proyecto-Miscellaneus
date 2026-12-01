using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Muestra la derrota. Sin partida, el boton reinicia el duelo recargando la escena activa.
/// Con partida, el boton dice CONTINUAR y lleva a la escena Resultado.
/// </summary>
[DisallowMultipleComponent]
public class DefeatScreenUI : MonoBehaviour
{
    [SerializeField] private PlayerDefeatController defeatController;
    [SerializeField] private GameObject defeatPanel;
    [SerializeField] private Button retryButton;
    [Tooltip("Solo se usa con partida: lleva a Resultado. Sin partida puede quedar vacio.")]
    [SerializeField] private SceneNavigator navigator;

    private PlayerDefeatController subscribedController;
    private Button subscribedButton;
    private bool panelShown;
    private bool reloadRequested;
    // Partida capturada en Awake, igual que DuelSequenceController.
    private GameSessionData session;

    protected virtual void Awake()
    {
        // La sesion se lee solo aqui. Si la partida se crea despues, no se detecta.
        session = GameSession.Current;
    }

    protected virtual void OnEnable()
    {
        // Nunca ocultar este objeto ni un ancestro: perderiamos los eventos.
        if (defeatPanel != null && transform.IsChildOf(defeatPanel.transform))
        {
            Debug.LogError("DefeatScreenUI: Defeat Panel no puede ser este objeto ni un ancestro. " +
                "Coloca el componente en el Canvas y el panel como hijo.", this);
            enabled = false;
            return;
        }

        if (defeatPanel != null && (defeatController == null || !defeatController.IsDefeated))
            defeatPanel.SetActive(false);
        panelShown = false;

        if (defeatController == null || defeatPanel == null || retryButton == null)
        {
            Debug.LogError("DefeatScreenUI: asigna Defeat Controller, Defeat Panel y Retry Button " +
                "en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedController = defeatController;
        subscribedButton = retryButton;
        subscribedController.Defeated += ShowDefeat;
        subscribedButton.onClick.AddListener(Retry);
        if (subscribedController.IsDefeated)
            ShowDefeat();
    }

    private void ShowDefeat()
    {
        if (!isActiveAndEnabled || panelShown || defeatPanel == null)
            return;

        panelShown = true;
        // Con partida no se reintenta aqui: se continua hacia Resultado.
        if (session != null)
        {
            Text caption = retryButton.GetComponentInChildren<Text>(true);
            if (caption != null)
                caption.text = "CONTINUAR";
        }
        defeatPanel.SetActive(true);
    }

    private void Retry()
    {
        if (!isActiveAndEnabled || reloadRequested || subscribedController == null ||
            !subscribedController.IsDefeated)
            return;

        if (session != null)
        {
            GoToResult();
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!CanLoadScene(scene.buildIndex))
        {
            Debug.LogError($"DefeatScreenUI: no se puede recargar la escena '{scene.name}' " +
                $"(indice {scene.buildIndex}). Incluyela y habilitala en la Scene List " +
                "del Build Profile activo o en su lista compartida.", this);
            return;
        }

        // LoadScene termina en el siguiente frame: ignorar clics adicionales.
        reloadRequested = true;
        ReloadScene(scene.buildIndex);
    }

    // Con partida, la derrota termina en Resultado. No se recarga: la partida quedaria a medias.
    private void GoToResult()
    {
        if (navigator == null)
        {
            Debug.LogError("DefeatScreenUI: asigna Navigator en el Inspector para ir a Resultado.", this);
            return;
        }

        NavigationResult result = navigator.TryGo(GameScene.Resultado);
        // CargaEnCurso es solo un doble clic; EscenaNoDisponible ya lo informa SceneNavigator.
        if (!result.Allowed && result.Rejection != NavigationRejection.CargaEnCurso &&
            result.Rejection != NavigationRejection.EscenaNoDisponible)
            Debug.LogWarning($"DefeatScreenUI: no se puede ir a Resultado ({result.Rejection}).", this);
    }

    // Solo estas operaciones se sustituyen en pruebas; no recargan el Test Runner.
    protected virtual bool CanLoadScene(int buildIndex) =>
        buildIndex >= 0 && Application.CanStreamedLevelBeLoaded(buildIndex);

    protected virtual void ReloadScene(int buildIndex) =>
        SceneManager.LoadScene(buildIndex, LoadSceneMode.Single);

    protected virtual void OnDisable()
    {
        // Retirar de las fuentes originales aunque cambien los campos del Inspector.
        if (subscribedController != null)
            subscribedController.Defeated -= ShowDefeat;
        if (subscribedButton != null)
            subscribedButton.onClick.RemoveListener(Retry);
        subscribedController = null;
        subscribedButton = null;
    }
}
