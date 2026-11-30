using UnityEngine;

/// <summary>
/// Rectangulo del mapa que la camara no debe sobrepasar. El centro es la posicion de este
/// objeto y el tamano tiene en cuenta su escala. No usa fisica: no choca ni activa triggers.
/// </summary>
[DisallowMultipleComponent]
public sealed class MapBounds2D : MonoBehaviour
{
    [Tooltip("Ancho y alto del mapa en unidades del mundo, centrado en este objeto.")]
    [SerializeField, Min(0f)] private Vector2 size = new Vector2(24f, 14f);

    public Rect Area
    {
        get
        {
            Vector3 scale = transform.lossyScale;
            var scaled = new Vector2(size.x * Mathf.Abs(scale.x), size.y * Mathf.Abs(scale.y));
            return new Rect((Vector2)transform.position - scaled / 2f, scaled);
        }
    }

    // Solo se ve en la vista Scene, para poder ajustar el mapa en el Editor.
    private void OnDrawGizmos()
    {
        Rect area = Area;
        Gizmos.color = Color.white;
        Gizmos.DrawWireCube(area.center, area.size);
    }
}
