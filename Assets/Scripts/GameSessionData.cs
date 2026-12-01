using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Datos de una partida que deben sobrevivir a los cambios de escena.
/// Clase C# normal: no es MonoBehaviour ni guarda referencias a objetos de escena.
/// Nace vacia; las cargas iniciales son una decision abierta.
/// </summary>
public sealed class GameSessionData
{
    private Vector2? returnPoint;

    /// <summary>
    /// Fase de la partida. Preparation significa "partida libre, sin duelo en curso",
    /// no una escena: el jugador puede estar en el Bosque, la Tienda o la Alquimia.
    /// </summary>
    public DuelPhase Phase { get; set; } = DuelPhase.Preparation;

    /// <summary>Hay un duelo en curso, aunque este pausado. Se calcula a partir de Phase.</summary>
    public bool DuelActive => Phase == DuelPhase.Combat || Phase == DuelPhase.Paused;

    /// <summary>Desbloqueos de la partida; cada partida tiene el suyo.</summary>
    public DuelProgressionGate Progression { get; } = new DuelProgressionGate();

    /// <summary>Duelo actual, contado desde 1 como en DuelSequenceController.</summary>
    public int CurrentDuel { get; set; } = 1;

    /// <summary>Vida guardada del jugador; null significa "todavia no se ha guardado".</summary>
    public int? PlayerHealth { get; set; }

    public bool HasReturnPoint => returnPoint.HasValue;

    /// <summary>Guarda el punto donde reaparecera el jugador al volver al Bosque.</summary>
    public void SetReturnPoint(Vector2 point)
    {
        returnPoint = point;
    }

    /// <summary>Devuelve el punto de retorno y lo borra; sin punto devuelve null.</summary>
    public Vector2? ConsumeReturnPoint()
    {
        Vector2? point = returnPoint;
        returnPoint = null;
        return point;
    }

    /// <summary>Las cargas iniciales de esta partida ya se entregaron (una sola vez por partida).</summary>
    public bool StartingChargesGranted { get; private set; }

    /// <summary>
    /// Devuelve true solo la primera vez en cada partida; despues siempre false.
    /// Quien recibe true es el unico que debe entregar las cargas iniciales.
    /// </summary>
    public bool TryClaimStartingCharges()
    {
        if (StartingChargesGranted)
            return false;

        StartingChargesGranted = true;
        return true;
    }

    // Momento (en Time.time) en que reaparece cada punto de recolección recogido, por su id.
    // Vive en la partida: los temporizadores siguen corriendo en la Tienda y en Alquimia.
    private readonly Dictionary<string, float> ingredientRespawns = new Dictionary<string, float>();

    /// <summary>Guarda cuándo reaparece el punto. Un id vacío no se guarda.</summary>
    public void SetIngredientRespawn(string pointId, float availableAt)
    {
        if (!string.IsNullOrEmpty(pointId))
            ingredientRespawns[pointId] = availableAt;
    }

    /// <summary>True si el punto está esperando para reaparecer; devuelve cuándo.</summary>
    public bool TryGetIngredientRespawn(string pointId, out float availableAt)
    {
        availableAt = 0f;
        return !string.IsNullOrEmpty(pointId) && ingredientRespawns.TryGetValue(pointId, out availableAt);
    }

    /// <summary>Olvida el temporizador del punto (ya ha reaparecido).</summary>
    public void ClearIngredientRespawn(string pointId)
    {
        if (!string.IsNullOrEmpty(pointId))
            ingredientRespawns.Remove(pointId);
    }

    // Etapas (1, 2, 3) cuyo dialogo completo de la bruja ya se mostro en esta partida.
    private readonly HashSet<int> witchStagesSeen = new HashSet<int>();

    /// <summary>True si la bruja ya dijo todo el dialogo de esa etapa en esta partida.</summary>
    public bool HasSeenWitchStage(int stage) => witchStagesSeen.Contains(stage);

    /// <summary>Recuerda que la bruja ya dijo todo el dialogo de esa etapa.</summary>
    public void MarkWitchStageSeen(int stage)
    {
        witchStagesSeen.Add(stage);
    }

    public IngredientInventory Inventory { get; } = new IngredientInventory();

    // Una reserva por elemento, organizadas igual que en EquippedPotionCharges.
    public ElementPotionSlot FireSlot { get; } = new ElementPotionSlot(PotionEffect.Fuego);
    public ElementPotionSlot FrostSlot { get; } = new ElementPotionSlot(PotionEffect.Escarcha);
    public ElementPotionSlot SapSlot { get; } = new ElementPotionSlot(PotionEffect.Savia);

    /// <summary>Reserva del elemento; null si el elemento es desconocido.</summary>
    public ElementPotionSlot GetSlot(PotionEffect element)
    {
        switch (element)
        {
            case PotionEffect.Fuego: return FireSlot;
            case PotionEffect.Escarcha: return FrostSlot;
            case PotionEffect.Savia: return SapSlot;
            default: return null;
        }
    }
}
