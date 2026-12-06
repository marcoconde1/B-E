using _Scripts.Player;
using UnityEngine;

/// <summary>
/// Pinchos (capa 3_peligros de las salas): un trigger que quita vida al jugador y lo lanza hacia arriba.
/// Respeta la invulnerabilidad de PlayerHealth, así que con el jugador encima solo vuelve a dañar
/// cuando termina el parpadeo.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Pinchos : MonoBehaviour
{
    [SerializeField] private int dano = 15;
    [Tooltip("Velocidad con la que sale despedido el jugador (x hacia fuera del pincho, y hacia arriba).")]
    [SerializeField] private Vector2 empuje = new Vector2(3f, 9f);

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other) => Golpear(other);

    private void OnTriggerStay2D(Collider2D other) => Golpear(other);

    private void Golpear(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerMovement>();
        if (player == null) return;
        float dir = Mathf.Sign(player.transform.position.x - transform.position.x);
        if (dir == 0f) dir = 1f;
        BossBase.GolpearJugador(player, dano, transform.position, new Vector2(dir * empuje.x, empuje.y));
    }
}
