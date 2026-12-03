/// <summary>
/// Agresividad del rival en el combate cercano (GDD 7.1). Clase C# normal: cuenta los ataques
/// cercanos ejecutados (aunque fallen) y el tiempo seguido con el jugador fuera del alcance
/// cercano. Quien la usa le pasa el tiempo y los valores configurables.
/// </summary>
public sealed class EnemyAggression
{
    public int AttacksExecuted { get; private set; }
    public float OutsideSeconds { get; private set; }

    /// <summary>
    /// Espera despues del ataque numero n (contado desde 1): 1.º y 2.º, early;
    /// 3.º y 4.º, mid; desde el 5.º, max.
    /// </summary>
    public static float CooldownAfter(int attackNumber, float early, float mid, float max) =>
        attackNumber <= 2 ? early : attackNumber <= 4 ? mid : max;

    public void RecordAttack() => AttacksExecuted++;

    /// <summary>
    /// Avanza el tiempo. Dentro del alcance cercano el contador vuelve a 0 (conserva la
    /// agresividad). Fuera, al llegar a resetSeconds seguidos, se reinicia todo y devuelve true.
    /// </summary>
    public bool Tick(float seconds, bool inNearRange, float resetSeconds)
    {
        if (inNearRange)
        {
            OutsideSeconds = 0f;
            return false;
        }

        OutsideSeconds += seconds > 0f ? seconds : 0f;
        if (OutsideSeconds < resetSeconds)
            return false;
        Reset();
        return true;
    }

    public void Reset()
    {
        AttacksExecuted = 0;
        OutsideSeconds = 0f;
    }
}
