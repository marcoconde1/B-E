using UnityEngine;
using _Scripts.Player;

public class SwordPickup : MonoBehaviour
{
    [SerializeField] private GameObject visualSwordOnPlayer;

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponent<PlayerAttack>();

        if (playerAttack != null)
        {
            playerAttack.EquipSword();

            if (visualSwordOnPlayer != null)
            {
                visualSwordOnPlayer.SetActive(true);
            }

            Destroy(gameObject);
        }
    }
}