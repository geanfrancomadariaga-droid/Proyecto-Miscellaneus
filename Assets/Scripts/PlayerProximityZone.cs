using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Informa si el cuerpo del jugador esta dentro de esta zona. No decide nada:
/// la Tienda, los duelos o la UI escuchan Changed y aplican sus propias reglas.
/// Colocar junto a un Collider2D con Is Trigger activado. Igual que IngredientPickup,
/// el jugador se reconoce por PlayerIngredientInventory y necesita un Rigidbody2D simulado.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerProximityZone : MonoBehaviour
{
    // Collider desactivado o destruido: ya no cuenta como contacto.
    private static readonly Predicate<Collider2D> IsGone = contact => contact == null || !contact.isActiveAndEnabled;

    private readonly HashSet<Collider2D> contacts = new HashSet<Collider2D>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private Collider2D zoneCollider;

    public bool PlayerInside { get; private set; }

    /// <summary>Se lanza solo cuando PlayerInside cambia de verdad.</summary>
    public event Action Changed;

    private void OnEnable()
    {
        zoneCollider = GetComponent<Collider2D>();
        if (zoneCollider == null || !zoneCollider.isTrigger)
        {
            Debug.LogError("PlayerProximityZone: necesita un Collider2D con Is Trigger activado " +
                "en el mismo objeto. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        // Mientras estaba deshabilitado se ignoraron las entradas, y Unity no las repite:
        // se recuperan los cuerpos que ya se solapan, respetando la matriz de capas.
        var filter = new ContactFilter2D();
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        overlaps.Clear();
        zoneCollider.Overlap(filter, overlaps);
        foreach (Collider2D overlap in overlaps)
        {
            if (IsPlayerBody(overlap))
                contacts.Add(overlap);
        }
        overlaps.Clear();
        Refresh();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Unity puede enviar eventos de trigger a MonoBehaviours deshabilitados.
        if (!isActiveAndEnabled || !IsPlayerBody(other))
            return;
        if (contacts.Add(other))
            Refresh();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!isActiveAndEnabled)
            return;
        if (contacts.Remove(other))
            Refresh();
    }

    private void Update()
    {
        // Unity no siempre envia OnTriggerExit2D si el collider del jugador se destruye
        // o se desactiva. Se revisa en Update (no en FixedUpdate) para que tambien
        // ocurra con Time.timeScale = 0. Sin contactos no hay nada que revisar.
        if (contacts.Count > 0 && contacts.RemoveWhere(IsGone) > 0)
            Refresh();
    }

    private void OnDisable()
    {
        contacts.Clear();
        Refresh();
    }

    // Solo cuenta el cuerpo del jugador: se ignoran otros objetos y cualquier trigger,
    // tambien los del propio jugador (por ejemplo, un area de ataque).
    private static bool IsPlayerBody(Collider2D other) =>
        other != null && !other.isTrigger && other.GetComponentInParent<PlayerIngredientInventory>() != null;

    private void Refresh()
    {
        bool inside = contacts.Count > 0;
        if (inside == PlayerInside)
            return;

        PlayerInside = inside;
        Changed?.Invoke();
    }
}
