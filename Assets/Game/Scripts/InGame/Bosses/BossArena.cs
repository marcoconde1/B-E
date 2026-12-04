using UnityEngine;

/// <summary>
/// Arena de un jefe: un BoxCollider2D (trigger) que cubre la sala. Cuando entra el jugador
/// muestra el cartel del jefe y lo activa. Sus bordes (menos "margen") son las paredes del jefe:
/// no sale de ellos y la embestida del Caballero se estrella contra ellos.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class BossArena : MonoBehaviour
{
    [SerializeField] private BossBase jefe;

    [Tooltip("Cartel con el nombre del jefe (CartelJefe_*). Se muestra una sola vez.")]
    [SerializeField] private TarjetaTitulo cartel;

    [Tooltip("Distancia a los bordes de la arena donde el jefe se para (o se estrella).")]
    [SerializeField] private float margen = 1.2f;

    [SerializeField] private string playerTag = "Player";

    public float Izquierda { get; private set; }
    public float Derecha { get; private set; }
    public BossBase Jefe => jefe;

    private bool empezado;

    private void Awake()
    {
        var box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        Bounds b = box.bounds;
        Izquierda = b.min.x + margen;
        Derecha = b.max.x - margen;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (empezado || jefe == null || jefe.Muerto || !EsJugador(other)) return;
        empezado = true;
        if (cartel != null) cartel.Mostrar();
        jefe.Activar(this);
    }

    private bool EsJugador(Collider2D other)
    {
        if (other.CompareTag(playerTag)) return true;
        return other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(playerTag);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Bounds b = box.bounds;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
        float y0 = b.min.y, y1 = b.max.y;
        Gizmos.DrawLine(new Vector3(b.min.x + margen, y0), new Vector3(b.min.x + margen, y1));
        Gizmos.DrawLine(new Vector3(b.max.x - margen, y0), new Vector3(b.max.x - margen, y1));
    }
}
