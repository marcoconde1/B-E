using System;
using System.Collections;
using UnityEngine;

namespace _Scripts.Player
{
    public enum WeaponType
    {
        Sword,
        TwinDaggers,
        Scythe,
        Axe,
        Spear
    }

    [Serializable]
    public class WeaponConfig
    {
        public string weaponName = "Espada";
        public WeaponType weaponType = WeaponType.Sword;
        public Sprite weaponIcon;
        public GameObject[] handVisualObjects;
        public float chargeTimeRequired = 1.5f;
        public Color chargedTintColor = new Color(1f, 0.9f, 0.4f, 1f);

        [Header("Hitbox Override")]
        public bool useCustomHitbox = false;
        public Vector2 hitboxOffset = new Vector2(0.8f, 0f);
        public Vector2 hitboxSize = new Vector2(1.2f, 1f);

        [Header("Light Combo")]
        public int lightDamage = 1;
        public float lightCooldown = 0.28f;
        public float lightKnockback = 4f;
        public float comboResetTime = 0.9f;
        public Vector2 lightHitWindow1 = new Vector2(0.08f, 0.25f);
        public Vector2 lightHitWindow2 = new Vector2(0.08f, 0.25f);

        [Header("Heavy Charged Attack")]
        public int heavyDamage = 3;
        public float heavyCooldown = 0.7f;
        public float heavyKnockback = 10f;
        public Vector2 heavyHitWindow = new Vector2(0.15f, 0.32f);
        public int heavyHitCount = 1;
        public float heavyMultiHitInterval = 0.12f;
        public float heavyForwardImpulse = 0f;
    }

    public class PlayerAttack : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SwordHitbox swordHitbox;
        [SerializeField] private Animator animator;

        [Header("Controls & Charge Settings")]
        [SerializeField] private KeyCode attackKey = KeyCode.X;
        [SerializeField] private KeyCode switchWeaponKey = KeyCode.A;
        [SerializeField] private float chargeAnimDelay = 0.15f;
        [SerializeField] private float attackInputBuffer = 0.18f;

        [Header("Weapon Configurations")]
        [SerializeField] private WeaponConfig swordConfig = new WeaponConfig
        {
            weaponName = "Espada",
            weaponType = WeaponType.Sword,
            chargeTimeRequired = 1.5f,
            lightDamage = 1,
            lightCooldown = 0.28f,
            lightKnockback = 4f,
            comboResetTime = 0.9f,
            lightHitWindow1 = new Vector2(0.08f, 0.25f),
            lightHitWindow2 = new Vector2(0.08f, 0.25f),
            heavyDamage = 3,
            heavyCooldown = 0.7f,
            heavyKnockback = 10f,
            heavyHitWindow = new Vector2(0.15f, 0.32f),
            heavyHitCount = 1,
            heavyMultiHitInterval = 0.12f,
            heavyForwardImpulse = 0f
        };

        [SerializeField] private WeaponConfig[] extraWeapons;

        public event Action<WeaponConfig[], int> OnInventoryChanged;

        private readonly WeaponConfig[] inventorySlots = new WeaponConfig[2];
        private int activeSlotIndex = 0;
        private int pickupsInRange = 0;

        private Rigidbody2D rb;
        private BoxCollider2D hitboxCollider;
        private Vector2 defaultHitboxOffset;
        private Vector2 defaultHitboxSize;
        private SpriteRenderer[] allSprites;
        private Color[] originalColors;
        private float cooldownTimer;
        private float comboResetTimer;
        private float inputBufferTimer;
        private int comboStep;
        private float chargeTimer;
        private bool isCharging;
        private bool isChargeAnimPlaying;
        private bool isFullyCharged;
        private float attackTimer = -1f;
        private Vector2 currentHitWindow;
        private bool hitboxOpen;
        private Coroutine multiHitCoroutine;

