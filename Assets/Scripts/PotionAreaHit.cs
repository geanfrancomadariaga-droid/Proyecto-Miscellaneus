using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Comprueba si un personaje esta dentro del area circular de una pocion. Lo usan la bomba
/// del jugador (FireExplosion) y las pociones del rival (EnemyPotionCaster).
/// </summary>
public static class PotionAreaHit
{
    /// <summary>
    /// True si algun collider activo del objetivo toca el circulo (el borde cuenta).
    /// buffer es una lista reutilizable para no crear basura en cada consulta.
    /// </summary>
    public static bool Touches(Health target, Vector2 center, float radius, List<Collider2D> buffer)
    {
        if (target == null || target.IsDead || !target.isActiveAndEnabled)
            return false;

        // Comprueba el objetivo directamente, sin depender de queriesHitTriggers.
        float effectiveRadius = Mathf.Max(0.01f, radius);
        target.GetComponentsInChildren<Collider2D>(false, buffer);
        try
        {
            foreach (Collider2D hit in buffer)
            {
                if (!hit.enabled || !hit.gameObject.activeInHierarchy ||
                    hit.GetComponentInParent<Health>() != target)
                    continue;

                if (hit.attachedRigidbody != null && !hit.attachedRigidbody.simulated)
                    continue;

                // La igualdad incluye el contacto tangente con el borde del radio.
                Vector2 closestPoint = Physics2D.ClosestPoint(center, hit);
                if ((closestPoint - center).sqrMagnitude <= effectiveRadius * effectiveRadius)
                    return true;
            }
            return false;
        }
        finally
        {
            buffer.Clear();
        }
    }
}
