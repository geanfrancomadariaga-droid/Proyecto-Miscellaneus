using UnityEngine;

/// <summary>
/// Mientras el personaje esta ralentizado (por cualquier fuente), su sprite se tine de azul
/// claro; al terminar recupera su color. Solo cambia SpriteRenderer.color: sin materiales nuevos.
/// Ningun otro componente tine el sprite del jugador, asi que guardar y devolver el color es seguro.
/// </summary>
[DisallowMultipleComponent]
public sealed class SlowTint : MonoBehaviour
{
    [SerializeField] private SpriteRenderer target;
    [SerializeField] private PotionCombatEffects effects;
    [SerializeField] private Color slowColor = new Color(.6f, .85f, 1f);

    private Color originalColor;

    public bool IsTinted { get; private set; }

    private void OnEnable()
    {
        if (target == null || effects == null)
        {
            Debug.LogError("SlowTint: asigna Target y Effects en el Inspector. El componente se desactivara.", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        Refresh();
    }

    /// <summary>Aplica o quita el tinte segun el estado actual. Lo llama LateUpdate y las pruebas.</summary>
    public void Refresh()
    {
        bool slowed = effects != null && effects.IsSlowed;
        if (slowed && !IsTinted)
        {
            originalColor = target.color;
            target.color = slowColor;
            IsTinted = true;
        }
        else if (!slowed && IsTinted)
        {
            Restore();
        }
    }

    private void Restore()
    {
        if (target != null)
            target.color = originalColor;
        IsTinted = false;
    }

    private void OnDisable()
    {
        if (IsTinted)
            Restore();
    }
}
