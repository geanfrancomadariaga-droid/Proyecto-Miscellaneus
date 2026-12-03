/// <summary>
/// "Dentro de un radio" con histeresis: se entra al llegar al radio y se sale solo al
/// superar radio + margen. Evita que el estado oscile cuando el jugador esta justo en el borde.
/// </summary>
public sealed class RangeWithHysteresis
{
    public bool Inside { get; private set; }

    /// <summary>Actualiza con la distancia actual y devuelve si esta dentro.</summary>
    public bool Update(float distance, float radius, float exitMargin)
    {
        float limit = Inside ? radius + (exitMargin > 0f ? exitMargin : 0f) : radius;
        Inside = distance <= limit;
        return Inside;
    }

    public void Reset() => Inside = false;
}
