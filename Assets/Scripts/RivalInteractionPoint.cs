using UnityEngine;

/// <summary>
/// Punto para retar al rival de un duelo. Vive en un objeto propio y siempre activo:
/// en Preparation los rivales estan desactivados y no podrian recibir eventos.
/// Solo consulta DuelSequenceController; las reglas del duelo siguen alli.
/// </summary>
[DisallowMultipleComponent]
public sealed class RivalInteractionPoint : InteractionPoint
{
    [SerializeField] private DuelSequenceController sequence;
    [Tooltip("Duelo que inicia este punto: 1, 2 o 3.")]
    [SerializeField, Range(1, 3)] private int duel = 1;

    private DuelSequenceController subscribedSequence;

    public override string Label => $"RETAR AL RIVAL {duel}/3";

    protected override void OnEnable()
    {
        if (sequence == null || duel < 1 || duel > 3)
        {
            Debug.LogError("RivalInteractionPoint: asigna Sequence y un duelo entre 1 y 3. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedSequence = sequence;
        // Cada cambio de fase, duelo o preparacion puede cambiar la disponibilidad.
        subscribedSequence.Changed += Refresh;
        base.OnEnable();
    }

    protected override void OnDisable()
    {
        // Retirar de la fuente original aunque cambie el campo del Inspector.
        if (subscribedSequence != null)
            subscribedSequence.Changed -= Refresh;
        subscribedSequence = null;
        base.OnDisable();
    }

    protected override bool IsAvailable() =>
        subscribedSequence != null &&
        subscribedSequence.Phase == DuelPhase.Preparation &&
        subscribedSequence.CurrentDuel == duel &&
        subscribedSequence.CanBeginDuel;

    protected override void PerformInteraction()
    {
        subscribedSequence.BeginDuel();
    }
}
