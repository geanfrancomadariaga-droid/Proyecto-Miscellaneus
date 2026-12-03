using UnityEngine;

/// <summary>
/// Persigue en DueloCercano y en PersecucionFrenetica (en frenesi, mas rapido) mientras el
/// jugador siga dentro del radio exterior; fuera de el deja de perseguir. No decide estados ni
/// aplica dano. Desviacion del GDD tras la prueba manual: en DueloCercano un rival quieto se
/// sentia como un fallo.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(EnemyCombatState))]
[RequireComponent(typeof(EnemyMeleeTelegraph))]
[DisallowMultipleComponent]
public sealed class EnemyChaseMovement : MonoBehaviour
{
    [Tooltip("Transform del Player que contiene Health, o de uno de sus hijos.")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float chaseSpeed = 2f;
    [Tooltip("Multiplicador de velocidad en PersecucionFrenetica.")]
    [SerializeField, Min(0f)] private float frenzySpeedMultiplier = 1.5f;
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
            combatState.CurrentState == EnemyCombatState.Mode.AtaqueConPociones ||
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
            : offset.normalized * (Speed * (effects != null ? effects.SpeedFactor : 1f));
        // Pasos del rival mientras persigue, mas bajos que los del jugador (0,5).
        // En pausa FixedUpdate no corre: SoundEffects silencia el bucle mientras timeScale sea 0.
        if (body.linearVelocity.sqrMagnitude > 0f)
            SoundEffects.StartLoop(this, SoundEffect.Caminata, .5f);
        else
            SoundEffects.StopLoop(this);
    }

    // Velocidad normal en DueloCercano; en PersecucionFrenetica, multiplicada (x1,5).
    private float Speed => Mathf.Max(0f, chaseSpeed) *
        (combatState.CurrentState == EnemyCombatState.Mode.PersecucionFrenetica
            ? Mathf.Max(0f, frenzySpeedMultiplier) : 1f);

    private void StopMovement()
    {
        if (body != null)
            body.linearVelocity = Vector2.zero;
        SoundEffects.StopLoop(this);
    }

    private void OnDisable()
    {
        StopMovement();
    }
}
