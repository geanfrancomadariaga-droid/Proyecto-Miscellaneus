using UnityEngine;
using UnityEngine.UI;

/// <summary>Conecta la UI provisional con el servicio; no administra ingredientes ni cargas.</summary>
[DisallowMultipleComponent]
public sealed class PotionCraftingController : MonoBehaviour
{
    [SerializeField] private PlayerIngredientInventory inventory;
    [SerializeField] private EquippedPotionCharges equipment;
    [Tooltip("Opcional: muestra el resultado de la ultima solicitud.")]
    [SerializeField] private Text resultText;
    [Tooltip("Opcional: muestra los tres bloques seleccionados.")]
    [SerializeField] private Text selectionText;
    [Tooltip("Opcional en escenas sin secuencia de duelos.")]
    [SerializeField] private DuelSequenceController sequence;
    public event System.Action<PotionFormula> Crafted;

    internal bool IsLinkedTo(DuelSequenceController owner) => sequence == owner;

    private readonly PotionCraftingService service = new PotionCraftingService();
    private readonly PotionFormulaSelection selection = new PotionFormulaSelection();
    private static readonly PotionFormula FireBomb = new PotionFormula(
        PotionBase.Bomba, PotionEffect.Fuego, PotionModifier.Ninguno);

    // Partida capturada en Awake, como los adaptadores. Solo se usa sin sequence (Alquimia):
    // con sequence, las reglas y el registro siguen pasando por DuelSequenceController.
    private GameSessionData session;

    // En el Bosque no hay UI de elaboracion: con SampleScene abierta sola, en Play, se usa desde
    // el menu del componente en el Inspector. Consume un Fuego como cualquier elaboracion.
    /// <summary>Enlazar una sola vez a Button.onClick. Cada llamada solicita una carga.</summary>
    [ContextMenu("Elaborar bomba de fuego")]
    public void CraftFireBomb()
    {
        CraftFormula(FireBomb);
    }

    private void Awake()
    {
        // La sesion se lee solo aqui. Si la partida se crea despues, no se detecta.
        session = GameSession.Current;
    }

    private void OnEnable() => UpdateSelectionText();

    // Con sequence, sus reglas; sin sequence, las de la partida; sin ninguna, todo permitido (como siempre).
    private bool UsesSessionRules => sequence == null && session != null;
    private bool HasRules => sequence != null || session != null;

    private bool AllowsCraft(PotionFormula formula)
    {
        if (sequence != null) return sequence.AllowsCraft(formula);
        if (session != null) return session.Phase == DuelPhase.Preparation && session.Progression.Allows(formula);
        return true;
    }

    private DuelPhase RulesPhase => sequence != null ? sequence.Phase : session.Phase;

    public void NextBase()
    {
        selection.TrySetBase(selection.SelectedBase == PotionBase.Bomba
            ? PotionBase.Vial : PotionBase.Bomba);
        UpdateSelectionText();
    }

    public void NextEffect()
    {
        switch (selection.SelectedEffect)
        {
            case PotionEffect.Fuego: selection.TrySetEffect(PotionEffect.Escarcha); break;
            case PotionEffect.Escarcha: selection.TrySetEffect(PotionEffect.Savia); break;
            default: selection.TrySetEffect(PotionEffect.Fuego); break;
        }
        UpdateSelectionText();
    }

    public void ToggleModifier()
    {
        if (sequence != null && !sequence.DoubleUnlocked) return;
        // En Alquimia ningun DuelFlowUI desactiva el boton: se explica por que no cambia.
        if (UsesSessionRules && !session.Progression.DoubleUnlocked)
        {
            if (resultText != null) resultText.text = "La bruja todavía no ha desbloqueado Doble.";
            return;
        }
        selection.TrySetModifier(selection.SelectedModifier == PotionModifier.Ninguno
            ? PotionModifier.Doble : PotionModifier.Ninguno);
        UpdateSelectionText();
    }

    public void CraftSelectedFormula()
    {
        if (!selection.TryGetFormula(out PotionFormula formula))
        {
            ShowResult(PotionCraftingResult.InvalidFormula, null);
            return;
        }
        CraftFormula(formula);
    }

    private void UpdateSelectionText()
    {
        if (selectionText == null) return;
        string blocks = $"{selection.SelectedBase} + {selection.SelectedEffect} + {selection.SelectedModifier}";
        if (HasRules && selection.SelectedModifier == PotionModifier.Doble &&
            selection.TryGetFormula(out var formula))
            blocks += $" · Duración ×{PotionEffectDuration.For(formula, 1f):0}";
        selectionText.text = blocks;
    }

    private void CraftFormula(PotionFormula formula)
    {
        if (HasRules && !AllowsCraft(formula))
        {
            if (resultText != null)
                resultText.text = RulesPhase == DuelPhase.Preparation
                    ? "La bruja todavía no ha desbloqueado esta fórmula."
                    : "Elabora durante la preparación.";
            return;
        }
        bool crafted = service.TryCraft(formula, inventory, equipment, out PotionCraftingResult result);
        ShowResult(result, formula);
        if (!crafted) return;
        // En el Bosque, DuelSequenceController escucha Crafted y registra la elaboracion.
        Crafted?.Invoke(formula);
        // En Alquimia no hay secuencia: se registra en la partida, solo si sigue siendo la actual.
        if (UsesSessionRules && session == GameSession.Current)
            session.Progression.RecordCraft(formula);
    }

    // Una reserva solo admite una fórmula. La retirada exige una acción explícita
    // y nunca cuenta como elaboración ni consume ingredientes.
    public void RemoveOneConflictingCharge()
    {
        if (!HasRules || equipment == null || !selection.TryGetFormula(out var desired) ||
            !AllowsCraft(desired)) return;
        var current = equipment.GetActiveFormula(desired.Effect);
        if (current == null || current == desired)
        {
            if (resultText != null) resultText.text = "La reserva es compatible.";
            return;
        }
        if (equipment.TryConsume(current) && resultText != null)
            resultText.text = $"Retirada 1 carga de {current.Effect}. Quedan {equipment.GetCharges(current.Effect)}.";
    }

    private void ShowResult(PotionCraftingResult result, PotionFormula formula)
    {
        // La comparacion de Unity tambien reconoce un Text destruido.
        if (resultText != null)
            resultText.text = GetMessage(result, formula);
    }

    private static string GetMessage(PotionCraftingResult result, PotionFormula formula)
    {
        switch (result)
        {
            case PotionCraftingResult.Success:
                string modifier = formula.Modifier == PotionModifier.Ninguno
                    ? "" : $" + {formula.Modifier}";
                string prepared = formula.Base == PotionBase.Bomba ? "preparada" : "preparado";
                return $"{formula.Base} de {formula.Effect}{modifier} {prepared} (+1)";
            case PotionCraftingResult.MissingDependency:
                return "Falta asignar el inventario o el equipamiento.";
            case PotionCraftingResult.InvalidFormula:
                return "La fórmula no es válida.";
            case PotionCraftingResult.InsufficientIngredients:
                return $"No tienes ingredientes de {formula.Effect}.";
            case PotionCraftingResult.IncompatibleFormula:
                return $"Ya hay otra fórmula de {formula.Effect} con cargas.";
            case PotionCraftingResult.ChargeAdditionRejected:
                return $"No se pudo añadir la carga de {formula.Effect}.";
            default:
                return "No se pudo elaborar la poción.";
        }
    }
}
