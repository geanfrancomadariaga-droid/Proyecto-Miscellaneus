using UnityEngine;

/// <summary>
/// Conserva la vida del jugador entre escenas a traves de GameSession.
/// Nunca cura: solo puede bajar la vida hasta el valor guardado.
/// </summary>
[RequireComponent(typeof(Health)), DisallowMultipleComponent]
public sealed class PlayerHealthSessionSync : MonoBehaviour
{
    private Health health;
    // Partida capturada en Awake; solo se escribe en ella, nunca en otra.
    private GameSessionData session;
    // Solo se guarda despues de aplicar en Start; antes, la vida maxima de Awake
    // sobrescribiria el valor guardado y curaria al jugador.
    private bool canSave;

    private void Awake()
    {
        health = GetComponent<Health>();
        // La sesion se lee solo aqui. Si la partida se crea despues, no se detecta.
        session = GameSession.Current;
    }

    private void Start()
    {
        // Start se ejecuta despues de todos los Awake del objeto, asi que
        // Health.Awake ya puso la vida al maximo.
        if (session == null)
            return;

        int? saved = session.PlayerHealth;
        if (!saved.HasValue)
        {
            canSave = true;
            return;
        }

        if (saved.Value <= 0)
        {
            // La derrota entre escenas es una decision abierta: no se aplica ni se sobrescribe.
            Debug.LogWarning("PlayerHealthSessionSync: la vida guardada es 0 o menor; no se aplica.", this);
            return;
        }

        // Limitar al maximo y bajar solo si hace falta: entrar en otra escena nunca cura.
        int target = Mathf.Min(saved.Value, health.MaxHealth);
        int damage = health.CurrentHealth - target;
        if (damage > 0)
            health.TakeDamage(damage);
        canSave = true;
    }

    private void OnDisable()
    {
        // OnDisable tambien se ejecuta al destruir el objeto o descargar la escena.
        // Si se llamo a StartNew o End, la partida capturada ya no es la actual.
        if (!canSave || session == null || session != GameSession.Current)
            return;

        session.PlayerHealth = health.CurrentHealth;
    }
}
