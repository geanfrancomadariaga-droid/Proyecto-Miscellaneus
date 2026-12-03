using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pociones del rival (GDD 7.2): Fuego, Escarcha y Savia. La decision esta en EnemyPotionDecision y las
/// fases en EnemyThrowCycle; este componente las conecta con la escena: lee la posicion del
/// jugador, dibuja el marcador y el proyectil, y aplica el impacto.
/// Al terminar el encuentro (muere el rival o el jugador, o la fase deja de ser Combat)
/// cancela todo, tambien un proyectil en vuelo: nunca hace dano despues.
/// </summary>
[RequireComponent(typeof(EnemyCombatState), typeof(Health))]
[DisallowMultipleComponent]
public sealed class EnemyPotionCaster : MonoBehaviour
{
    [Tooltip("Transform del Player.")]
    [SerializeField] private Transform player;
    [SerializeField] private Health playerHealth;
    [Tooltip("Opcional: sin secuencia (pruebas) no se comprueba la fase.")]
    [SerializeField] private DuelSequenceController sequence;
    [SerializeField] private EnemyDuelSettings settings = EnemyDuelSettings.ForDuel(1);
    [Header("Aspecto")]
    [Tooltip("Sprite del proyectil (el mismo que la bomba del jugador).")]
    [SerializeField] private Sprite projectileSprite;
    [SerializeField] private Color projectileColor = Color.white;
    [SerializeField, Min(0.01f)] private float projectileScale = .25f;
    [SerializeField] private Color fireColor = new Color(1f, .45f, .1f);
    [Tooltip("Azul cian: claramente distinto del Fuego.")]
    [SerializeField] private Color frostColor = new Color(.2f, .9f, 1f);
    [Tooltip("Verde: preparacion de la Savia sobre el propio rival.")]
    [SerializeField] private Color sapColor = new Color(.3f, 1f, .35f);
    [Tooltip("Orden dentro de la Sorting Layer del SpriteRenderer del rival.")]
    [SerializeField] private int sortingOrder = 15;

    // Alfa del marcador: semitransparente mientras sigue al jugador, solido al fijarse.
    private const float TrackingAlpha = .5f;
    private const float LockedAlpha = .9f;

    private readonly EnemyThrowCycle cycle = new EnemyThrowCycle();
    private readonly RangeWithHysteresis outerRange = new RangeWithHysteresis();
    private readonly List<Collider2D> hits = new List<Collider2D>();
    private EnemyCombatState combatState;
    private Health health;
    private float cooldownRemaining, frostCooldownRemaining, sapCooldownRemaining;
    private Vector2 launchOrigin;
    // Efectos del jugador: se buscan una vez por referencia (Escarcha y "ya ralentizado").
    private Health cachedPlayerHealth;
    private PotionCombatEffects playerEffects;
    // Efectos del propio rival: muestran la curacion de la Savia (opcional).
    private PotionCombatEffects ownEffects;

    private GameObject marker, projectile;
    private SpriteRenderer markerRenderer, projectileRenderer;

    // Texturas del marcador compartidas por todos los rivales: se crean una sola vez.
    private static Sprite dashedRing, solidRing;

    public EnemyDuelSettings Settings => settings;
    public EnemyThrowCycle.Stage Stage => cycle.Current;
    public float CooldownRemaining => cooldownRemaining;
    public float FrostCooldownRemaining => frostCooldownRemaining;
    public float SapCooldownRemaining => sapCooldownRemaining;
    /// <summary>Pocion de la accion en marcha (Fuego, Escarcha o Savia).</summary>
    public PotionEffect CurrentEffect => cycle.Effect;
    public Color MarkerColor => markerRenderer != null ? markerRenderer.color : Color.clear;
    public bool MarkerVisible => marker != null && marker.activeSelf;
    public float MarkerAlpha => markerRenderer != null ? markerRenderer.color.a : 0f;
    public Vector2 MarkerPosition => marker != null ? (Vector2)marker.transform.position : Vector2.zero;
    public bool MarkerLocked => markerRenderer != null && markerRenderer.sprite == solidRing;
    public bool ProjectileVisible => projectile != null && projectile.activeSelf;
    public Vector2 Target => cycle.Target;

    private void Awake()
    {
        combatState = GetComponent<EnemyCombatState>();
        health = GetComponent<Health>();
        ownEffects = GetComponent<PotionCombatEffects>();
        cycle.Launched += OnLaunched;
        cycle.Impacted += OnImpacted;
    }

    private void Update()
    {
        // Tiempo escalado: en pausa (timeScale 0) el lanzamiento se congela.
        Advance(Time.deltaTime);
    }

