using System;

/// <summary>Motivo por el que se rechaza un viaje; Ninguno solo acompana a un resultado permitido.</summary>
public enum NavigationRejection
{
    Ninguno,
    SinPartida,
    FaseNoPermitida,
    RutaNoPermitida,
    OrigenNoPermitido,
    OrigenDesconocido,
    EscenaNoDisponible,
    CargaEnCurso
}

/// <summary>
/// Resultado inmutable de una regla de navegacion. El valor por defecto
/// (default) queda rechazado, para que un resultado olvidado nunca permita viajar.
/// </summary>
public readonly struct NavigationResult
{
    public bool Allowed { get; }
    public NavigationRejection Rejection { get; }

    private NavigationResult(bool allowed, NavigationRejection rejection)
    {
        Allowed = allowed;
        Rejection = rejection;
    }

    public static NavigationResult Allow() => new NavigationResult(true, NavigationRejection.Ninguno);

    public static NavigationResult Reject(NavigationRejection rejection)
    {
        if (rejection == NavigationRejection.Ninguno)
            throw new ArgumentException("Un rechazo necesita un motivo.", nameof(rejection));
        return new NavigationResult(false, rejection);
    }
}

/// <summary>Reglas puras de viaje entre escenas; no carga escenas ni lee la sesion.</summary>
public static class NavigationRule
{
    /// <summary>
    /// Permite viajar solo con partida, en la fase que pide la ruta y por una ruta de la tabla.
    /// Las rutas normales exigen Preparation; las de final de partida (Bosque -> Resultado
    /// y Resultado -> MainMenu) exigen Defeated o Completed.
    /// Las comprobaciones siguen ese orden; el motivo devuelto es el primero que falla.
    /// </summary>
    public static NavigationResult Evaluate(GameScene origin, GameScene destination,
        bool hasSession, DuelPhase phase)
    {
        if (!hasSession)
            return NavigationResult.Reject(NavigationRejection.SinPartida);

        bool endRoute = IsEndRoute(origin, destination);
        bool phaseAllowed = endRoute
            ? phase == DuelPhase.Defeated || phase == DuelPhase.Completed
            : phase == DuelPhase.Preparation;
        if (!phaseAllowed)
            return NavigationResult.Reject(NavigationRejection.FaseNoPermitida);
        if (!endRoute && !IsRoute(origin, destination))
            return NavigationResult.Reject(NavigationRejection.RutaNoPermitida);
        return NavigationResult.Allow();
    }

    /// <summary>
    /// Iniciar una partida nueva solo se permite desde MainMenu (JUGAR) y desde
    /// Resultado (REINTENTAR); no exige sesion.
    /// </summary>
    public static NavigationResult EvaluateStart(GameScene origin)
    {
        return origin == GameScene.MainMenu || origin == GameScene.Resultado
            ? NavigationResult.Allow()
            : NavigationResult.Reject(NavigationRejection.OrigenNoPermitido);
    }

    // Tabla de rutas: Bosque <-> Tienda <-> Alquimia. Todo lo demas se rechaza.
    private static bool IsRoute(GameScene origin, GameScene destination)
    {
        switch (origin)
        {
            case GameScene.Bosque: return destination == GameScene.Tienda;
            case GameScene.Tienda: return destination == GameScene.Alquimia || destination == GameScene.Bosque;
            case GameScene.Alquimia: return destination == GameScene.Tienda;
            default: return false;
        }
    }

    // Rutas de final de partida: del Bosque a Resultado y de Resultado al menu.
    private static bool IsEndRoute(GameScene origin, GameScene destination)
    {
        return (origin == GameScene.Bosque && destination == GameScene.Resultado) ||
            (origin == GameScene.Resultado && destination == GameScene.MainMenu);
    }
}
