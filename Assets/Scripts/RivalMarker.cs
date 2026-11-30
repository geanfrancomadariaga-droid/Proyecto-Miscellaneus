using UnityEngine;

/// <summary>
/// Marca visible del rival pendiente mientras el jugador se prepara. Los rivales reales
/// estan desactivados en Preparation; esta marca ocupa su lugar sin cambiar como
/// DuelSequenceController los activa. Solo informa: no depende de Prepared.
/// </summary>
[RequireComponent(typeof(SpriteRenderer)), DisallowMultipleComponent]
public sealed class RivalMarker : MonoBehaviour
{
    [SerializeField] private DuelSequenceController sequence;

    private DuelSequenceController subscribedSequence;
    private SpriteRenderer marker;

    public bool Visible => marker != null && marker.enabled;

    private void OnEnable()
    {
        marker = GetComponent<SpriteRenderer>();
        if (sequence == null)
        {
            Debug.LogError("RivalMarker: asigna Sequence en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedSequence = sequence;
        subscribedSequence.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        // En Preparation, CurrentDuel es el duelo que viene: entre 1 y 3 queda uno por ganar.
        int duel = subscribedSequence.CurrentDuel;
        // Se oculta el SpriteRenderer, no el objeto: asi este componente sigue recibiendo eventos.
        marker.enabled = subscribedSequence.Phase == DuelPhase.Preparation && duel >= 1 && duel <= 3;
    }

    private void OnDisable()
    {
        // Retirar de la fuente original aunque cambie el campo del Inspector.
        if (subscribedSequence != null)
            subscribedSequence.Changed -= Refresh;
        subscribedSequence = null;
        if (marker != null)
            marker.enabled = false;
    }
}
