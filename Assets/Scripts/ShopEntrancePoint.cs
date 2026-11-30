using UnityEngine;

/// <summary>
/// Entrada a la Tienda desde el Bosque. La disponibilidad la decide NavigationRule
/// (no hay regla propia); al entrar guarda el punto de retorno en la partida.
/// La marca de la puerta solo se ve mientras la entrada se puede usar.
/// </summary>
[DisallowMultipleComponent]
public sealed class ShopEntrancePoint : InteractionPoint
{
    [SerializeField] private DuelSequenceController sequence;
    [SerializeField] private SceneNavigator navigator;
    [Tooltip("Donde reaparece el jugador al volver al Bosque. Debe quedar fuera de la zona de la entrada.")]
    [SerializeField] private Transform returnPoint;
    [SerializeField] private SpriteRenderer marker;

    private DuelSequenceController subscribedSequence;

    public override string Label => "ENTRAR A LA TIENDA";

    protected override void OnEnable()
    {
        if (sequence == null || navigator == null || returnPoint == null || marker == null)
        {
            Debug.LogError("ShopEntrancePoint: asigna Sequence, Navigator, Return Point y Marker en el Inspector. " +
                "El componente se desactivara.", this);
            enabled = false;
            return;
        }

        subscribedSequence = sequence;
        // La fase de la partida solo cambia desde el controlador, que avisa con Changed.
        subscribedSequence.Changed += OnSequenceChanged;
        base.OnEnable();
        UpdateMarker();
    }

    protected override void OnDisable()
    {
        // Retirar de la fuente original aunque cambie el campo del Inspector.
        if (subscribedSequence != null)
            subscribedSequence.Changed -= OnSequenceChanged;
        subscribedSequence = null;
        base.OnDisable();
        if (marker != null)
            marker.enabled = false;
    }

    private void OnSequenceChanged()
    {
        UpdateMarker();
        Refresh();
    }

    // Se oculta el SpriteRenderer, no el objeto: asi este componente sigue recibiendo eventos.
    private void UpdateMarker() => marker.enabled = IsAvailable();

    protected override bool IsAvailable()
    {
        GameSessionData session = GameSession.Current;
        // Sin partida la fase no importa: la regla rechaza primero por SinPartida.
        DuelPhase phase = session != null ? session.Phase : DuelPhase.Menu;
        return NavigationRule.Evaluate(GameScene.Bosque, GameScene.Tienda, session != null, phase).Allowed;
    }

    protected override void PerformInteraction()
    {
        // Un segundo clic durante la carga no debe tocar el punto que ya se guardo.
        if (navigator.IsLoading)
            return;

        GameSessionData session = GameSession.Current;
        session.SetReturnPoint(returnPoint.position);
        // Si el viaje se rechaza, no se deja un punto de retorno guardado.
        if (!navigator.TryGo(GameScene.Tienda).Allowed)
            session.ConsumeReturnPoint();
    }
}
