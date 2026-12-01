/// <summary>
/// Dialogos de la bruja en la Tienda. Funcion pura: solo lee la partida y no cambia
/// ninguna regla. Las entregas (bases y runa Doble) son solo narrativas; el progreso
/// real sigue en DuelProgressionGate. Todos los textos estan aqui, en un solo sitio.
/// </summary>
public static class WitchDialogue
{
    // ---- Textos (editar aqui) ----

    public const string SinPartida = "La bruja te observa en silencio.";

    // Etapa 1: inicio de la partida, antes del duelo 1.
    public const string EntregaBases =
        "Bienvenido, aprendiz. Te entrego las dos bases: el Vial, que se bebe, y la Bomba, que se lanza.";
    public const string Gramatica =
        "Cada poción se escribe BASE → EFECTO → MODIFICADOR. Por ejemplo: Bomba + Fuego + Ninguno.";

    // Etapa 2: tras ganar el duelo 1.
    public const string SaviaDesbloqueada = "Has vencido al primer rival: ya puedes usar la Savia.";
    public const string SaviaCura =
        "La Savia cura: un Vial de Savia te cura a ti, pero una Bomba de Savia cura a quien alcance.";

    // Etapa 3: tras ganar el duelo 2.
    public const string EntregaDoble = "Dos rivales vencidos. Toma esta runa: Doble.";
    public const string DobleExplicacion =
        "Doble alarga al doble la duración del efecto. Solo sirve con Escarcha o con Vial + Fuego.";

    // Pistas: siempre la ultima linea. {0} es el numero del rival pendiente.
    public const string PistaPreparado = "Ya estás preparado. Vuelve al bosque y reta al rival {0}.";
    public const string PistaFaltaFuegoOEscarcha =
        "Primero necesitas ingredientes. Hay Fuego al noreste y Escarcha al noroeste del bosque.";
    public const string PistaFaltaSavia = "Te falta Savia. La encontrarás al sureste del bosque.";
    public const string PistaElaborarDuelo1 =
        "Ve a la mesa de alquimia y elabora cualquier poción antes de retar al rival 1.";
    public const string PistaElaborarDuelo2 =
        "Ve a la mesa de alquimia y elabora una poción de Savia antes de retar al rival 2.";
    public const string PistaElaborarDuelo3 =
        "Ve a la mesa de alquimia y elabora una poción con Doble (Escarcha, o Vial + Fuego) antes de retar al rival 3.";

    // ---- Seleccion ----

    /// <summary>
    /// Lineas del dialogo para la partida: primero las de la etapa y al final una pista.
    /// Sin partida devuelve una sola linea. Siempre devuelve un array nuevo con al menos una linea.
    /// </summary>
    public static string[] LinesFor(GameSessionData session)
    {
        if (session == null)
            return new[] { SinPartida };

        int stage = StageOf(session.Progression);
        string hint = HintFor(session, stage);
        switch (stage)
        {
            case 1: return new[] { EntregaBases, Gramatica, hint };
            case 2: return new[] { SaviaDesbloqueada, SaviaCura, hint };
            default: return new[] { EntregaDoble, DobleExplicacion, hint };
        }
    }

    /// <summary>
    /// Lineas de esta visita: la primera vez en la etapa, todo el dialogo; despues, solo la
    /// pista final, calculada con la situacion actual. No marca nada: solo lee la partida.
    /// </summary>
    public static string[] LinesForVisit(GameSessionData session)
    {
        string[] all = LinesFor(session);
        if (session == null || !session.HasSeenWitchStage(StageOf(session.Progression)))
            return all;
        // La pista es siempre la ultima linea de LinesFor (lo comprueban las pruebas).
        return new[] { all[all.Length - 1] };
    }

    /// <summary>Etapa segun los desbloqueos: 1 antes del duelo 1, 2 tras ganarlo, 3 tras el duelo 2.
    /// Coincide con el numero del rival pendiente.</summary>
    public static int StageOf(DuelProgressionGate progression)
    {
        if (progression.DoubleUnlocked) return 3;
        if (progression.SapUnlocked) return 2;
        return 1;
    }

    private static string HintFor(GameSessionData session, int stage)
    {
        if (session.Progression.Prepared)
            return string.Format(PistaPreparado, stage);

        // Elaborar consume una unidad del efecto (PotionCraftingService). Duelo 2 exige Savia;
        // duelo 3 exige Doble, que solo es valido con Escarcha o con Vial + Fuego.
        IngredientInventory inventory = session.Inventory;
        bool hasFireOrFrost = inventory.GetQuantity(PotionEffect.Fuego) > 0 ||
            inventory.GetQuantity(PotionEffect.Escarcha) > 0;
        switch (stage)
        {
            case 1: return hasFireOrFrost ? PistaElaborarDuelo1 : PistaFaltaFuegoOEscarcha;
            case 2: return inventory.GetQuantity(PotionEffect.Savia) > 0 ? PistaElaborarDuelo2 : PistaFaltaSavia;
            default: return hasFireOrFrost ? PistaElaborarDuelo3 : PistaFaltaFuegoOEscarcha;
        }
    }
}
