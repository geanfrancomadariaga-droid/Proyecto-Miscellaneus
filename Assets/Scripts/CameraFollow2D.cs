using UnityEngine;

/// <summary>
/// Camara cenital que sigue al objetivo (el jugador) sin mostrar nada fuera de los limites
/// del mapa. Al empezar se coloca de golpe sobre el objetivo; despues lo sigue con un
/// suavizado ligero. Conserva su z.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class CameraFollow2D : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private MapBounds2D bounds;
    [Tooltip("Segundos aproximados que tarda en alcanzar al objetivo. 0 = sin suavizado.")]
    [SerializeField, Min(0f)] private float smoothTime = 0.15f;

    private Camera view;
    private Vector2 velocity;
    private bool snapPending;

    private void Awake()
    {
        view = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        if (target == null || bounds == null)
        {
            Debug.LogError("CameraFollow2D: asigna Target y Bounds en el Inspector. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        if (!view.orthographic)
        {
            Debug.LogError("CameraFollow2D: la camara debe ser ortografica. El componente se desactivara.", this);
            enabled = false;
            return;
        }

        // Al iniciar la escena (o al reactivarse) se coloca de golpe, sin barrido.
        snapPending = true;
    }

    // LateUpdate se ejecuta despues de todos los Start y Update del fotograma: el jugador ya
    // esta colocado (BosqueEntryPoint lo mueve en Start) y ya se ha movido en este fotograma.
    private void LateUpdate()
    {
        // Si el objetivo o los limites se destruyen, la camara se queda quieta.
        if (target == null || bounds == null)
            return;

        Vector2 desired = Limit(target.position);
        if (snapPending)
        {
            snapPending = false;
            velocity = Vector2.zero;
            MoveTo(desired);
            return;
        }

        // En pausa (Time.timeScale = 0) el tiempo no avanza: la camara no se mueve.
        if (Time.deltaTime <= 0f)
            return;

        Vector2 smoothed = Vector2.SmoothDamp(transform.position, desired, ref velocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);
        // Volver a limitar evita mostrar fuera del mapa si el suavizado se pasa del borde.
        MoveTo(Limit(smoothed));
    }

    private Vector2 Limit(Vector2 point) =>
        CameraBoundsCalculator.Clamp(point, bounds.Area, view.orthographicSize, view.aspect);

    private void MoveTo(Vector2 point)
    {
        transform.position = new Vector3(point.x, point.y, transform.position.z);
    }
}
