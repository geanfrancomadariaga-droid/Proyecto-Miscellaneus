using System;
using UnityEngine;

/// <summary>
/// Fases de un lanzamiento enemigo (GDD 7.2): seguimiento (el destino sigue al jugador),
/// aviso con el destino fijo, vuelo e impacto. Clase C# normal: no sabe nada de escenas;
/// quien la usa le pasa el tiempo con Advance.
/// </summary>
public sealed class EnemyThrowCycle
{
    public enum Stage { Idle, Tracking, Warning, Flight }

    private float trackingSeconds, warningSeconds, flightSeconds, elapsed;

    public Stage Current { get; private set; } = Stage.Idle;
    public PotionEffect Effect { get; private set; }
    public Vector2 Target { get; private set; }
    /// <summary>Preparando: todavia no ha lanzado (se puede cancelar).</summary>
    public bool IsPreparing => Current == Stage.Tracking || Current == Stage.Warning;
    /// <summary>De 0 (sale) a 1 (llega) durante el vuelo.</summary>
    public float FlightProgress => Current != Stage.Flight ? 0f :
        flightSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / flightSeconds);

    /// <summary>El destino queda fijo (empieza el aviso).</summary>
    public event Action Locked;
    /// <summary>La pocion sale (empieza el vuelo).</summary>
    public event Action Launched;
    /// <summary>La pocion llega al destino. Se avisa una sola vez por lanzamiento.</summary>
    public event Action Impacted;

    /// <summary>Empieza un lanzamiento. Devuelve false si ya hay uno en marcha.</summary>
    public bool Begin(PotionEffect effect, Vector2 target, float tracking, float warning, float flight)
    {
        if (Current != Stage.Idle)
            return false;
        Effect = effect;
        Target = target;
        trackingSeconds = Mathf.Max(0f, tracking);
        warningSeconds = Mathf.Max(0f, warning);
        flightSeconds = Mathf.Max(0f, flight);
        elapsed = 0f;
        Current = Stage.Tracking;
        return true;
    }

    /// <summary>Durante el seguimiento, el destino sigue al jugador; despues ya no cambia.</summary>
    public void Follow(Vector2 target)
    {
        if (Current == Stage.Tracking)
            Target = target;
    }

    /// <summary>
    /// Avanza el tiempo. Un paso grande puede recorrer varias fases: se avisan en orden.
    /// </summary>
    public void Advance(float seconds)
    {
        float remaining = Mathf.Max(0f, seconds);
        while (Current != Stage.Idle)
        {
            float left = Duration(Current) - elapsed;
            if (remaining < left)
            {
                elapsed += remaining;
                return;
            }
            remaining -= Mathf.Max(0f, left);
            elapsed = 0f;
            NextStage();
        }
    }

    /// <summary>Cancela si aun no ha lanzado. Un proyectil en vuelo no se cancela aqui.</summary>
    public bool CancelPreparation()
    {
        if (!IsPreparing)
            return false;
        Current = Stage.Idle;
        return true;
    }

    /// <summary>Cancela todo, tambien el vuelo (fin del encuentro). No hay impacto.</summary>
    public void CancelAll()
    {
        Current = Stage.Idle;
        elapsed = 0f;
    }

    private float Duration(Stage stage)
    {
        switch (stage)
        {
            case Stage.Tracking: return trackingSeconds;
            case Stage.Warning: return warningSeconds;
            case Stage.Flight: return flightSeconds;
            default: return 0f;
        }
    }

    private void NextStage()
    {
        switch (Current)
        {
            case Stage.Tracking:
                Current = Stage.Warning;
                Locked?.Invoke();
                break;
            case Stage.Warning:
                Current = Stage.Flight;
                Launched?.Invoke();
                break;
            case Stage.Flight:
                // Pasar a Idle antes de avisar: el impacto nunca se repite.
                Current = Stage.Idle;
                Impacted?.Invoke();
                break;
        }
    }
}
