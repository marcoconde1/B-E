using UnityEngine;
using _Scripts.Player;

public class WeaponPickup : MonoBehaviour
{
    [SerializeField] private WeaponType weaponToEquip = WeaponType.TwinDaggers;
    [SerializeField] private KeyCode pickupKey = KeyCode.A;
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
                    if (pickupSpriteRenderer != null && droppedWeapon.weaponIcon != null)
                    {
                        pickupSpriteRenderer.sprite = droppedWeapon.weaponIcon;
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