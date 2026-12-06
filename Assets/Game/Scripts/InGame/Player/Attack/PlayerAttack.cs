using Game.Progress;
using UnityEngine;

namespace _Scripts.Player
{
    /// <summary>
    /// Ataque con la X (mantener y soltar = ataque cargado).
    /// Con "Usar arma equipada" el daño, la velocidad y el alcance salen del arma de la run (EquipmentStats):
    /// golpe normal = daño del arma, cargado = daño × "Multiplicador cargado". Con el arma rota (0 hits) hace
    /// la mitad de daño hasta repararla en la Forja.
    /// </summary>
    public class PlayerAttack : MonoBehaviour
    {
        [Header("Arma equipada (High Concept)")]
        [Tooltip("Tomar daño, velocidad y alcance del arma comprada. Si está apagado se usan los valores de abajo.")]
        [SerializeField] private bool useEquippedWeapon = true;
        [Tooltip("El ataque cargado hace el daño del arma por este número.")]
        [SerializeField] private int heavyMultiplier = 3;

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

        [Header("Ventana de golpe (segundos desde que empieza el ataque)")]
        [SerializeField] private Vector2 lightHitWindow = new Vector2(0.08f, 0.25f);
        [SerializeField] private Vector2 heavyHitWindow = new Vector2(0.15f, 0.32f);

        private SpriteRenderer[] allSprites;
        private Color[] originalColors;
        private float cooldownTimer;
        private float chargeTimer;
        private bool isCharging;
        private bool isChargeAnimPlaying;
        private bool isFullyCharged;
        private float attackTimer = -1f;
        private Vector2 currentHitWindow;
        private bool hitboxOpen;

        private void Start()
        {
            if (swordHitbox == null) swordHitbox = GetComponentInChildren<SwordHitbox>(true);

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

            UpdateHitWindow();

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
                    PerformAttack(heavyDamage, heavyCooldown, heavyKnockback, "attackHeavy", heavyHitWindow);
                }
                else
                {
                    PerformAttack(lightDamage, lightCooldown, lightKnockback, "attackLight", lightHitWindow);
                }
            }
        }

        // Abre y cierra el golpe de la espada según el tiempo del ataque en curso.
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

            if (useEquippedWeapon)
            {
                EquipmentStats.WeaponStats weapon = EquipmentStats.CurrentWeapon;
                bool heavy = animTrigger == "attackHeavy";
                damage = heavy ? weapon.Damage * heavyMultiplier : weapon.Damage;
                if (RunState.WeaponHits <= 0) damage = Mathf.Max(1, Mathf.CeilToInt(damage * 0.5f));
                cooldownTimer = cooldown * weapon.Cooldown;
                if (swordHitbox != null) swordHitbox.SetReach(weapon.ReachX, weapon.ReachY);
            }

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