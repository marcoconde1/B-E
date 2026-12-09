using UnityEngine;
using _Scripts.Player;

public class DeathZone : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        Debug.Log("Objeto cayó en ZonaMuerte: " + other.name);

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.InstantKill();
        }
    }
}