using System.Collections.Generic;
using UnityEngine;

/// <summary>Resuelve el área del prefab FireBomb una sola vez, sobre los participantes del duelo.</summary>
public sealed class FireExplosion : MonoBehaviour
{
    [Tooltip("Health del enemigo que puede recibir esta explosion.")]
    [SerializeField] private Health enemyHealth;
    [Tooltip("Radio en unidades del mundo, independiente de la escala del objeto.")]
    [SerializeField, Min(0.01f)] private float radius = 0.75f;

    private bool resolved;
    // Los usos originales de SetTarget representan siempre Bomba + Fuego.
    private static readonly PotionFormula FireBomb = new PotionFormula(PotionBase.Bomba, PotionEffect.Fuego);
    private PotionFormula formula = FireBomb;
    private Health playerHealth;
    private readonly List<Collider2D> hits = new List<Collider2D>();

    /// <summary>Configura el objetivo sin reiniciar una explosion ya resuelta.</summary>
    public void SetTarget(Health target)
    {
        enemyHealth = target;
    }

    internal void Configure(PotionFormula bomb, Health player, Health opponent)
    {
        formula = bomb;
        playerHealth = player;
        SetTarget(opponent);
    }

    /// <summary>Resuelve una sola vez, incluso si no alcanza al enemigo.</summary>
    public void Resolve()
    {
        if (resolved)
            return;

        // Cerrar antes del dano tambien impide duplicados desde HealthChanged.
        resolved = true;
        if (formula?.Base != PotionBase.Bomba) return;
        Physics2D.SyncTransforms();
        if (formula.Effect == PotionEffect.Fuego)
        {
            if (Touches(enemyHealth)) enemyHealth.TakeDamage(10);
            return;
        }

        ApplyTo(enemyHealth, false);
        if (playerHealth != enemyHealth) ApplyTo(playerHealth, true);
    }

    private void ApplyTo(Health target, bool isPlayer)
    {
        if (Touches(target) && target.TryGetComponent<PotionCombatEffects>(out var effects))
            effects.Apply(formula, isPlayer);
    }

    private bool Touches(Health target) =>
        PotionAreaHit.Touches(target, transform.position, radius, hits);
}
