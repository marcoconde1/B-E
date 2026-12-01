using UnityEngine;

/// <summary>
/// Pon esto en un objeto con un Collider2D marcado como "Is Trigger" (por ejemplo, la zona de la sala).
/// Cuando el jugador entra, muestra la TarjetaTitulo asignada.
///
/// Ejemplos:
///   - Sala 1 de la Zona 1  → tarjeta "Zona 1".
///   - Sala del jefe        → tarjeta de presentación del jefe.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ActivadorTarjeta : MonoBehaviour
{
    [SerializeField] private TarjetaTitulo tarjeta;

    [Tooltip("El jugador. Si se deja vacío, se detecta por el tag 'Player'.")]
    [SerializeField] private GameObject targetPlayer;

    [Tooltip("Mostrar la tarjeta solo la primera vez que se entra.")]
    [SerializeField] private bool soloUnaVez = true;

    [Tooltip("Segundos de espera desde que entra el jugador hasta que aparece la tarjeta.")]
    [SerializeField] private float retraso = 0.3f;

    private bool yaMostrada;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (yaMostrada && soloUnaVez) return;
        if (!EsJugador(other.gameObject)) return;

        yaMostrada = true;
        if (retraso > 0f) Invoke(nameof(Mostrar), retraso);
        else Mostrar();
    }

    private void Mostrar()
    {
        if (tarjeta != null) tarjeta.Mostrar();
    }

    private bool EsJugador(GameObject obj)
    {
        if (targetPlayer != null) return obj == targetPlayer;
        return obj.CompareTag("Player");
    }
}
