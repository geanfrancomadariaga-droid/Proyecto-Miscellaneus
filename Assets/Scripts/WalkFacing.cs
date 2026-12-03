using UnityEngine;

/// <summary>
/// Direccion a la que mira el jugador al caminar (funcion pura).
/// Gana el eje dominante; en diagonal exacta (empate), la lateral. Con margen: para pasar de
/// lateral a vertical, el eje vertical debe superar al lateral en mas de "margin" (en la
/// direccion normalizada). Asi, un joystick casi en diagonal no hace parpadear la direccion.
/// </summary>
public static class WalkFacing
{
    public enum Facing { Front, Up, Right, Left }

    public static bool IsLateral(Facing facing) => facing == Facing.Right || facing == Facing.Left;

    /// <summary>Nueva direccion segun el movimiento; sin movimiento se conserva la actual.</summary>
    public static Facing Choose(Vector2 movement, Facing current, float margin)
    {
        if (movement.sqrMagnitude <= 0.0001f)
            return current;

        Vector2 direction = movement.normalized;
        float ax = Mathf.Abs(direction.x), ay = Mathf.Abs(direction.y);
        // Si ya mira a un lado, sigue de lado mientras el vertical no le gane por mas del margen.
        // Si mira arriba o abajo, pasa a lateral en cuanto el lateral empata o gana (empate = lateral).
        bool lateral = IsLateral(current) ? ax >= ay - Mathf.Max(0f, margin) : ax >= ay;
        if (lateral)
            return direction.x > 0f ? Facing.Right : Facing.Left;
        return direction.y > 0f ? Facing.Up : Facing.Front;
    }
}
