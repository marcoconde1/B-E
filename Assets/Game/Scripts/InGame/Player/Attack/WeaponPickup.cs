using UnityEngine;
using _Scripts.Player;
using _Scripts.Player.Attack;

public class WeaponPickup : MonoBehaviour
{
    [SerializeField] private WeaponType weaponToEquip = WeaponType.TwinDaggers;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private SpriteRenderer pickupSpriteRenderer;

    private PlayerAttack playerInRange;

    private void Awake()
    {
        if (pickupSpriteRenderer == null)
        {
            pickupSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void Update()
    {
        if (playerInRange == null) return;

        if (Input.GetKeyDown(pickupKey))
        {
            if (playerInRange.TryPickupWeapon(weaponToEquip, out WeaponConfig droppedWeapon))
            {
                if (droppedWeapon != null)
                {
                    weaponToEquip = droppedWeapon.weaponType;
                    // El sprite del arma (mismo tamaño de píxel que el mundo); el icono es de la UI.
                    Sprite suelo = droppedWeapon.weaponSprite != null ? droppedWeapon.weaponSprite : droppedWeapon.weaponIcon;
                    if (pickupSpriteRenderer != null && suelo != null)
                    {
                        pickupSpriteRenderer.sprite = suelo;
                    }
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponentInParent<PlayerAttack>();
        if (playerAttack != null && playerInRange == null)
        {
            playerInRange = playerAttack;
            playerInRange.SetPickupInRange(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerAttack playerAttack = other.GetComponentInParent<PlayerAttack>();
        if (playerAttack != null && playerAttack == playerInRange)
        {
            playerInRange.SetPickupInRange(false);
            playerInRange = null;
        }
    }

    private void OnDestroy()
    {
        if (playerInRange != null)
        {
            playerInRange.SetPickupInRange(false);
            playerInRange = null;
        }
    }
}