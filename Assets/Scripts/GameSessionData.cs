/// <summary>
/// Datos de una partida que deben sobrevivir a los cambios de escena.
/// Clase C# normal: no es MonoBehaviour ni guarda referencias a objetos de escena.
/// Nace vacia; las cargas iniciales son una decision abierta.
/// </summary>
public sealed class GameSessionData
{
    public IngredientInventory Inventory { get; } = new IngredientInventory();

    // Una reserva por elemento, organizadas igual que en EquippedPotionCharges.
    public ElementPotionSlot FireSlot { get; } = new ElementPotionSlot(PotionEffect.Fuego);
    public ElementPotionSlot FrostSlot { get; } = new ElementPotionSlot(PotionEffect.Escarcha);
    public ElementPotionSlot SapSlot { get; } = new ElementPotionSlot(PotionEffect.Savia);

    /// <summary>Reserva del elemento; null si el elemento es desconocido.</summary>
    public ElementPotionSlot GetSlot(PotionEffect element)
    {
        switch (element)
        {
            case PotionEffect.Fuego: return FireSlot;
            case PotionEffect.Escarcha: return FrostSlot;
            case PotionEffect.Savia: return SapSlot;
            default: return null;
        }
    }
}
