using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DuelFlowUI : MonoBehaviour
{
    [SerializeField] private DuelSequenceController sequence;
    [SerializeField] private PlayerController movement;
    [SerializeField] private PlayerMeleeAttack attack;
    [SerializeField] private GameObject movementControls, combatControls, fieldBar, modal;
    [SerializeField] private RectTransform inventoryRow;
    [SerializeField] private Text fieldText, modalText;
    [Tooltip("Boton II de la cabecera: solo se ve durante el combate.")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button modalAction;
    [Tooltip("Solo se usa con partida: al completar el juego, CONTINUAR lleva a Resultado.")]
    [SerializeField] private SceneNavigator navigator;
    private Health observed;
    // Partida capturada en Awake, igual que DuelSequenceController.
    private GameSessionData session;

    private void Awake()
    {
        // La sesion se lee solo aqui. Si la partida se crea despues, no se detecta.
        session = GameSession.Current;
    }

    private void OnEnable()
    {
        if (sequence == null || movement == null || attack == null || movementControls == null ||
            combatControls == null || fieldBar == null || inventoryRow == null || modal == null ||
            fieldText == null || modalText == null || pauseButton == null || modalAction == null ||
            modalAction.GetComponentInChildren<Text>(true) == null)
        {
            Debug.LogError("DuelFlowUI: faltan referencias. Revisa la integración de tres duelos.", this);
            enabled = false;
            return;
        }
        sequence.Changed += Refresh;
        pauseButton.onClick.AddListener(OnPause);
        modalAction.onClick.AddListener(OnModalAction);
        Refresh();
    }

    private void OnPause()
    {
        if (sequence.Phase == DuelPhase.Combat) sequence.Pause();
    }

    private void OnModalAction()
    {
        switch (sequence.Phase)
        {
            case DuelPhase.Menu: sequence.BeginGame(); break;
            case DuelPhase.Reward: sequence.ContinueToPreparation(); break;
            case DuelPhase.Paused: sequence.Resume(); break;
            case DuelPhase.Completed:
                // Con partida se continua hacia Resultado; sin ella se reinicia como siempre.
                if (session != null) GoToResult();
                else sequence.RestartCompletedGame();
                break;
        }
    }

    private void GoToResult()
    {
        if (navigator == null)
        {
            Debug.LogError("DuelFlowUI: asigna Navigator en el Inspector para ir a Resultado.", this);
            return;
        }

        NavigationResult result = navigator.TryGo(GameScene.Resultado);
        // CargaEnCurso es solo un doble clic; EscenaNoDisponible ya lo informa SceneNavigator.
        if (!result.Allowed && result.Rejection != NavigationRejection.CargaEnCurso &&
            result.Rejection != NavigationRejection.EscenaNoDisponible)
            Debug.LogWarning($"DuelFlowUI: no se puede ir a Resultado ({result.Rejection}).", this);
    }

    private void Refresh()
    {
        var phase = sequence.Phase;
        bool preparing = phase == DuelPhase.Preparation;
        bool battling = phase == DuelPhase.Combat;
        bool onField = battling || preparing;
        movement.enabled = onField;
        attack.enabled = battling;
        movementControls.SetActive(onField);
        combatControls.SetActive(battling);
        fieldBar.SetActive(onField);
        // La pausa solo existe durante el combate; Resume sigue en el modal de pausa.
        pauseButton.gameObject.SetActive(battling);
        inventoryRow.gameObject.SetActive(preparing);
        modal.SetActive(!preparing && !battling && phase != DuelPhase.Defeated);

        if (observed != null) observed.HealthChanged -= UpdateOpponentLabel;
        observed = battling ? sequence.OpponentHealth : null;
        if (observed != null) observed.HealthChanged += UpdateOpponentLabel;

        switch (phase)
        {
            case DuelPhase.Menu:
                SetModal("Proyecto Miscellaneus\nTres duelos con el mago hongo", "INICIAR PARTIDA");
                break;
            case DuelPhase.Preparation:
                // Al recolectar, los contadores dejan visible el punto de Savia al norte.
                inventoryRow.anchorMin = new Vector2(.36f, .03f);
                inventoryRow.anchorMax = new Vector2(.98f, .12f);
                string objective = sequence.CurrentDuel == 1 ? "Elabora una poción." :
                    sequence.CurrentDuel == 2 ? "Elabora una poción de Savia." :
                    "Elabora una fórmula válida con Doble.";
                fieldText.text = $"Duelo {sequence.CurrentDuel}/3 · " +
                    (sequence.CanBeginDuel ? "Todo listo. Reta al rival." : objective + " Recoge ingredientes.");
                break;
            case DuelPhase.Combat:
                if (observed != null) UpdateOpponentLabel(observed.CurrentHealth, observed.MaxHealth);
                break;
            case DuelPhase.Reward:
                SetModal($"Victoria en el duelo {sequence.CurrentDuel}\n" +
                    (sequence.CurrentDuel == 1 ? "Savia desbloqueada" : "Doble desbloqueado"),
                    "CONTINUAR");
                break;
            case DuelPhase.Paused:
                SetModal($"Duelo {sequence.CurrentDuel}/3 en pausa", "REANUDAR");
                break;
            case DuelPhase.Completed:
                SetModal("JUEGO COMPLETADO\nHas ganado los tres duelos.",
                    session != null ? "CONTINUAR" : "NUEVA PARTIDA");
                break;
        }
    }

    private void UpdateOpponentLabel(int current, int maximum) =>
        fieldText.text = $"Duelo {sequence.CurrentDuel}/3 · Rival {current}/{maximum} PV";

    private void SetModal(string message, string action)
    {
        modalText.text = message;
        SetCaption(modalAction, action);
    }

    private static void SetCaption(Button button, string value) =>
        button.GetComponentInChildren<Text>(true).text = value;

    private void OnDisable()
    {
        if (sequence != null) sequence.Changed -= Refresh;
        if (observed != null) observed.HealthChanged -= UpdateOpponentLabel;
        if (pauseButton != null) pauseButton.onClick.RemoveListener(OnPause);
        if (modalAction != null) modalAction.onClick.RemoveListener(OnModalAction);
        observed = null;
    }
}
