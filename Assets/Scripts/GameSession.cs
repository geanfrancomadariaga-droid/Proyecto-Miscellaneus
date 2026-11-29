using UnityEngine;

/// <summary>
/// Ciclo de vida de la partida actual. Clase estatica: sin DontDestroyOnLoad
/// ni referencias a UnityEngine.Object; solo contiene datos C# normales.
/// </summary>
public static class GameSession
{
    /// <summary>Datos de la partida en curso; null si no hay partida.</summary>
    public static GameSessionData Current { get; private set; }

    public static bool HasSession => Current != null;

    /// <summary>Empieza una partida nueva y vacia; reemplaza la anterior si existia.</summary>
    public static GameSessionData StartNew()
    {
        Current = new GameSessionData();
        return Current;
    }

    /// <summary>Termina la partida actual; sin partida no hace nada.</summary>
    public static void End()
    {
        Current = null;
    }

    // Con Domain Reload desactivado los campos estaticos sobreviven entre
    // sesiones de Play Mode; este reinicio evita arrastrar una partida anterior.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLoad()
    {
        Current = null;
    }
}
