using System;

/// <summary>
/// Cuenta cuantas letras de un texto ya se ven en el efecto maquina de escribir.
/// Clase C# normal: no sabe nada de Unity; quien la usa le pasa el tiempo transcurrido.
/// </summary>
public sealed class TypewriterReveal
{
    private float elapsed;

    public TypewriterReveal(float charactersPerSecond)
    {
        CharactersPerSecond = charactersPerSecond;
    }

    /// <summary>Letras por segundo. Con 0 o menos, el texto aparece entero de golpe.</summary>
    public float CharactersPerSecond { get; set; }

    public string Text { get; private set; } = string.Empty;
    public int VisibleCount { get; private set; }
    public bool IsComplete => VisibleCount >= Text.Length;

    /// <summary>Empieza a escribir un texto nuevo desde la primera letra.</summary>
    public void Begin(string text)
    {
        Text = text ?? string.Empty;
        elapsed = 0f;
        VisibleCount = 0;
        if (CharactersPerSecond <= 0f)
            Complete();
    }

    /// <summary>Avanza el tiempo y devuelve cuantas letras nuevas aparecieron (para el sonido).</summary>
    public int Advance(float seconds)
    {
        if (IsComplete)
            return 0;
        if (CharactersPerSecond <= 0f)
            return Complete();

        elapsed += Math.Max(0f, seconds);
        int target = Math.Min(Text.Length, (int)(elapsed * CharactersPerSecond));
        int added = Math.Max(0, target - VisibleCount);
        VisibleCount += added;
        return added;
    }

    /// <summary>Muestra todo el texto ya. Devuelve cuantas letras faltaban.</summary>
    public int Complete()
    {
        int added = Text.Length - VisibleCount;
        VisibleCount = Text.Length;
        return added;
    }
}
