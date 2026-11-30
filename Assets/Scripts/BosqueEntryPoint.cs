using UnityEngine;

/// <summary>
/// Al cargar el Bosque, coloca al jugador en el punto de retorno guardado en la partida
/// (por ejemplo, al volver de la Tienda) y lo consume. Sin punto, no hace nada.
/// </summary>
[DisallowMultipleComponent]
public sealed class BosqueEntryPoint : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;

    private void OnEnable()
    {
        if (player == null)
        {
            Debug.LogError("BosqueEntryPoint: asigna Player en el Inspector. El componente se desactivara.", this);
            enabled = false;
        }
    }

    // Start se ejecuta despues de todos los Awake y OnEnable: nada vuelve a mover al jugador despues.
    private void Start()
    {
        GameSessionData session = GameSession.Current;
        if (session == null || !session.HasReturnPoint)
            return;

        Vector2 point = session.ConsumeReturnPoint().Value;
        // Se mueven el cuerpo fisico y el Transform, y se detiene cualquier movimiento previo.
        player.position = point;
        Transform body = player.transform;
        body.position = new Vector3(point.x, point.y, body.position.z);
        player.linearVelocity = Vector2.zero;
        player.angularVelocity = 0f;
    }
}
