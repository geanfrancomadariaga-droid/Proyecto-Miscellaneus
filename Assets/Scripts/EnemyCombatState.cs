using System;
using UnityEngine;

/// <summary>
/// Modo de combate del rival (GDD 7.1). Empieza en AtaqueConPociones; el primer golpe efectivo
/// del jugador lo pasa a DueloCercano. Con agresividad maxima (desde el 5.º ataque cercano
/// ejecutado) pasa a PersecucionFrenetica. Tras resetSeconds seguidos con el jugador fuera
/// del alcance cercano, la agresividad se reinicia y vuelve a AtaqueConPociones.
/// No ejecuta ataques ni movimiento: lo hacen el telegraph, el strike, la persecucion y el caster.
/// </summary>
[RequireComponent(typeof(Health))]
[DisallowMultipleComponent]
public sealed class EnemyCombatState : MonoBehaviour
{
    public enum Mode
    {
        AtaqueConPociones,
        DueloCercano,
        PersecucionFrenetica
    }

    [Tooltip("Asignar el PlayerMeleeAttack del Player antes de activar el componente.")]
    [SerializeField] private PlayerMeleeAttack playerAttack;

    [Header("Agresividad (GDD 7.1)")]
    [Tooltip("Alcance cercano, entre centros en XY.")]
    [SerializeField, Min(0.01f)] private float nearRadius = 1.2f;
    [Tooltip("Histeresis: sale del alcance cercano solo al superar radio + margen.")]
    [SerializeField, Min(0f)] private float nearExitMargin = .15f;
    [Tooltip("Segundos seguidos fuera del alcance cercano para reiniciar la agresividad.")]
    [SerializeField, Min(0f)] private float resetSeconds = 4.5f;
    [Tooltip("Ataques cercanos ejecutados para la agresividad maxima (persecucion frenetica).")]
    [SerializeField, Min(1)] private int frenzyAttacks = 5;
    [Tooltip("Espera tras el 1.º y el 2.º ataque.")]
    [SerializeField, Min(0f)] private float earlyCooldown = 1.8f;
    [Tooltip("Espera tras el 3.º y el 4.º ataque.")]
    [SerializeField, Min(0f)] private float midCooldown = 1.4f;
    [Tooltip("Espera desde el 5.º ataque.")]
    [SerializeField, Min(0f)] private float maxCooldown = 1.0f;

    // Visible en el Inspector en modo Debug, sin permitir configurar el estado inicial.
    private Mode currentState = Mode.AtaqueConPociones;
    private Health health;
    private PlayerMeleeAttack subscribedAttack;
    private readonly EnemyAggression aggression = new EnemyAggression();
    private readonly RangeWithHysteresis nearRange = new RangeWithHysteresis();

    public Mode CurrentState => currentState;
    public int MeleeAttacksExecuted => aggression.AttacksExecuted;
    public float SecondsOutsideNearRange => aggression.OutsideSeconds;
    public event Action<Mode> StateChanged;

    /// <summary>Espera tras el ataque cercano numero n (contado desde 1).</summary>
    public float CooldownAfterAttack(int attackNumber) =>
        EnemyAggression.CooldownAfter(attackNumber, earlyCooldown, midCooldown, maxCooldown);

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        subscribedAttack = playerAttack;
        if (subscribedAttack != null)
            subscribedAttack.HitConfirmed += OnHitConfirmed;
    }

    private void OnDisable()
    {
        // Conservar la fuente original permite retirar exactamente la suscripcion creada.
        if (subscribedAttack != null)
            subscribedAttack.HitConfirmed -= OnHitConfirmed;
        subscribedAttack = null;
    }

    private void Update()
    {
        // Tiempo escalado: en pausa (timeScale 0) el contador de 4,5 s no avanza.
        Advance(Time.deltaTime);
    }

    /// <summary>
    /// Cuenta el tiempo fuera del alcance cercano en DueloCercano y PersecucionFrenetica.
    /// Lo llama Update; las pruebas lo llaman directamente.
    /// </summary>
    public void Advance(float seconds)
    {
        if (!isActiveAndEnabled || currentState == Mode.AtaqueConPociones || health == null ||
            health.IsDead || playerAttack == null)
            return;

        float distance = Vector2.Distance(transform.position, playerAttack.transform.position);
        bool near = nearRange.Update(distance, nearRadius, nearExitMargin);
        if (aggression.Tick(seconds, near, resetSeconds))
            SetMode(Mode.AtaqueConPociones); // Reinicio: vuelve a lanzar pociones.
    }

    /// <summary>
    /// Un ataque cercano se ejecuto (al terminar su aviso), aunque fallara. Con el ataque
    /// numero frenzyAttacks, DueloCercano pasa a PersecucionFrenetica.
    /// </summary>
    public void RegisterMeleeAttack()
    {
        if (!isActiveAndEnabled || currentState == Mode.AtaqueConPociones)
            return;
        aggression.RecordAttack();
        if (currentState == Mode.DueloCercano && aggression.AttacksExecuted >= frenzyAttacks)
            SetMode(Mode.PersecucionFrenetica);
    }

    private void OnHitConfirmed(Health target)
    {
        if (!isActiveAndEnabled || health == null || target != health || health.IsDead ||
            currentState != Mode.AtaqueConPociones)
            return;

        SetMode(Mode.DueloCercano);
    }

    private void SetMode(Mode mode)
    {
        if (mode == Mode.AtaqueConPociones || currentState == Mode.AtaqueConPociones)
        {
            // Empieza o termina el combate cercano: agresividad y alcance desde cero.
            aggression.Reset();
            nearRange.Reset();
        }
        currentState = mode;
        StateChanged?.Invoke(currentState);
    }
}
