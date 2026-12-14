using UnityEngine;
using _Scripts.Player;

public class SwordPickup : MonoBehaviour
{
    [Tooltip("Ya no se usa: PlayerAttack enciende el arma de la mano al equiparla.")]
    [SerializeField] private GameObject visualSwordOnPlayer;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponent<PlayerAttack>();

        if (playerAttack != null)
        {
            // PlayerAttack enciende en la mano el arma que toca (espada, dagas, guadaña...).
            playerAttack.EquipSword();

            Destroy(gameObject);
        }
    }
}