        public WeaponType CurrentWeapon => GetActiveConfig().weaponType;
        public WeaponConfig[] InventorySlots => inventorySlots;
        public int ActiveSlotIndex => activeSlotIndex;

        private void Awake()
        {
            inventorySlots[0] = swordConfig;
            inventorySlots[1] = null;
            activeSlotIndex = 0;
        }

        private void Start()
        {
            rb = GetComponent<Rigidbody2D>();
            if (swordHitbox == null) swordHitbox = GetComponentInChildren<SwordHitbox>(true);

            if (swordHitbox != null)
            {
                hitboxCollider = swordHitbox.GetComponent<BoxCollider2D>();
                if (hitboxCollider != null)
                {
                    defaultHitboxOffset = hitboxCollider.offset;
                    defaultHitboxSize = hitboxCollider.size;
                }
            }

            allSprites = GetComponentsInChildren<SpriteRenderer>(true);
            originalColors = new Color[allSprites.Length];

            for (int i = 0; i < allSprites.Length; i++)
            {
                originalColors[i] = allSprites[i].color;
            }

            ApplyActiveWeaponState();
        }

        public void SetPickupInRange(bool inRange)
        {
            pickupsInRange = Mathf.Max(0, pickupsInRange + (inRange ? 1 : -1));
        }

        public void EquipSword()
        {
            inventorySlots[0] = swordConfig;
            activeSlotIndex = 0;
            ApplyActiveWeaponState();
        }

        public bool TryPickupWeapon(WeaponType newWeaponType, out WeaponConfig droppedWeapon)
        {
            droppedWeapon = null;
            WeaponConfig newConfig = FindConfigByType(newWeaponType);
            if (newConfig == null) return false;

            if (inventorySlots[0] != null && inventorySlots[0].weaponType == newWeaponType)
            {
                activeSlotIndex = 0;
                ApplyActiveWeaponState();
                return false;
            }

            if (inventorySlots[1] != null && inventorySlots[1].weaponType == newWeaponType)
            {
                activeSlotIndex = 1;
                ApplyActiveWeaponState();
                return false;
            }

            if (inventorySlots[1] == null)
            {
                inventorySlots[1] = newConfig;
                activeSlotIndex = 1;
            }
            else
            {
                droppedWeapon = inventorySlots[activeSlotIndex];
                inventorySlots[activeSlotIndex] = newConfig;
            }

            ApplyActiveWeaponState();
            return true;
        }

        public void SwitchWeaponSlot()
        {
            if (inventorySlots[1] == null) return;
            activeSlotIndex = (activeSlotIndex == 0) ? 1 : 0;
            ApplyActiveWeaponState();
        }

        private void ApplyActiveWeaponState()
        {
            comboStep = 0;
            comboResetTimer = 0f;
            inputBufferTimer = 0f;
            ResetCharge();

            WeaponConfig active = GetActiveConfig();
            UpdateHandVisuals(active);
            UpdateHitboxDimensions(active);
            SetAnimatorIntIfExists("weaponType", (int)active.weaponType);
            OnInventoryChanged?.Invoke(inventorySlots, activeSlotIndex);
        }

        private void UpdateHitboxDimensions(WeaponConfig active)
        {
            if (hitboxCollider == null) return;

            if (active != null && active.useCustomHitbox)
            {
                hitboxCollider.offset = active.hitboxOffset;
                hitboxCollider.size = active.hitboxSize;
            }
            else
            {
                hitboxCollider.offset = defaultHitboxOffset;
                hitboxCollider.size = defaultHitboxSize;
            }
        }

        private void UpdateHandVisuals(WeaponConfig active)
        {
            SetVisualsActive(swordConfig, active == swordConfig);

            if (extraWeapons != null)
            {
                for (int i = 0; i < extraWeapons.Length; i++)
                {
                    if (extraWeapons[i] != null)
                    {
                        SetVisualsActive(extraWeapons[i], extraWeapons[i] == active);
                    }
                }
            }
        }

