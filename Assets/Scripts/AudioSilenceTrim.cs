/// <summary>
/// Busca el tramo con sonido de unas muestras de audio, sin el silencio del principio y del final.
/// Los MP3 suelen traer unos milisegundos de silencio al empezar: en un bucle se oiria un hueco.
/// Funcion pura: solo lee el array.
/// </summary>
public static class AudioSilenceTrim
{
    /// <summary>
    /// Devuelve el primer y el ultimo frame (grupo de muestras de todos los canales) con sonido.
    /// Si todo es silencio, devuelve el clip entero (0 y frames - 1).
    /// </summary>
    public static (int first, int last) AudibleRange(float[] samples, int channels, float threshold)
    {
        if (samples == null || channels <= 0)
            return (0, -1);
        int frames = samples.Length / channels;
        int first = -1, last = -1;
        for (int frame = 0; frame < frames; frame++)
        {
            if (!IsAudible(samples, frame, channels, threshold))
                continue;
            if (first < 0) first = frame;
            last = frame;
        }
        return first < 0 ? (0, frames - 1) : (first, last);
    }

    private static bool IsAudible(float[] samples, int frame, int channels, float threshold)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            float value = samples[frame * channels + channel];
            if (value > threshold || value < -threshold)
                return true;
        }
        return false;
    }
}
