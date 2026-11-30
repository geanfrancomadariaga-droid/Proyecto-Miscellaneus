using UnityEngine;

/// <summary>Calcula donde debe quedar una camara ortografica para no mostrar nada fuera del mapa.</summary>
public static class CameraBoundsCalculator
{
    /// <summary>
    /// Devuelve la posicion de camara mas cercana a target que deja toda la vista dentro de bounds.
    /// La vista mide 2 * orthographicSize de alto y 2 * orthographicSize * aspect de ancho.
    /// En un eje donde el mapa es mas pequeno o igual que la vista, centra la camara en el mapa.
    /// Si los datos no son validos (no finitos, o tamano del mapa, orthographicSize o aspect
    /// no positivos) devuelve target sin limitar.
    /// </summary>
    public static Vector2 Clamp(Vector2 target, Rect bounds, float orthographicSize, float aspect)
    {
        if (!IsFinite(target.x) || !IsFinite(target.y) ||
            !IsFinite(bounds.x) || !IsFinite(bounds.y) ||
            !IsFinite(bounds.width) || !IsFinite(bounds.height) ||
            bounds.width <= 0f || bounds.height <= 0f ||
            !IsFinite(orthographicSize) || orthographicSize <= 0f ||
            !IsFinite(aspect) || aspect <= 0f)
            return target;

        float halfHeight = orthographicSize;
        float halfWidth = orthographicSize * aspect;
        return new Vector2(
            ClampAxis(target.x, bounds.xMin, bounds.xMax, halfWidth),
            ClampAxis(target.y, bounds.yMin, bounds.yMax, halfHeight));
    }

    // Un eje: la mitad de la vista no puede pasar de ningun borde del mapa.
    private static float ClampAxis(float target, float min, float max, float halfView)
    {
        if (max - min <= 2f * halfView)
            return (min + max) / 2f;
        return Mathf.Clamp(target, min + halfView, max - halfView);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
