using UnityEngine;
using UnityEngine.UI;
using _Scripts.Player;

public class WeaponInventoryHUD : MonoBehaviour
{
    [SerializeField] private PlayerAttack playerAttack;

    [Header("Slot 1 (Principal)")]
    [SerializeField] private RectTransform slot1Container;
    [SerializeField] private Image slot1Frame;
    [SerializeField] private Image slot1Icon;

    [Header("Slot 2 (Secundaria)")]
    [SerializeField] private RectTransform slot2Container;
    [SerializeField] private Image slot2Frame;
    [SerializeField] private Image slot2Icon;

    [Header("Visuals")]
    [SerializeField] private Sprite emptySlotSprite;
    [SerializeField] private Color activeFrameColor = Color.white;
    [SerializeField] private Color inactiveFrameColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);
    [SerializeField] private float activeScale = 1.06f;
    [SerializeField] private float inactiveScale = 0.94f;

    private void Start()
    {
        if (playerAttack == null)
        {
            playerAttack = FindAnyObjectByType<PlayerAttack>();
        }

        if (playerAttack != null)
        {
            playerAttack.OnInventoryChanged += RefreshHUD;
            RefreshHUD(playerAttack.InventorySlots, playerAttack.ActiveSlotIndex);
        }
    }

    private void OnDestroy()
    {
        if (playerAttack != null)
        {
            playerAttack.OnInventoryChanged -= RefreshHUD;
        }
    }

    private void RefreshHUD(WeaponConfig[] slots, int activeIndex)
    {
        WeaponConfig w1 = (slots != null && slots.Length > 0) ? slots[0] : null;
        WeaponConfig w2 = (slots != null && slots.Length > 1) ? slots[1] : null;

        UpdateSlot(slot1Container, slot1Frame, slot1Icon, w1, activeIndex == 0);
        UpdateSlot(slot2Container, slot2Frame, slot2Icon, w2, activeIndex == 1);
    }

    private void UpdateSlot(RectTransform container, Image frame, Image icon, WeaponConfig weapon, bool isActive)
    {
        if (container != null)
        {
            float scale = isActive ? activeScale : inactiveScale;
            container.localScale = new Vector3(scale, scale, 1f);
        }

        if (frame != null)
        {
            frame.color = isActive ? activeFrameColor : inactiveFrameColor;
        }

        if (icon == null) return;

        if (weapon != null && weapon.weaponIcon != null)
        {
            icon.enabled = true;
            icon.sprite = weapon.weaponIcon;
            icon.color = isActive ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.9f);
        }
        else if (emptySlotSprite != null)
        {
            icon.enabled = true;
            icon.sprite = emptySlotSprite;
            icon.color = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        }
        else
        {
            icon.enabled = false;
        }
    }
}