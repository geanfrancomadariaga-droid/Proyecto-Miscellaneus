using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Entrega ingredientes a un inventario y desaparece solo si este los acepta.
/// Colocar junto a un Collider2D con Is Trigger activado. El jugador necesita
/// un Collider2D y un Rigidbody2D simulado (dinamico, sin gravedad).
/// El Rigidbody2D existente del jugador basta; no hace falta otro en el pickup.
/// Las capas de ambos colliders deben permitir el contacto y sus callbacks.
/// Con Renewable y Respawn Seconds > 0, al recogerlo se oculta y reaparece pasado ese tiempo;
/// con partida, el momento de reaparecer se guarda en ella por Point Id.
/// </summary>
[DisallowMultipleComponent]
public sealed class IngredientPickup : MonoBehaviour
{
    [Tooltip("Ingrediente que se entrega al inventario del jugador.")]
    [SerializeField] private PotionEffect ingredient = PotionEffect.Fuego;

    [Tooltip("Cantidad positiva que se entrega si el inventario la acepta.")]
    [SerializeField, Min(1)] private int amount = 1;

    private bool collected;
    [Tooltip("En preparación, volver a entrar permite recolectar otra unidad.")]
    [SerializeField] private bool renewable;
    [Tooltip("Con Renewable: segundos hasta que reaparece tras recogerlo. 0 = se recoge otra vez al volver a entrar.")]
    [SerializeField, Min(0f)] private float respawnSeconds;
    [Tooltip("Identificador estable del punto (su nombre). La partida guarda con él cuándo reaparece.")]
    [SerializeField] private string pointId;

    private readonly HashSet<Collider2D> contacts = new HashSet<Collider2D>();
    // Partida capturada en Awake; solo se escribe en ella si sigue siendo la actual.
    private GameSessionData session;
    private bool hidden;
    private float availableAt;

    public PotionEffect Ingredient => ingredient;
    public string PointId => pointId;
    /// <summary>False mientras espera para reaparecer.</summary>
    public bool IsAvailable => !hidden;

    private bool UsesRespawn => renewable && respawnSeconds > 0f;

    private void Awake()
    {
        session = GameSession.Current;
    }

    private void OnEnable()
    {
        // Al cargar la escena (por ejemplo, al volver de la Tienda) o al activarse la Savia,
        // se recupera el temporizador de la partida. El reloj es Time.time: se detiene en pausa.
        if (UsesRespawn && session != null && session.TryGetIngredientRespawn(pointId, out float at))
            Hide(at, save: false);
        if (hidden && Time.time >= availableAt)
            Show();
    }

    private void Update()
    {
        if (hidden && Time.time >= availableAt)
            Show();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Unity puede enviar eventos de trigger a MonoBehaviours deshabilitados.
        if (!isActiveAndEnabled || hidden || other == null)
            return;

        PlayerIngredientInventory inventory = other.GetComponentInParent<PlayerIngredientInventory>();
        if (inventory == null) return;
        if (renewable) contacts.Add(other);
        if (collected || !inventory.TryAdd(ingredient, amount))
            return;

        // Destroy es diferido: bloquear otros contactos desde este mismo momento.
        collected = true;
        SoundEffects.Play(SoundEffect.ObtenerObjeto);
        if (UsesRespawn) Hide(Time.time + respawnSeconds, save: true);
        else if (!renewable) Destroy(gameObject);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (renewable && contacts.Remove(other) && contacts.Count == 0)
            collected = false;
    }

    private void OnDisable()
    {
        contacts.Clear();
        if (renewable) collected = false;
    }

    // Se ocultan el sprite y el trigger, no el objeto: la Savia se activa con SetActive.
    private void Hide(float until, bool save)
    {
        hidden = true;
        availableAt = until;
        contacts.Clear();
        collected = false;
        SetVisible(false);
        if (save && session != null && session == GameSession.Current)
            session.SetIngredientRespawn(pointId, until);
    }

    private void Show()
    {
        hidden = false;
        SetVisible(true);
        if (session != null && session == GameSession.Current)
            session.ClearIngredientRespawn(pointId);
    }

    private void SetVisible(bool visible)
    {
        if (TryGetComponent(out SpriteRenderer sprite))
            sprite.enabled = visible;
        foreach (var area in GetComponents<Collider2D>())
            area.enabled = visible;
    }
}
