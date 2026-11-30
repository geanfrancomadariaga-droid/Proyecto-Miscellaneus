using UnityEngine;
using UnityEngine.UI;

/// <summary>Muestra las cargas de las tres reservas mediante consultas; no consume ni selecciona.</summary>
[DisallowMultipleComponent]
public sealed class PotionChargesHUD : MonoBehaviour
{
    [SerializeField] private EquippedPotionCharges charges;
    [SerializeField] private Text fireText;
    [SerializeField] private Text frostText;
    [SerializeField] private Text sapText;

    // Cache solo de presentacion, por elemento (Fuego, Escarcha, Savia).
    private readonly Text[] shownLabel = new Text[3];
    private readonly PotionFormula[] shownFormula = new PotionFormula[3];
    private readonly int[] shownAmount = new int[3];

    private void OnEnable()
    {
        // Las cargas nunca son negativas: -1 obliga a presentar el valor actual.
        for (int i = 0; i < shownAmount.Length; i++) shownAmount[i] = -1;
        RefreshPresentation();
    }

    // Consulta cada fotograma, como IngredientInventoryHUD, pero solo escribe si algo cambio.
    private void Update() => RefreshPresentation();

    private void RefreshPresentation()
    {
        Show(fireText, PotionEffect.Fuego);
        Show(frostText, PotionEffect.Escarcha);
        Show(sapText, PotionEffect.Savia);
    }

    private void Show(Text label, PotionEffect element)
    {
        int i = (int)element;
        if (label == null)
        {
            shownLabel[i] = null;
            shownAmount[i] = -1;
            return;
        }

        int amount = charges != null ? charges.GetCharges(element) : 0;
        PotionFormula formula = charges != null ? charges.GetActiveFormula(element) : null;
        if (label == shownLabel[i] && amount == shownAmount[i] && formula == shownFormula[i])
            return;

        label.text = Describe(element, formula, amount);
        shownLabel[i] = label;
        shownFormula[i] = formula;
        shownAmount[i] = amount;
    }

    /// <summary>"Bomba · Fuego: 5", "Vial · Escarcha Doble: 2" o "Savia: 0" si la reserva esta vacia.</summary>
    public static string Describe(PotionEffect element, PotionFormula formula, int amount)
    {
        if (amount <= 0 || formula == null)
            return $"{element}: 0";

        string modifier = formula.Modifier == PotionModifier.Doble ? " Doble" : "";
        return $"{formula.Base} · {formula.Effect}{modifier}: {amount}";
    }
}
