using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum DuelPhase { Menu, Preparation, Combat, Reward, Paused, Defeated, Completed }

[DisallowMultipleComponent]
public sealed class DuelSequenceController : MonoBehaviour
{
    [SerializeField] private EnemyVictoryController[] rivals;
    [SerializeField] private PlayerDefeatController defeat;
    [SerializeField] private PotionCraftingController crafting;
    [Tooltip("Puntos de recolección de Savia: se activan juntos al ganar el duelo 1.")]
    [SerializeField] private IngredientPickup[] sapPickups;
    [Tooltip("El lanzador original vive en Player. Los de los duelos 2 y 3 viven en sus rivales.")]
    [SerializeField] private PotionThrowController firstLauncher;

    // Sin partida es un progreso propio; con partida, Awake usa el de GameSession.
    private DuelProgressionGate gate = new DuelProgressionGate();
    private EnemyVictoryController fighting;
    private PlayerDefeatController subscribedDefeat;
    private PotionCraftingController subscribedCrafting;
    private bool ready, notifying, reloadRequested;
    private float previousTimeScale;
    private DuelPhase currentPhase = DuelPhase.Menu;
    private int currentDuel;
    // Partida capturada en Awake; solo se escribe en ella, nunca en otra.
    private GameSessionData session;
    // Solo existe para que las pruebas puedan sustituir la recarga sin descargar el Test Runner.
    private Action<int> reloadScene = buildIndex => SceneManager.LoadScene(buildIndex);

    /// <summary>
    /// Fase del duelo. Toda asignacion pasa por este set, que la copia en la partida:
    /// este controlador es el UNICO escritor de GameSession.Current.Phase en el juego.
    /// </summary>
    public DuelPhase Phase
    {
        get => currentPhase;
        private set
        {
            currentPhase = value;
            WritePhaseToSession();
        }
    }

    /// <summary>
    /// Duelo actual (en Preparation, el que viene). Toda asignacion pasa por este set:
    /// este controlador es el UNICO escritor de GameSession.Current.CurrentDuel en el juego.
    /// </summary>
    public int CurrentDuel
    {
        get => currentDuel;
        private set
        {
            currentDuel = value;
            WriteDuelToSession();
        }
    }
    public bool SapUnlocked => gate.SapUnlocked;
    public bool DoubleUnlocked => gate.DoubleUnlocked;
    public bool CanBeginDuel => Available(DuelPhase.Preparation) && gate.Prepared;
    public Health OpponentHealth => fighting != null ? fighting.GetComponent<Health>() : null;
    public event Action Changed;

    private void Awake()
    {
        // La sesion se lee solo aqui. Si la partida se crea despues, no se detecta.
        session = GameSession.Current;
        if (session == null)
            return;

        // Leer antes de escribir: se asignan los campos, no las propiedades, para no
        // copiar nada en la partida mientras se lee. OnEnable escribe despues.
        gate = session.Progression;
        currentDuel = session.CurrentDuel;
        // Solo se viaja en Preparation; otra fase no deberia llegar aqui.
        if (session.Phase != DuelPhase.Preparation)
            Debug.LogWarning($"DuelSequenceController: la partida trae la fase {session.Phase} " +
                "al cargar; se usa Preparation.", this);
        currentPhase = DuelPhase.Preparation;
    }

    private void OnEnable()
    {
        if (!ValidConfiguration())
        {
            enabled = false;
            return;
        }
        ready = true;
        // La fase inicial no pasa por el set: se copia aqui para que la partida refleje
        // al controlador desde que esta activo (Preparation con partida, Menu sin ella).
        WritePhaseToSession();
        subscribedDefeat = defeat;
        subscribedCrafting = crafting;
        subscribedDefeat.Defeated += OnDefeat;
        subscribedCrafting.Crafted += OnCrafted;
        firstLauncher.enabled = false;
        SetSapActive(SapUnlocked);
        foreach (var rival in rivals)
            if (rival != fighting) rival.gameObject.SetActive(false);
        if (defeat.IsDefeated) OnDefeat();
        else if (fighting != null)
        {
            SetOpponentActive(true);
            fighting.VictoryAchieved += OnVictory;
            OnVictory(); // Recupera una muerte ocurrida mientras estaba deshabilitado.
        }
        Notify();
    }

    private bool ValidConfiguration()
    {
        if (defeat == null || crafting == null || firstLauncher == null ||
            !crafting.IsLinkedTo(this) || !ValidSapPickups())
        {
            Debug.LogError("DuelSequenceController: comprueba derrota, elaboración vinculada, lanzador inicial y puntos de Savia.", this);
            return false;
        }
        if (rivals == null || rivals.Length != 3)
        {
            Debug.LogError("DuelSequenceController: asigna exactamente tres rivales.", this);
            return false;
        }
        for (int i = 0; i < rivals.Length; i++)
        {
            var rival = rivals[i];
            if (rival == null || !rival.enabled || !rival.TryGetComponent<Health>(out _) ||
                Array.IndexOf(rivals, rival) != i || transform.IsChildOf(rival.transform))
            {
                Debug.LogError($"DuelSequenceController: revisa el rival {i + 1}, su Health y las referencias repetidas.", this);
                return false;
            }
        }
        return true;
    }

