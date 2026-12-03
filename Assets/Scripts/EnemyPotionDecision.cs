/// <summary>Accion magica que elige el rival.</summary>
public enum EnemyPotionAction { Ninguna, Fuego, Escarcha, Savia }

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
    /// <summary>Este duelo permite Escarcha.</summary>
    public bool FrostAvailable;
    /// <summary>Segundos que faltan del cooldown propio de la Escarcha.</summary>
    public float FrostCooldownRemaining;
    /// <summary>El jugador ya esta ralentizado: otra Escarcha no aportaria nada.</summary>
    public bool PlayerSlowed;
    /// <summary>Este duelo permite que el rival se cure con Savia.</summary>
    public bool SapAvailable;
    /// <summary>Vida actual / vida maxima del rival.</summary>
    public float HealthFraction;
    /// <summary>Se cura si HealthFraction es menor o igual que esto (0,5 en el GDD).</summary>
    public float SapHealthThreshold;
    /// <summary>Segundos que faltan del cooldown de la Savia.</summary>
    public float SapCooldownRemaining;
}

/// <summary>
/// Decide la accion magica del rival (GDD 7.2). Funcion pura: no cambia nada.
/// Solo actua en AtaqueConPociones; en DueloCercano y PersecucionFrenetica, nunca.
/// Nunca hay dos acciones magicas a la vez.
/// Prioridad: Savia si la vida es baja y esta disponible; si no, Escarcha si el jugador no esta
/// ralentizado y su cooldown lo permite; si no, Fuego.
/// </summary>
public static class EnemyPotionDecision
{
    public static EnemyPotionAction Decide(EnemyPotionContext context)
    {
        if (context.Mode != EnemyCombatState.Mode.AtaqueConPociones || context.Busy)
            return EnemyPotionAction.Ninguna;

        // La Savia cura al propio rival: no necesita al jugador cerca ni el cooldown compartido.
        if (context.SapAvailable && context.HealthFraction <= context.SapHealthThreshold &&
            context.SapCooldownRemaining <= 0f)
            return EnemyPotionAction.Savia;

        if (!context.PlayerInOuterRange)
            return EnemyPotionAction.Ninguna;

        // Los cooldowns cuentan de un lanzamiento al siguiente: la preparacion puede empezar
        // cuando lo que falta cabe en el seguimiento + aviso.
        // El cooldown compartido manda sobre Fuego y Escarcha.
        if (context.SharedCooldownRemaining > context.PreparationSeconds)
            return EnemyPotionAction.Ninguna;

        if (context.FrostAvailable && !context.PlayerSlowed &&
            context.FrostCooldownRemaining <= context.PreparationSeconds)
            return EnemyPotionAction.Escarcha;

        return EnemyPotionAction.Fuego;
    }
}
