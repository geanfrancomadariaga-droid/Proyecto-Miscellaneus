using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 4f;
    [Tooltip("Asignar Player/Move de InputSystem_Actions.")]
    [SerializeField] private InputActionReference moveActionReference;

    private Rigidbody2D playerBody;
    private PotionCombatEffects effects;
    private InputAction moveAction;
    private Vector2 movementInput;

    /// <summary>Entrada de movimiento de este frame (magnitud hasta 1). La lee la animación.</summary>
    public Vector2 MovementInput => movementInput;

    // Antes de moverse por primera vez, el jugador mira hacia abajo.
    public Vector2 LastMovementDirection { get; private set; } = Vector2.down;

    private void Awake()
    {
        playerBody = GetComponent<Rigidbody2D>();
        effects = GetComponent<PotionCombatEffects>();
        playerBody.gravityScale = 0f;
    }

    private void OnEnable()
    {
        if (moveActionReference == null || moveActionReference.action == null)
        {
            Debug.LogError("Asigna Player/Move al campo Move Action Reference.", this);
            enabled = false;
            return;
        }

        // La copia permite gestionar la entrada sin desactivar la accion compartida.
        moveAction = moveActionReference.action.Clone();
        moveAction.Enable();
    }

    private void Update()
    {
        // Limitar la magnitud evita que las diagonales sean mas rapidas.
        movementInput = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        if (movementInput.sqrMagnitude > 0.0001f)
            LastMovementDirection = movementInput.normalized;
        UpdateWalkingSound();
    }

    // Pasos en bucle mientras se mueve; para al detenerse. En pausa (timeScale 0) se silencia.
    private void UpdateWalkingSound()
    {
        if (movementInput.sqrMagnitude > 0.0001f && Time.timeScale > 0f)
            SoundEffects.StartLoop(this, SoundEffect.Caminata);
        else
            SoundEffects.StopLoop(this);
    }

    private void FixedUpdate()
    {
        // linearVelocity se expresa en unidades por segundo.
        playerBody.linearVelocity = movementInput * (moveSpeed * (effects != null ? effects.SpeedFactor : 1f));
    }

    private void OnDisable()
    {
        movementInput = Vector2.zero;
        SoundEffects.StopLoop(this);
        if (playerBody != null)
        {
            playerBody.linearVelocity = Vector2.zero;
        }

        if (moveAction != null)
        {
            moveAction.Disable();
            moveAction.Dispose();
            moveAction = null;
        }
    }
}