    // Al menos un punto, sin huecos, y todos de Savia.
    private bool ValidSapPickups()
    {
        if (sapPickups == null || sapPickups.Length == 0)
            return false;
        foreach (var pickup in sapPickups)
            if (pickup == null || pickup.Ingredient != PotionEffect.Savia)
                return false;
        return true;
    }

    private void SetSapActive(bool active)
    {
        foreach (var pickup in sapPickups)
            pickup.gameObject.SetActive(active);
    }

    private bool Available(DuelPhase phase) => ready && isActiveAndEnabled && Phase == phase;
    public bool AllowsCraft(PotionFormula formula) => Available(DuelPhase.Preparation) && gate.Allows(formula);

    public void BeginGame()
    {
        if (!Available(DuelPhase.Menu) || notifying) return;
        CurrentDuel = 1;
        SetPhase(DuelPhase.Preparation);
    }

    public void ContinueToPreparation()
    {
        if (!Available(DuelPhase.Reward) || notifying) return;
        CurrentDuel++;
        SetPhase(DuelPhase.Preparation);
    }

    private void OnCrafted(PotionFormula formula)
    {
        if (Available(DuelPhase.Preparation) && gate.RecordCraft(formula)) Notify();
    }

    public void BeginDuel()
    {
        if (!CanBeginDuel || notifying || subscribedDefeat.IsDefeated) return;
        Phase = DuelPhase.Combat;
        fighting = rivals[CurrentDuel - 1];
        fighting.VictoryAchieved += OnVictory;
        SetOpponentActive(true);
        Notify();
    }

    private void OnVictory()
    {
        if ((!Available(DuelPhase.Combat) && !Available(DuelPhase.Paused)) ||
            fighting == null || !fighting.IsVictorious || !OpponentHealth.IsDead) return;
        RestoreClock();
        RetireOpponent();
        gate.RecordVictory(CurrentDuel);
        SetSapActive(SapUnlocked);
        SetPhase(CurrentDuel == 3 ? DuelPhase.Completed : DuelPhase.Reward);
    }

    private void OnDefeat()
    {
        if (!subscribedDefeat.IsDefeated || Phase == DuelPhase.Defeated || Phase == DuelPhase.Completed) return;
        RestoreClock();
        RetireOpponent(); // También cancela aviso, persecución y lanzador del rival 2 o 3.
        SetPhase(DuelPhase.Defeated);
    }

    private void RetireOpponent()
    {
        if (fighting == null) return;
        fighting.VictoryAchieved -= OnVictory;
        SetOpponentActive(false);
        fighting = null;
    }

    private void SetOpponentActive(bool active)
    {
        if (fighting == rivals[0] && firstLauncher != null) firstLauncher.enabled = active;
        fighting.gameObject.SetActive(active);
    }

    public void Pause()
    {
        if (!Available(DuelPhase.Combat) || notifying) return;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        SetPhase(DuelPhase.Paused);
    }

    public void Resume()
    {
        if (!Available(DuelPhase.Paused) || notifying) return;
        RestoreClock();
        SetPhase(DuelPhase.Combat);
    }

    private void RestoreClock()
    {
        if (Phase == DuelPhase.Paused) Time.timeScale = previousTimeScale;
    }

    public void RestartCompletedGame()
    {
        if (!Available(DuelPhase.Completed) || notifying || reloadRequested) return;
        var scene = gameObject.scene;
        if (scene.buildIndex < 0 || !Application.CanStreamedLevelBeLoaded(scene.buildIndex))
        {
            Debug.LogError($"DuelSequenceController: habilita {scene.name} en la Scene List para reiniciar.", this);
            return;
        }
        // Todo reinicio pasa por StartNew: se crea despues de comprobar la escena,
        // para que un fallo de carga no reemplace la partida.
        if (session != null)
            GameSession.StartNew();
        reloadRequested = true;
        reloadScene(scene.buildIndex);
    }

    private void SetPhase(DuelPhase phase)
    {
        Phase = phase;
        Notify();
    }

    private void WritePhaseToSession()
    {
        // Igual que PlayerHealthSessionSync: si se llamo a StartNew o End,
        // la partida capturada ya no es la actual y no se escribe nada.
        if (session != null && session == GameSession.Current)
            session.Phase = currentPhase;
    }

    private void WriteDuelToSession()
    {
        // Misma proteccion que la fase: nunca se escribe en una partida distinta.
        if (session != null && session == GameSession.Current)
            session.CurrentDuel = currentDuel;
    }

    private void Notify()
    {
        bool wasNotifying = notifying;
        notifying = true;
        try { Changed?.Invoke(); }
        finally { notifying = wasNotifying; }
    }

    private void OnDisable()
    {
        if (!ready) return;
        ready = false;
        if (subscribedDefeat != null) subscribedDefeat.Defeated -= OnDefeat;
        if (subscribedCrafting != null) subscribedCrafting.Crafted -= OnCrafted;
        subscribedDefeat = null;
        subscribedCrafting = null;
        if (fighting != null)
        {
            fighting.VictoryAchieved -= OnVictory;
            SetOpponentActive(false);
        }
        if (Phase == DuelPhase.Paused)
        {
            RestoreClock();
            Phase = DuelPhase.Combat;
        }
    }
}
