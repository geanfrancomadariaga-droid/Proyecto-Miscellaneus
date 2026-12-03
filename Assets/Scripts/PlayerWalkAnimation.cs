using UnityEngine;

/// <summary>
/// Animacion de caminata del jugador en 4 direcciones, sin Animator: cambia el sprite del
/// SpriteRenderer. La direccion la elige WalkFacing (eje dominante, empate = lateral, con margen).
/// Moviendose: recorre los fotogramas de esa direccion a framesPerSecond con tiempo escalado
/// (en pausa se congela). Quieto: fotograma 0 de la ULTIMA direccion (o el sprite de reposo).
/// Al empezar mira al frente. Solo toca el sprite: el color sigue siendo de SlowTint.
/// Si una lista esta vacia se usa la de frente.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerWalkAnimation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer target;
    [SerializeField] private PlayerController controller;
    [Tooltip("Caminata mirando al frente (abajo). Obligatoria.")]
    [SerializeField] private Sprite[] front = new Sprite[0];
    [Tooltip("De espaldas (arriba), derecha e izquierda. Vacias = se usa la de frente.")]
    [SerializeField] private Sprite[] up = new Sprite[0];
    [SerializeField] private Sprite[] left = new Sprite[0];
    [SerializeField] private Sprite[] right = new Sprite[0];
    [Tooltip("Opcional: sprite quieto. Vacio = fotograma 0 de la ultima direccion.")]
    [SerializeField] private Sprite idle;
    [SerializeField, Min(0.1f)] private float framesPerSecond = 8f;
    [Tooltip("Margen para no cambiar entre lateral y vertical con el joystick casi en diagonal.")]
    [SerializeField, Range(0f, 0.5f)] private float directionMargin = 0.15f;

    private float elapsed;

    /// <summary>Fotograma que se muestra (0 en reposo).</summary>
    public int CurrentFrame { get; private set; }
    public bool IsWalking { get; private set; }
    /// <summary>Direccion a la que mira; al empezar, al frente.</summary>
    public WalkFacing.Facing Facing { get; private set; } = WalkFacing.Facing.Front;

    private void OnEnable()
    {
        if (target == null || controller == null || front == null || front.Length == 0)
        {
            Debug.LogError("PlayerWalkAnimation: asigna Target, Controller y los fotogramas de Front en el " +
                "Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }
        elapsed = 0f;
        Advance(0f);
    }

    private void Update()
    {
        // Tiempo escalado: con el juego en pausa (timeScale 0) la animacion se congela.
        Advance(Time.deltaTime);
    }

    /// <summary>Avanza la animacion. Lo llama Update; las pruebas lo llaman directamente.</summary>
    public void Advance(float seconds)
    {
        if (target == null || controller == null)
            return;
        Vector2 input = controller.MovementInput;
        IsWalking = controller.isActiveAndEnabled && input.sqrMagnitude > 0.0001f;
        if (!IsWalking)
        {
            // Quieto: fotograma 0 de la ultima direccion; la proxima caminata empieza desde el 0.
            elapsed = 0f;
            CurrentFrame = 0;
            target.sprite = idle != null ? idle : FramesFor(Facing)[0];
            return;
        }

        var facing = WalkFacing.Choose(input, Facing, directionMargin);
        if (facing != Facing)
        {
            Facing = facing;
            elapsed = 0f; // al girar empieza desde el primer fotograma de la nueva hoja
        }
        Sprite[] frames = FramesFor(Facing);
        elapsed += Mathf.Max(0f, seconds);
        CurrentFrame = (int)(elapsed * framesPerSecond) % frames.Length;
        target.sprite = frames[CurrentFrame];
    }

    private Sprite[] FramesFor(WalkFacing.Facing facing)
    {
        Sprite[] chosen;
        switch (facing)
        {
            case WalkFacing.Facing.Up: chosen = up; break;
            case WalkFacing.Facing.Right: chosen = right; break;
            case WalkFacing.Facing.Left: chosen = left; break;
            default: chosen = front; break;
        }
        return chosen != null && chosen.Length > 0 ? chosen : front;
    }
}
