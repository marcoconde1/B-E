using UnityEngine;
using UnityEngine.UI;
using _Scripts.Player;

public class CombatHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerAttack playerAttack;

    [Header("Ranura 1 (Arma)")]
    [SerializeField] private RectTransform slot1Container;
    [SerializeField] private Image slot1Icon;
    [SerializeField] private Image slot1ActiveFill;

    [Header("Ranura 2 (Armadura -> Segunda Arma)")]
    [SerializeField] private RectTransform slot2Container;
    [SerializeField] private Image slot2Icon;
    [SerializeField] private Image slot2ActiveFill;

    [Header("Estilos de Ranura")]
    [SerializeField] private Sprite emptySlotSprite;
    [SerializeField] private Color activeIconColor = Color.white;
    [SerializeField] private Color inactiveIconColor = new Color(0.55f, 0.55f, 0.55f, 0.85f);
    [SerializeField] private float activeScale = 1.06f;
    [SerializeField] private float inactiveScale = 0.94f;

    [Header("Habilidad 1 (Z)")]
    [SerializeField] private Image habilidad1Icon;
    [SerializeField] private Image habilidad1Recarga;

    [Header("Habilidad 2")]
    [SerializeField] private Image habilidad2Icon;
    [SerializeField] private Image habilidad2Recarga;

    private void Start()
    {
        if (playerAttack == null)
        {
            playerAttack = FindAnyObjectByType<PlayerAttack>();
        }

        if (playerAttack != null)
        {
            playerAttack.OnInventoryChanged += RefreshWeaponHUD;
            RefreshWeaponHUD(playerAttack.InventorySlots, playerAttack.ActiveSlotIndex);
        }

        SetAbilityCooldown(1, 0f);
        SetAbilityCooldown(2, 0f);
    }

    private void OnDestroy()
    {
        if (playerAttack != null)
        {
            playerAttack.OnInventoryChanged -= RefreshWeaponHUD;
        }
    }

    private void RefreshWeaponHUD(WeaponConfig[] slots, int activeIndex)
    {
        WeaponConfig w1 = (slots != null && slots.Length > 0) ? slots[0] : null;
        WeaponConfig w2 = (slots != null && slots.Length > 1) ? slots[1] : null;

        UpdateSlot(slot1Container, slot1Icon, slot1ActiveFill, w1, activeIndex == 0);
        UpdateSlot(slot2Container, slot2Icon, slot2ActiveFill, w2, activeIndex == 1);
    }

    private void UpdateSlot(RectTransform container, Image icon, Image activeFill, WeaponConfig weapon, bool isActive)
    {
        if (container != null)
        {
            float scale = isActive ? activeScale : inactiveScale;
            container.localScale = new Vector3(scale, scale, 1f);
        }

        if (activeFill != null)
        {
            activeFill.fillAmount = (isActive && weapon != null) ? 1f : 0f;
        }

        if (icon == null) return;

        if (weapon != null && weapon.weaponIcon != null)
        {
            icon.enabled = true;
            icon.sprite = weapon.weaponIcon;
            icon.preserveAspect = true;
            icon.color = isActive ? activeIconColor : inactiveIconColor;
        }
        else if (emptySlotSprite != null)
        {
            icon.enabled = true;
            icon.sprite = emptySlotSprite;
            icon.preserveAspect = true;
            icon.color = inactiveIconColor;
        }
        else
        {
            icon.enabled = false;
        }
    }

    public void SetAbilityCooldown(int abilityIndex, float normalizedRemaining)
    {
        Image targetFill = (abilityIndex == 1) ? habilidad1Recarga : habilidad2Recarga;
        if (targetFill != null)
        {
            targetFill.fillAmount = Mathf.Clamp01(normalizedRemaining);
        }
    }

    public void SetAbilityIcon(int abilityIndex, Sprite icon)
    {
        Image targetIcon = (abilityIndex == 1) ? habilidad1Icon : habilidad2Icon;
        if (targetIcon != null)
        {
            targetIcon.enabled = icon != null;
            targetIcon.sprite = icon;
            targetIcon.preserveAspect = true;
        }
    }
}