    /// <summary>Avanza la IA de pociones. Lo llama Update; las pruebas lo llaman directamente.</summary>
    public void Advance(float seconds)
    {
        if (!isActiveAndEnabled)
            return;
        if (!EncounterActive())
        {
            CancelAll();
            return;
        }
        // En pausa no se cancela nada: solo se congela (el tiempo no avanza).
        if (sequence != null && sequence.Phase == DuelPhase.Paused)
            return;

        seconds = Mathf.Max(0f, seconds);
        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - seconds);
        frostCooldownRemaining = Mathf.Max(0f, frostCooldownRemaining - seconds);
        sapCooldownRemaining = Mathf.Max(0f, sapCooldownRemaining - seconds);
        if (cachedPlayerHealth != playerHealth)
        {
            cachedPlayerHealth = playerHealth;
            playerEffects = playerHealth.GetComponent<PotionCombatEffects>();
        }
        Vector2 playerPosition = player.position;
        float distance = Vector2.Distance(transform.position, playerPosition);
        bool inRange = outerRange.Update(distance, settings.outerRadius, settings.outerExitMargin);
        EnemyCombatState.Mode mode = combatState.CurrentState;

        // Fuera de AtaqueConPociones se cancela lo que aun no se lanzo; lo lanzado sigue.
        // Asi tambien se interrumpe la Savia: un golpe efectivo del jugador pasa a DueloCercano.
        if (mode != EnemyCombatState.Mode.AtaqueConPociones && cycle.CancelPreparation())
            HideMarker();

        var context = new EnemyPotionContext
        {
            Mode = mode,
            PlayerInOuterRange = inRange,
            Busy = cycle.Current != EnemyThrowCycle.Stage.Idle,
            SharedCooldownRemaining = cooldownRemaining,
            PreparationSeconds = settings.PreparationSeconds,
            // Sin PotionCombatEffects en el jugador la Escarcha no tendria efecto: no se elige.
            FrostAvailable = settings.frostEnabled && playerEffects != null,
            FrostCooldownRemaining = frostCooldownRemaining,
            PlayerSlowed = playerEffects != null && playerEffects.IsSlowed,
            SapAvailable = settings.sapEnabled,
            HealthFraction = (float)health.CurrentHealth / health.MaxHealth,
            SapHealthThreshold = settings.sapHealthThreshold,
            SapCooldownRemaining = sapCooldownRemaining
        };
        EnemyPotionAction action = EnemyPotionDecision.Decide(context);
        if (action == EnemyPotionAction.Savia)
            // Savia: solo preparacion visible sobre el propio rival; al terminar, se cura.
            cycle.Begin(PotionEffect.Savia, transform.position, 0f, settings.sapPreparationSeconds, 0f);
        else if (action != EnemyPotionAction.Ninguna)
            cycle.Begin(action == EnemyPotionAction.Escarcha ? PotionEffect.Escarcha : PotionEffect.Fuego,
                playerPosition, settings.trackingSeconds, settings.warningSeconds, settings.flightSeconds);

