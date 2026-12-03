using UnityEngine;

/// <summary>
/// Persigue solo en PersecucionFrenetica (GDD 7.1) y mientras el jugador siga dentro del radio
/// exterior; fuera de el deja de perseguir. No decide estados ni aplica dano.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(EnemyCombatState))]
[RequireComponent(typeof(EnemyMeleeTelegraph))]
[DisallowMultipleComponent]
public sealed class EnemyChaseMovement : MonoBehaviour
{
    [Tooltip("Transform del Player que contiene Health, o de uno de sus hijos.")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float chaseSpeed = 2f;
    [Tooltip("Distancia entre centros en XY, en unidades del mundo.")]
    [SerializeField, Min(0f)] private float stoppingDistance = 1.05f;
    [Tooltip("Radio exterior: fuera de el, deja de perseguir.")]
    [SerializeField, Min(0.1f)] private float outerRadius = 5f;
    [Tooltip("Histeresis: sale del radio exterior solo al superar radio + margen.")]
    [SerializeField, Min(0f)] private float outerExitMargin = .3f;

    private Rigidbody2D body;
    private PotionCombatEffects effects;
    private Health health;
    private EnemyCombatState combatState;
    private EnemyMeleeTelegraph telegraph;
    private Transform cachedPlayer;
    private Health playerHealth;
    private readonly RangeWithHysteresis outerRange = new RangeWithHysteresis();

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        effects = GetComponent<PotionCombatEffects>();
        health = GetComponent<Health>();
        combatState = GetComponent<EnemyCombatState>();
        telegraph = GetComponent<EnemyMeleeTelegraph>();
    }

    private void FixedUpdate()
    {
        // Resolver una sola vez por referencia; permite reasignarla en el Inspector.
        if (cachedPlayer != player)
        {
            cachedPlayer = player;
            playerHealth = player != null ? player.GetComponentInParent<Health>() : null;
        }

        if (!isActiveAndEnabled || body == null || health == null || health.IsDead ||
            combatState == null || !combatState.isActiveAndEnabled ||
            combatState.CurrentState != EnemyCombatState.Mode.PersecucionFrenetica ||
            telegraph == null || telegraph.IsWarning || player == null ||
            !player.gameObject.activeInHierarchy || playerHealth == null || playerHealth.IsDead)
        {
            outerRange.Reset();
            StopMovement();
            return;
        }

        Vector2 offset = (Vector2)player.position - body.position;
        // Fuera del radio exterior deja de perseguir (con histeresis para no oscilar en el borde).
        if (!outerRange.Update(offset.magnitude, outerRadius, outerExitMargin))
        {
            StopMovement();
            return;
        }

        float distance = Mathf.Max(0f, stoppingDistance);
        body.linearVelocity = offset.sqrMagnitude <= distance * distance
            ? Vector2.zero
            : offset.normalized * (Mathf.Max(0f, chaseSpeed) * (effects != null ? effects.SpeedFactor : 1f));
    }

    private void StopMovement()
    {
        if (body != null)
            body.linearVelocity = Vector2.zero;
    }

    private void OnDisable()
    {
        StopMovement();
    }
}
