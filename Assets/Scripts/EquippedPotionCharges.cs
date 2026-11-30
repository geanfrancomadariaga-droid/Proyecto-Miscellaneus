using UnityEngine;

/// <summary>Administra una reserva por elemento; no procesa gestos ni lanzamientos.</summary>
public sealed class EquippedPotionCharges : MonoBehaviour
{
    [Tooltip("Cinco es un valor provisional de prueba, no un limite de cargas.")]
    [SerializeField, Min(0)] private int initialCharges = 5;

    private static readonly PotionFormula FireBomb =
        new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego);

    // Sin partida son reservas propias; con partida, Awake las sustituye por las de GameSession.
    private ElementPotionSlot fireSlot = new ElementPotionSlot(PotionEffect.Fuego);
    private ElementPotionSlot frostSlot = new ElementPotionSlot(PotionEffect.Escarcha);
    private ElementPotionSlot sapSlot = new ElementPotionSlot(PotionEffect.Savia);

    // True si Awake encontro una partida; entonces las reservas pertenecen a la sesion.
    private bool usesSession;

    /// <summary>Cargas compatibles con el lanzador actual de Bomba + Fuego.</summary>
    public int RemainingCharges => fireSlot.ActiveFormula == FireBomb ? fireSlot.Charges : 0;

    public PotionEffect? SelectedElement { get; private set; }

    /// <summary>Consulta la reserva seleccionada sin duplicar su formula.</summary>
    public PotionFormula SelectedFormula => SelectedElement.HasValue
        ? GetActiveFormula(SelectedElement.Value) : null;

    private void Awake()
    {
        // La sesion se lee solo aqui. Si la partida se crea despues de este Awake,
        // el componente no la detecta y sigue usando sus reservas propias.
        GameSessionData session = GameSession.Current;
        if (session == null)
        {
            Initialize(initialCharges);
            return;
        }

        usesSession = true;
        fireSlot = session.FireSlot;
        frostSlot = session.FrostSlot;
        sapSlot = session.SapSlot;

        // Solo la primera instancia de cada partida entrega las cargas iniciales.
        if (session.TryClaimStartingCharges() && initialCharges > 0 &&
            !fireSlot.TryAdd(FireBomb, initialCharges))
            Debug.LogWarning("EquippedPotionCharges: la reserva de Fuego de la partida tiene otra formula; " +
                "no se entregaron las cargas iniciales.", this);

        EnsureSelection();
    }

    /// <summary>
    /// Reemplaza Fuego por Bomba + Fuego; cero y negativos dejan esa reserva vacia.
    /// No altera Escarcha ni Savia. Es un reinicio explicito, no una elaboracion.
    /// Con una partida activa no reinicia nada: las cargas pertenecen a GameSession.
    /// </summary>
    public void Initialize(int amount)
    {
        if (usesSession)
        {
            Debug.LogWarning("EquippedPotionCharges: Initialize se ignora con una partida activa; " +
                "las cargas pertenecen a GameSession.", this);
            return;
        }

        fireSlot = new ElementPotionSlot(PotionEffect.Fuego);
        if (amount > 0)
            fireSlot.TryAdd(FireBomb, amount);
        EnsureSelection();
    }

    /// <summary>Consume solo Bomba + Fuego; otra formula o una reserva vacia se rechazan.</summary>
    public bool TryConsumeCharge()
    {
        return TryConsume(FireBomb);
    }

    /// <summary>Cargas del elemento; un elemento desconocido devuelve cero.</summary>
    public int GetCharges(PotionEffect element)
    {
        return GetSlot(element)?.Charges ?? 0;
    }

    /// <summary>Formula inmutable activa; null si la reserva esta vacia o el elemento es invalido.</summary>
    public PotionFormula GetActiveFormula(PotionEffect element)
    {
        return GetSlot(element)?.ActiveFormula;
    }

    /// <summary>Anade una elaboracion compatible; delega cantidades y desbordamientos en la reserva.</summary>
    public bool TryAdd(PotionFormula formula, int amount)
    {
        if (formula == null || !(GetSlot(formula.Effect)?.TryAdd(formula, amount) ?? false))
            return false;

        EnsureSelection();
        return true;
    }

    /// <summary>Consume una carga solo si coincide toda la formula solicitada.</summary>
    public bool TryConsume(PotionFormula formula)
    {
        if (formula == null || !(GetSlot(formula.Effect)?.TryConsume(formula) ?? false))
            return false;

        EnsureSelection();
        return true;
    }

    /// <summary>Recorre Fuego, Escarcha y Savia; omite reservas sin cargas o formula.</summary>
    public bool TrySelectNext()
    {
        // Sin seleccion, el recorrido comienza por Fuego.
        PotionEffect candidate = SelectedElement ?? PotionEffect.Savia;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            candidate = NextElement(candidate);
            if (IsAvailable(candidate))
            {
                SelectedElement = candidate;
                return true;
            }
        }

        SelectedElement = null;
        return false;
    }

    private void EnsureSelection()
    {
        if (!SelectedElement.HasValue || !IsAvailable(SelectedElement.Value))
            TrySelectNext();
    }

    private bool IsAvailable(PotionEffect element)
    {
        ElementPotionSlot slot = GetSlot(element);
        return slot != null && slot.Charges > 0 && slot.ActiveFormula != null;
    }

    private static PotionEffect NextElement(PotionEffect element)
    {
        switch (element)
        {
            case PotionEffect.Fuego: return PotionEffect.Escarcha;
            case PotionEffect.Escarcha: return PotionEffect.Savia;
            default: return PotionEffect.Fuego;
        }
    }

    private ElementPotionSlot GetSlot(PotionEffect element)
    {
        switch (element)
        {
            case PotionEffect.Fuego: return fireSlot;
            case PotionEffect.Escarcha: return frostSlot;
            case PotionEffect.Savia: return sapSlot;
            default: return null;
        }
    }
}