        if (cycle.Effect != PotionEffect.Savia)
            cycle.Follow(playerPosition);
        cycle.Advance(seconds);
        Render();
    }

    // El encuentro sigue mientras ambos viven y la fase es Combat (o Paused, congelado).
    private bool EncounterActive()
    {
        if (health == null || health.IsDead || combatState == null || !combatState.isActiveAndEnabled ||
            player == null || !player.gameObject.activeInHierarchy ||
            playerHealth == null || playerHealth.IsDead || !playerHealth.isActiveAndEnabled)
            return false;
        return sequence == null ||
            (sequence.isActiveAndEnabled && (sequence.Phase == DuelPhase.Combat || sequence.Phase == DuelPhase.Paused));
    }

    private void OnLaunched()
    {
        // La Savia no se lanza ni usa el cooldown compartido.
        if (cycle.Effect == PotionEffect.Savia)
            return;
        // Los cooldowns cuentan de un lanzamiento al siguiente. El compartido, con las dos.
        cooldownRemaining = Mathf.Max(0f, settings.sharedCooldown);
        if (cycle.Effect == PotionEffect.Escarcha)
            frostCooldownRemaining = Mathf.Max(0f, settings.frostCooldown);
        launchOrigin = transform.position;
        SoundEffects.Play(SoundEffect.LanzarPocion);
    }

    private void OnImpacted()
    {
        HideMarker();
        HideProjectile();
        if (!EncounterActive())
            return;

        if (cycle.Effect == PotionEffect.Savia)
        {
            // +sapHeal sin pasar del maximo; el cooldown cuenta desde que cura.
            int amount = Mathf.Max(1, settings.sapHeal);
            if (ownEffects != null) ownEffects.Heal(amount);
            else health.Heal(amount);
            sapCooldownRemaining = Mathf.Max(0f, settings.sapCooldown);
            SoundEffects.Play(SoundEffect.ImpactoSavia);
            return;
        }

        // La bomba suena al caer, alcance o no al jugador.
        SoundEffects.Play(SoundEffects.ImpactFor(cycle.Effect));
        // Un solo impacto: solo si el jugador sigue dentro del area. Si salio, lo esquivo.
        Physics2D.SyncTransforms();
        if (!PotionAreaHit.Touches(playerHealth, cycle.Target, settings.areaRadius, hits))
            return;
        if (cycle.Effect == PotionEffect.Fuego)
            playerHealth.TakeDamage(Mathf.Max(1, settings.fireDamage));
        else if (cycle.Effect == PotionEffect.Escarcha && playerEffects != null)
            // Sin dano: ralentiza con los valores propios del rival (0,5 durante 2,5 s por
            // defecto). La proteccion del Vial de Escarcha lo bloquea.
            playerEffects.ApplySlow(settings.frostSlowFactor, settings.frostSlowSeconds);
    }

    /// <summary>Cancela todo, tambien un proyectil en vuelo, y oculta el marcador.</summary>
    public void CancelAll()
    {
        cycle.CancelAll();
        outerRange.Reset();
        HideMarker();
        HideProjectile();
    }

    private void Render()
    {
        if (cycle.Current == EnemyThrowCycle.Stage.Idle)
        {
            HideMarker();
            HideProjectile();
            return;
        }

        CreateVisualsIfNeeded();
        bool locked = cycle.Current != EnemyThrowCycle.Stage.Tracking;
        bool frost = cycle.Effect == PotionEffect.Escarcha;
        Color color = cycle.Effect == PotionEffect.Savia ? sapColor : frost ? frostColor : fireColor;
        color.a = locked ? LockedAlpha : TrackingAlpha;
        markerRenderer.sprite = locked ? solidRing : dashedRing;
        markerRenderer.color = color;
        float diameter = 2f * Mathf.Max(0.01f, settings.areaRadius);
        marker.transform.position = new Vector3(cycle.Target.x, cycle.Target.y, transform.position.z);
        marker.transform.localScale = new Vector3(diameter, diameter, 1f);
        marker.SetActive(true);

        bool flying = cycle.Current == EnemyThrowCycle.Stage.Flight;
        if (flying)
        {
            Vector2 position = Vector2.Lerp(launchOrigin, cycle.Target, cycle.FlightProgress);
            projectile.transform.position = new Vector3(position.x, position.y, transform.position.z);
            // El proyectil de Escarcha se tine de cian; el de Fuego conserva el color de la bomba.
            projectileRenderer.color = frost ? frostColor : projectileColor;
        }
        projectile.SetActive(flying);
    }

    private void HideMarker()
    {
        if (marker != null) marker.SetActive(false);
    }

    private void HideProjectile()
    {
        if (projectile != null) projectile.SetActive(false);
    }

    // Un marcador y un proyectil por rival, creados una vez y reutilizados en cada lanzamiento.
    private void CreateVisualsIfNeeded()
    {
        if (dashedRing == null) dashedRing = CreateRing("Enemy potion marker (tracking)", dashed: true);
        if (solidRing == null) solidRing = CreateRing("Enemy potion marker (locked)", dashed: false);

        SpriteRenderer enemySprite = GetComponent<SpriteRenderer>();
        int layer = enemySprite != null ? enemySprite.sortingLayerID : 0;
        if (marker == null)
        {
            // Objetos sin padre: el rival no arrastra el marcador fijado.
            marker = new GameObject("Enemy potion marker (runtime)") { hideFlags = HideFlags.DontSave };
            marker.SetActive(false);
            markerRenderer = marker.AddComponent<SpriteRenderer>();
        }
        if (projectile == null)
        {
            projectile = new GameObject("Enemy potion projectile (runtime)") { hideFlags = HideFlags.DontSave };
            projectile.SetActive(false);
            projectileRenderer = projectile.AddComponent<SpriteRenderer>();
        }
        markerRenderer.sortingLayerID = layer;
        markerRenderer.sortingOrder = sortingOrder;
        projectileRenderer.sprite = projectileSprite;
        projectileRenderer.color = projectileColor;
        projectileRenderer.sortingLayerID = layer;
        projectileRenderer.sortingOrder = sortingOrder + 1;
        projectile.transform.localScale = new Vector3(projectileScale, projectileScale, 1f);
        marker.layer = projectile.layer = gameObject.layer;
    }

    // Anillo blanco de 32 px (se tine con SpriteRenderer.color, sin materiales nuevos).
    // Discontinuo: solo el borde, a trozos. Solido: borde completo y relleno suave.
    private static Sprite CreateRing(string name, bool dashed)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        float center = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - center, dy = y - center;
            float distance = Mathf.Sqrt(dx * dx + dy * dy) / (size / 2f);
            bool edge = distance <= 1f && distance >= .82f;
            if (dashed && edge)
            {
                // 12 trozos alrededor del circulo, uno si y otro no.
                float angle = Mathf.Atan2(dy, dx) + Mathf.PI;
                edge = (int)(angle / (Mathf.PI * 2f) * 12f) % 2 == 0;
            }
            float alpha = edge ? 1f : (!dashed && distance < .82f ? .25f : 0f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size, 0,
            SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    private void OnDisable()
    {
        CancelAll();
        // Conservar el cooldown evita lanzar de inmediato al reactivar.
    }

    private void OnDestroy()
    {
        cycle.Launched -= OnLaunched;
        cycle.Impacted -= OnImpacted;
        if (marker != null) Destroy(marker);
        if (projectile != null) Destroy(projectile);
        // Las texturas compartidas no se destruyen: las usan los demas rivales.
    }
}
