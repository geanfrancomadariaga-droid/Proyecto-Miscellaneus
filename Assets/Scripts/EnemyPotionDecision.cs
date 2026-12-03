/// <summary>Accion magica que elige el rival.</summary>
public enum EnemyPotionAction { Ninguna, Fuego }

/// <summary>Lo que el rival sabe al decidir. Se rellena en cada frame.</summary>
public struct EnemyPotionContext
{
    public EnemyCombatState.Mode Mode;
    public bool PlayerInOuterRange;
    /// <summary>Ya hay una accion magica en marcha (preparando o en vuelo).</summary>
    public bool Busy;
    /// <summary>Segundos que faltan del cooldown compartido Fuego/Escarcha.</summary>
    public float SharedCooldownRemaining;
    /// <summary>Seguimiento + aviso: si el cooldown termina antes de lanzar, se puede preparar ya.</summary>
    public float PreparationSeconds;
}

/// <summary>
/// Decide la accion magica del rival (GDD 7.2). Funcion pura: no cambia nada.
/// Solo lanza en AtaqueConPociones; en DueloCercano y PersecucionFrenetica, nunca.
/// Nunca hay dos acciones magicas a la vez.
/// </summary>
public static class EnemyPotionDecision
{
    public static EnemyPotionAction Decide(EnemyPotionContext context)
    {
        if (context.Mode != EnemyCombatState.Mode.AtaqueConPociones || context.Busy ||
            !context.PlayerInOuterRange)
            return EnemyPotionAction.Ninguna;

        // El cooldown cuenta de un lanzamiento al siguiente: la preparacion puede empezar
        // cuando lo que falta cabe en el seguimiento + aviso.
        return context.SharedCooldownRemaining <= context.PreparationSeconds
            ? EnemyPotionAction.Fuego
            : EnemyPotionAction.Ninguna;
    }
}
