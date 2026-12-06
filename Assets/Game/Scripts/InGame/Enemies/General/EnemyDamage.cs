using UnityEngine;
using _Scripts.Player;

public class EnemyDamage : MonoBehaviour
{
    [SerializeField] private int contactDamage = 1;
    [Tooltip("Si está apagado (por defecto) tocar al enemigo no hace daño: solo hacen daño sus ataques, " +
             "que lanzan cuando te han visto u oído.")]
    [SerializeField] private bool danoPorContacto = false;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryDamagePlayer(collision.gameObject);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryDamagePlayer(collision.gameObject);
    }

    private void TryDamagePlayer(GameObject target)
    {
        // Las colisiones llegan aunque el componente esté desactivado (p. ej. enemigo muriendo).
        if (!enabled || !danoPorContacto) return;

        PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(contactDamage, transform.position);
        }
    }
}