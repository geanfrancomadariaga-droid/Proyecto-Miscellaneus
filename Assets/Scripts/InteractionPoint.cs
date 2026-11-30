using System;
using UnityEngine;

/// <summary>
/// Algo con lo que el jugador puede interactuar cuando esta dentro de su zona.
/// La subclase decide si esta disponible, que texto muestra y que hace;
/// esta clase solo combina esa condicion con la proximidad del jugador.
/// </summary>
public abstract class InteractionPoint : MonoBehaviour
{
    [SerializeField] private PlayerProximityZone zone;

    private PlayerProximityZone subscribedZone;

    /// <summary>Texto del boton contextual.</summary>
    public abstract string Label { get; }

    /// <summary>True solo si el jugador esta en la zona y la subclase esta disponible.</summary>
    public bool CanInteract => isActiveAndEnabled && subscribedZone != null &&
        subscribedZone.PlayerInside && IsAvailable();

    /// <summary>Se lanza cuando CanInteract o Label pueden haber cambiado.</summary>
    public event Action Changed;

    protected virtual void OnEnable()
    {
        if (zone == null)
        {
            Debug.LogError($"{GetType().Name}: asigna Zone en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedZone = zone;
        subscribedZone.Changed += Refresh;
        Refresh();
    }

    protected virtual void OnDisable()
    {
        // Retirar de la fuente original aunque cambie el campo del Inspector.
        if (subscribedZone != null)
            subscribedZone.Changed -= Refresh;
        subscribedZone = null;
        Refresh();
    }

    /// <summary>Ejecuta la interaccion solo si CanInteract es true en este instante.</summary>
    public void Interact()
    {
        if (CanInteract)
            PerformInteraction();
    }

    /// <summary>Condicion propia de la subclase, sin contar la proximidad.</summary>
    protected abstract bool IsAvailable();

    /// <summary>Accion de la subclase; solo se llama desde Interact.</summary>
    protected abstract void PerformInteraction();

    /// <summary>Las subclases lo llaman cuando cambia su condicion o su Label.</summary>
    protected void Refresh()
    {
        Changed?.Invoke();
    }
}
