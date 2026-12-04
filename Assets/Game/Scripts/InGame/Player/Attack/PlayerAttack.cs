using UnityEngine;

namespace _Scripts.Player
{
    public class PlayerAttack : MonoBehaviour
    {
        [Header("Weapon State")]
        [SerializeField] private bool hasSword = false;
        [SerializeField] private SwordHitbox swordHitbox;
        [SerializeField] private Animator animator;

        [Header("Charge Settings")]
        [SerializeField] private float chargeAnimDelay = 0.15f;
        [SerializeField] private float chargeTimeRequired = 1.5f;
        [SerializeField] private Color chargedTintColor = new Color(1f, 0.9f, 0.4f, 1f);

        [Header("Attack 1 - Light Slash")]
        [SerializeField] private int lightDamage = 1;
        [SerializeField] private float lightCooldown = 0.35f;
        [SerializeField] private float lightKnockback = 4f;

        [Header("Attack 2 - Charged Slash")]
        [SerializeField] private int heavyDamage = 3;
        [SerializeField] private float heavyCooldown = 0.7f;
        [SerializeField] private float heavyKnockback = 10f;

        private SpriteRenderer[] allSprites;
        private Color[] originalColors;
        private float cooldownTimer;
        private float chargeTimer;
        private bool isCharging;
        private bool isChargeAnimPlaying;
        private bool isFullyCharged;

        private void Start()
        {
            allSprites = GetComponentsInChildren<SpriteRenderer>(true);
            originalColors = new Color[allSprites.Length];

            for (int i = 0; i < allSprites.Length; i++)
            {
                originalColors[i] = allSprites[i].color;
            }
        }

        public void EquipSword()
        {
            hasSword = true;
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            if (!hasSword) return;

            if (Input.GetKeyDown(KeyCode.X) && cooldownTimer <= 0f)
            {
                isCharging = true;
                isChargeAnimPlaying = false;
                isFullyCharged = false;
                chargeTimer = 0f;
            }

            if (Input.GetKey(KeyCode.X) && isCharging)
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

                if (!isFullyCharged && chargeTimer >= chargeTimeRequired)
                {
                    isFullyCharged = true;
                    SetSpritesColor(chargedTintColor);
                }
            }

            if (Input.GetKeyUp(KeyCode.X) && isCharging)
            {
                bool executeHeavy = isFullyCharged;
                ResetCharge();

                if (executeHeavy)
                {
                    PerformAttack(heavyDamage, heavyCooldown, heavyKnockback, "attackHeavy");
                }
                else
                {
                    PerformAttack(lightDamage, lightCooldown, lightKnockback, "attackLight");
                }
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

        private void PerformAttack(int damage, float cooldown, float knockback, string animTrigger)
        {
            cooldownTimer = cooldown;

            if (swordHitbox != null)
            {
                swordHitbox.PrepareAttack(damage, knockback);
            }

            if (animator != null)
            {
                animator.ResetTrigger("attackLight");
                animator.ResetTrigger("attackHeavy");
                animator.SetTrigger(animTrigger);
            }
        }
    }
}