        private void SetVisualsActive(WeaponConfig config, bool state)
        {
            if (config == null || config.handVisualObjects == null) return;

            for (int i = 0; i < config.handVisualObjects.Length; i++)
            {
                if (config.handVisualObjects[i] != null)
                {
                    config.handVisualObjects[i].SetActive(state);
                }
            }
        }

        private WeaponConfig FindConfigByType(WeaponType type)
        {
            if (type == WeaponType.Sword) return swordConfig;

            if (extraWeapons != null)
            {
                for (int i = 0; i < extraWeapons.Length; i++)
                {
                    if (extraWeapons[i] != null && extraWeapons[i].weaponType == type)
                    {
                        return extraWeapons[i];
                    }
                }
            }
            return null;
        }

        private WeaponConfig GetActiveConfig()
        {
            if (inventorySlots[activeSlotIndex] != null)
            {
                return inventorySlots[activeSlotIndex];
            }
            return swordConfig;
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            if (comboResetTimer > 0f)
            {
                comboResetTimer -= Time.deltaTime;
                if (comboResetTimer <= 0f)
                {
                    comboStep = 0;
                }
            }

            if (inputBufferTimer > 0f)
            {
                inputBufferTimer -= Time.deltaTime;
            }

            UpdateHitWindow();

            if (Input.GetKeyDown(switchWeaponKey) && pickupsInRange == 0 && cooldownTimer <= 0f && !isCharging)
            {
                SwitchWeaponSlot();
            }

            WeaponConfig config = GetActiveConfig();

            if (Input.GetKeyDown(attackKey))
            {
                inputBufferTimer = attackInputBuffer;
            }

            if (inputBufferTimer > 0f && cooldownTimer <= 0f && !isCharging)
            {
                inputBufferTimer = 0f;
                isCharging = true;
                isChargeAnimPlaying = false;
                isFullyCharged = false;
                chargeTimer = 0f;

                if (!Input.GetKey(attackKey))
                {
                    ExecuteComboStep(config);
                    return;
                }
            }

            if (Input.GetKey(attackKey) && isCharging)
            {
                chargeTimer += Time.deltaTime;

                if (!isChargeAnimPlaying && chargeTimer >= chargeAnimDelay)
                {
                    isChargeAnimPlaying = true;
                    if (animator != null)
                    {
                        animator.SetBool("isCharging", true);
                    }
                }

                if (!isFullyCharged && chargeTimer >= config.chargeTimeRequired)
                {
                    isFullyCharged = true;
                    SetSpritesColor(config.chargedTintColor);
                }
            }

            if (Input.GetKeyUp(attackKey) && isCharging)
            {
                bool executeHeavy = isFullyCharged;
                ResetCharge();

                if (executeHeavy)
                {
                    comboStep = 0;
                    comboResetTimer = 0f;
                    PerformHeavyAttack(config);
                }
                else
                {
                    ExecuteComboStep(config);
                }
            }
        }

        private void ExecuteComboStep(WeaponConfig config)
        {
            comboStep = (comboStep == 1) ? 2 : 1;
            comboResetTimer = config.comboResetTime;
            string lightTrigger = (comboStep == 1) ? "attackLight" : "attackLight2";
            Vector2 activeWindow = (comboStep == 1) ? config.lightHitWindow1 : config.lightHitWindow2;
            PerformAttack(config.lightDamage, config.lightCooldown, config.lightKnockback, lightTrigger, activeWindow);
        }

