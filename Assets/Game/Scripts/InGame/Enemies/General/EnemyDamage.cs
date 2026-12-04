using UnityEngine;
using _Scripts.Player;

public class EnemyDamage : MonoBehaviour
{
    [SerializeField] private int contactDamage = 1;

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
        if (!enabled) return;

        PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(contactDamage, transform.position);
        }
    }
}