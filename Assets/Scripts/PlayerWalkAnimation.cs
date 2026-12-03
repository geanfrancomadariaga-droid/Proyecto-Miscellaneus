using UnityEngine;

/// <summary>
/// Animacion de caminata del jugador sin Animator: cambia el sprite del SpriteRenderer.
/// Quieto: sprite de reposo (o el fotograma 0). Moviendose: recorre los fotogramas a
/// framesPerSecond con tiempo escalado (en pausa se congela). Solo toca el sprite: el color
/// sigue siendo de SlowTint. Las listas de arriba, izquierda y derecha son opcionales: si estan
/// vacias se usa la de frente.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerWalkAnimation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer target;
    [SerializeField] private PlayerController controller;
    [Tooltip("Caminata mirando al frente (abajo). Obligatoria.")]
    [SerializeField] private Sprite[] front = new Sprite[0];
    [Tooltip("Opcionales: si estan vacias se usa la de frente.")]
    [SerializeField] private Sprite[] up = new Sprite[0];
    [SerializeField] private Sprite[] left = new Sprite[0];
    [SerializeField] private Sprite[] right = new Sprite[0];
    [Tooltip("Opcional: sprite quieto. Vacio = fotograma 0 de la direccion actual.")]
    [SerializeField] private Sprite idle;
    [SerializeField, Min(0.1f)] private float framesPerSecond = 8f;

    private float elapsed;

    /// <summary>Fotograma que se muestra (0 en reposo).</summary>
    public int CurrentFrame { get; private set; }
    public bool IsWalking { get; private set; }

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
        Sprite[] frames = FramesFor(controller.LastMovementDirection);
        IsWalking = controller.isActiveAndEnabled && controller.MovementInput.sqrMagnitude > 0.0001f;
        if (!IsWalking)
        {
            // Al pararse vuelve al fotograma 0 y la proxima caminata empieza desde el principio.
            elapsed = 0f;
            CurrentFrame = 0;
            target.sprite = idle != null ? idle : frames[0];
            return;
        }

        elapsed += Mathf.Max(0f, seconds);
        CurrentFrame = (int)(elapsed * framesPerSecond) % frames.Length;
        target.sprite = frames[CurrentFrame];
    }

    // Direccion dominante; las listas vacias usan la de frente.
    private Sprite[] FramesFor(Vector2 direction)
    {
        Sprite[] chosen;
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
            chosen = direction.x > 0f ? right : left;
        else
            chosen = direction.y > 0f ? up : front;
        return chosen != null && chosen.Length > 0 ? chosen : front;
    }
}
