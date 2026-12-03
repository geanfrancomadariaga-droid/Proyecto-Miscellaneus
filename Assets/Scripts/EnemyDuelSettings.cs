using System;
using UnityEngine;

/// <summary>
/// Valores de la IA de pociones de un rival (GDD 7.1 y 7.2, provisionales).
/// ForDuel es la unica tabla con los valores por duelo; la herramienta de editor los copia
/// en cada rival y despues se pueden ajustar en el Inspector.
/// </summary>
[Serializable]
public sealed class EnemyDuelSettings
{
    [Tooltip("Radio exterior: dentro de el, el rival lanza pociones.")]
    [Min(0.1f)] public float outerRadius = 5f;
    [Tooltip("Histeresis: el jugador sale del radio exterior solo al superar radio + margen.")]
    [Min(0f)] public float outerExitMargin = .3f;
    [Tooltip("Fase de seguimiento: el marcador sigue al jugador.")]
    [Min(0f)] public float trackingSeconds = .3f;
    [Tooltip("Aviso con el destino ya fijo.")]
    [Min(0f)] public float warningSeconds = .6f;
    [Min(0f)] public float flightSeconds = .3f;
    [Tooltip("Radio del area de impacto, en unidades del mundo.")]
    [Min(0.01f)] public float areaRadius = .55f;
    [Tooltip("Cooldown compartido Fuego/Escarcha, de un lanzamiento al siguiente.")]
    [Min(0f)] public float sharedCooldown = 2.5f;
    [Tooltip("Dano del Fuego: el mismo que el golpe cercano del rival.")]
    [Min(1)] public int fireDamage = 10;
    [Tooltip("El rival puede lanzar Escarcha (duelos 2 y 3).")]
    public bool frostEnabled;
    [Tooltip("Cooldown propio de la Escarcha, de un lanzamiento de Escarcha al siguiente.")]
    [Min(0f)] public float frostCooldown = 5f;
    [Tooltip("Velocidad del jugador alcanzado por la Escarcha del rival (0,5 = mitad). " +
        "La bomba de Escarcha del jugador tiene sus propios valores.")]
    [Range(0f, 1f)] public float frostSlowFactor = .5f;
    [Tooltip("Segundos de ralentizacion de la Escarcha del rival.")]
    [Min(0f)] public float frostSlowSeconds = 2.5f;
    [Tooltip("El rival puede curarse con Savia (duelo 3).")]
    public bool sapEnabled;
    [Tooltip("Se cura si su vida es menor o igual a esta fraccion del maximo.")]
    [Range(0f, 1f)] public float sapHealthThreshold = .5f;
    [Min(1)] public int sapHeal = 15;
    [Tooltip("Cooldown de la Savia, desde que cura hasta que puede empezar a preparar otra.")]
    [Min(0f)] public float sapCooldown = 15f;
    [Tooltip("Preparacion visible; un golpe del jugador durante ella la interrumpe.")]
    [Min(0f)] public float sapPreparationSeconds = .8f;

    /// <summary>Tiempo desde que empieza a preparar hasta que lanza.</summary>
    public float PreparationSeconds => Mathf.Max(0f, trackingSeconds) + Mathf.Max(0f, warningSeconds);

    /// <summary>Valores del GDD para el duelo 1, 2 o 3 (fuera de rango se ajusta al mas cercano).</summary>
    public static EnemyDuelSettings ForDuel(int duel)
    {
        int index = Mathf.Clamp(duel, 1, 3) - 1;
        return new EnemyDuelSettings
        {
            warningSeconds = new[] { .6f, .5f, .4f }[index],
            areaRadius = new[] { .55f, .65f, .7f }[index],
            sharedCooldown = new[] { 2.5f, 2.2f, 2.0f }[index],
            // Duelo 1: solo Fuego. Duelo 2: Fuego y Escarcha. Duelo 3: ademas Savia (T21c).
            frostEnabled = index >= 1,
            frostCooldown = new[] { 5f, 5f, 4.5f }[index],
            sapEnabled = index == 2
        };
    }
}
