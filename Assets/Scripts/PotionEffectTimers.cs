using System;

/// <summary>Vencimientos en segundos de combate. Una nueva dosis sustituye su vencimiento.</summary>
public sealed class PotionEffectTimers
{
    // Ralentizacion de la bomba de Escarcha del jugador: 75 % de velocidad durante 1,5 s.
    public const float PlayerFrostSlowFactor = 0.75f;
    public const float PlayerFrostSlowSeconds = 1.5f;

    private double fireUntil, protectionUntil, slowUntil;
    // Factor de la ralentizacion activa: la ultima dosis lo sustituye junto con su vencimiento.
    private float slowFactor = PlayerFrostSlowFactor;

    public bool HasFire(double now) => now < fireUntil;
    public bool IsProtected(double now) => now < protectionUntil;
    public float SpeedFactor(double now) => now < slowUntil ? slowFactor : 1f;

    public void Apply(PotionFormula formula, double now)
    {
        if (formula == null) return;
        if (formula.Base == PotionBase.Vial && formula.Effect == PotionEffect.Fuego)
            fireUntil = now + PotionEffectDuration.For(formula, 5f);
        else if (formula.Effect == PotionEffect.Escarcha)
        {
            if (formula.Base == PotionBase.Vial)
                protectionUntil = now + PotionEffectDuration.For(formula, 5f);
            else
                ApplySlow(PlayerFrostSlowFactor, PotionEffectDuration.For(formula, PlayerFrostSlowSeconds), now);
        }
    }

    /// <summary>
    /// Ralentiza con un factor y una duracion propios (la Escarcha del rival usa los suyos).
    /// La proteccion del Vial de Escarcha la bloquea. Devuelve true si se aplico.
    /// </summary>
    public bool ApplySlow(float factor, float seconds, double now)
    {
        if (IsProtected(now) || seconds <= 0f)
            return false;
        slowFactor = Math.Max(0f, Math.Min(1f, factor));
        slowUntil = now + seconds;
        return true;
    }

    public int MeleeDamage(int baseDamage, double now)
    {
        // Techo de 3d/2 con enteros: 5 se convierte en 8. long evita desbordamientos.
        return HasFire(now) ? (int)Math.Min(int.MaxValue, (3L * baseDamage + 1) / 2) : baseDamage;
    }

    public void Clear()
    {
        fireUntil = protectionUntil = slowUntil = 0;
        slowFactor = PlayerFrostSlowFactor;
    }
}