        private void PerformHeavyAttack(WeaponConfig config)
        {
            if (multiHitCoroutine != null)
            {
                StopCoroutine(multiHitCoroutine);
                multiHitCoroutine = null;
            }

            if (rb != null && config.heavyForwardImpulse > 0f)
            {
                float facingDir = Mathf.Sign(transform.localScale.x);
                rb.linearVelocity = new Vector2(facingDir * config.heavyForwardImpulse, rb.linearVelocity.y);
            }

            PerformAttack(config.heavyDamage, config.heavyCooldown, config.heavyKnockback, "attackHeavy", config.heavyHitWindow);

            if (config.heavyHitCount > 1)
            {
                multiHitCoroutine = StartCoroutine(ExtraHeavyHitsRoutine(config));
            }
        }

        private IEnumerator ExtraHeavyHitsRoutine(WeaponConfig config)
        {
            for (int i = 1; i < config.heavyHitCount; i++)
            {
                yield return new WaitForSeconds(config.heavyMultiHitInterval);
                if (swordHitbox != null)
                {
                    swordHitbox.DisableHitbox();
                    swordHitbox.PrepareAttack(config.heavyDamage, config.heavyKnockback);
                    swordHitbox.EnableHitbox();
                }
            }

            yield return new WaitForSeconds(config.heavyMultiHitInterval);
            if (swordHitbox != null)
            {
                swordHitbox.DisableHitbox();
            }
            multiHitCoroutine = null;
        }

        private void UpdateHitWindow()
        {
            if (attackTimer < 0f) return;
            attackTimer += Time.deltaTime;

            if (!hitboxOpen && attackTimer >= currentHitWindow.x && attackTimer < currentHitWindow.y)
            {
                hitboxOpen = true;
                if (swordHitbox != null) swordHitbox.EnableHitbox();
            }
            if (attackTimer >= currentHitWindow.y)
            {
                hitboxOpen = false;
                attackTimer = -1f;
                if (swordHitbox != null) swordHitbox.DisableHitbox();
            }
        }

        private void SetSpritesColor(Color targetColor)
        {
            for (int i = 0; i < allSprites.Length; i++)
            {
                if (allSprites[i] != null)
                {
                    allSprites[i].color = targetColor;
                }
            }
        }

        private void ResetCharge()
        {
            isCharging = false;
            isChargeAnimPlaying = false;
            isFullyCharged = false;
            chargeTimer = 0f;

            if (animator != null)
            {
                animator.SetBool("isCharging", false);
            }

            for (int i = 0; i < allSprites.Length; i++)
            {
                if (allSprites[i] != null)
                {
                    allSprites[i].color = originalColors[i];
                }
            }
        }

        private void PerformAttack(int damage, float cooldown, float knockback, string animTrigger, Vector2 hitWindow)
        {
            cooldownTimer = cooldown;
            currentHitWindow = hitWindow;
            attackTimer = 0f;
            if (hitboxOpen && swordHitbox != null) swordHitbox.DisableHitbox();
            hitboxOpen = false;

            if (swordHitbox != null)
            {
                swordHitbox.PrepareAttack(damage, knockback);
            }

            if (animator != null)
            {
                if (HasAnimatorTrigger("attackLight")) animator.ResetTrigger("attackLight");
                if (HasAnimatorTrigger("attackLight2")) animator.ResetTrigger("attackLight2");
                if (HasAnimatorTrigger("attackHeavy")) animator.ResetTrigger("attackHeavy");

                SetAnimatorIntIfExists("weaponType", (int)GetActiveConfig().weaponType);
                SetAnimatorIntIfExists("comboStep", comboStep);

                string triggerToUse = HasAnimatorTrigger(animTrigger) ? animTrigger : "attackLight";
                if (HasAnimatorTrigger(triggerToUse))
                {
                    animator.SetTrigger(triggerToUse);
                }
            }
        }

        private bool HasAnimatorTrigger(string paramName)
        {
            if (animator == null) return false;
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Trigger)
                {
                    return true;
                }
            }
            return false;
        }

        private void SetAnimatorIntIfExists(string paramName, int value)
        {
            if (animator == null) return;
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Int)
                {
                    animator.SetInteger(paramName, value);
                    return;
                }
            }
        }
    }
}