using Game.Audio;
using System;
using _Scripts.Player.Attack;
using Game.Combat;
using Game.Progress;
using UnityEngine;

namespace _Scripts.Player
{
    /// <summary>Un arma que el jugador puede llevar en el inventario (2 huecos).</summary>
    [Serializable]
    public class WeaponConfig
    {
        public WeaponType weaponType = WeaponType.Sword;
        [Tooltip("Id del arma en EquipmentStats/RunState (espada_sangre, dagas_gemelas...): de aquí salen daño, velocidad y alcance.")]
        public string weaponId = "espada_sangre";
        public string weaponName = "Espada de Sangre";
        [Tooltip("Icono para el HUD y el objeto del suelo.")]
        public Sprite weaponIcon;
        [Tooltip("Sprite del arma en la mano del jugador.")]
        public Sprite weaponSprite;
        [Tooltip("Animaciones de ataque de esta arma (si está vacío usa las de la espada).")]
        public AnimatorOverrideController animatorOverride;
    }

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

        [Header("Inventario de armas (2 huecos)")]
        [Tooltip("Todas las armas que se pueden recoger. Lo rellena Blood and Essence > Armas > Configurar inventario de armas.")]
        [SerializeField] private WeaponConfig[] weaponCatalog = new WeaponConfig[0];
        [SerializeField] private KeyCode swapKey = KeyCode.F;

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

        [Header("Combo ligero")]
        [Tooltip("Si vuelves a atacar antes de este tiempo sale el siguiente golpe del combo (AttackLight2 y AttackLight3).")]
        [SerializeField] private float comboResetTime = 0.6f;
        [Tooltip("Tercer golpe (remate): multiplica el daño y el empuje del golpe ligero.")]
        [SerializeField] private float finisherDamageMultiplier = 1.5f;
        [SerializeField] private float finisherKnockbackMultiplier = 1.8f;
        [Tooltip("Ventana de golpe del remate (empieza más tarde: primero alza la espada).")]
        [SerializeField] private Vector2 finisherHitWindow = new Vector2(0.15f, 0.3f);

        [Header("Ventana de golpe (segundos desde que empieza el ataque, medidos con la espada)")]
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

        private readonly WeaponConfig[] inventorySlots = new WeaponConfig[2];
        private int activeSlotIndex;
        private RuntimeAnimatorController baseController;
        private SpriteRenderer weaponRenderer;
        private Sprite baseWeaponSprite;
        private int comboStep;
        private float lastLightTime = -10f;
        // Duración de las animaciones de la espada: las ventanas de golpe están medidas con ellas.
        private const float SwordLight = 0.3333f, SwordLight2 = 0.3f, SwordLight3 = 0.4f, SwordHeavy = 0.45f;
        private float trailTimer;
        private bool currentHeavy;
        private int runSlot;               // hueco con el arma de la run (la del Mercader)
        private string runWeaponId;

        /// <summary>Huecos del inventario y hueco activo (lo escucha WeaponInventoryHUD).</summary>
        public event Action<WeaponConfig[], int> OnInventoryChanged;
        public WeaponConfig[] InventorySlots => inventorySlots;
        public int ActiveSlotIndex => activeSlotIndex;
        public WeaponConfig ActiveWeapon => inventorySlots[activeSlotIndex];
        /// <summary>Está en un ataque o cargándolo (el Centinela lo usa para cubrirse con el escudo).</summary>
        public bool IsAttacking => attackTimer >= 0f;
        public bool IsCharging => isCharging;

        private void Start()
        {
            if (swordHitbox == null) swordHitbox = GetComponentInChildren<SwordHitbox>(true);
            if (animator != null) baseController = animator.runtimeAnimatorController;
            if (swordHitbox != null)
            {
                weaponRenderer = swordHitbox.GetComponentInChildren<SpriteRenderer>(true);
                if (weaponRenderer != null) baseWeaponSprite = weaponRenderer.sprite;
            }

            // Si ya empieza con espada, el hueco 1 es el arma de la run (la comprada al Mercader).
            runWeaponId = RunState.WeaponId;
            if (hasSword && inventorySlots[0] == null) inventorySlots[0] = ConfigFor(runWeaponId);
            ApplyActiveWeapon();
            CacheSprites();
        }

        private void OnEnable() { RunState.Changed += OnRunChanged; }
        private void OnDisable() { RunState.Changed -= OnRunChanged; }

        // Comprar un arma al Mercader la pone en la mano: sustituye al arma de la run en su hueco y pasa a ser la activa.
        private void OnRunChanged()
        {
            if (runWeaponId == null || RunState.WeaponId == runWeaponId) return;
            runWeaponId = RunState.WeaponId;
            if (!hasSword) return;

            WeaponConfig nueva = ConfigFor(runWeaponId);
            int otro = 1 - runSlot;
            if (inventorySlots[otro] != null && inventorySlots[otro].weaponId == runWeaponId) inventorySlots[otro] = null;
            if (isCharging) ResetCharge();
            inventorySlots[runSlot] = nueva;
            activeSlotIndex = runSlot;
            ApplyActiveWeapon();
        }

        public void EquipSword()
        {
            hasSword = true;
            if (inventorySlots[0] == null && inventorySlots[1] == null)
            {
                runWeaponId = RunState.WeaponId;
                inventorySlots[0] = ConfigFor(runWeaponId);
                runSlot = activeSlotIndex = 0;
            }
            ApplyActiveWeapon();
        }

        // ------------------------------------------------------------------ inventario de armas

        /// <summary>
        /// Recoge un arma del suelo. Si hay un hueco libre la guarda ahí; si no, cambia la del hueco activo
        /// y devuelve la que suelta (droppedWeapon) para dejarla en el suelo. False si ya la lleva.
        /// </summary>
        public bool TryPickupWeapon(WeaponType type, out WeaponConfig droppedWeapon)
        {
            droppedWeapon = null;
            WeaponConfig config = ConfigFor(type);
            if (config == null) { Debug.LogWarning($"PlayerAttack: no hay {type} en el catálogo de armas."); return false; }
            for (int i = 0; i < inventorySlots.Length; i++)
                if (inventorySlots[i] != null && inventorySlots[i].weaponType == type) return false;

            if (isCharging) ResetCharge();
            int libre = Array.IndexOf(inventorySlots, null);
            if (libre >= 0)
            {
                inventorySlots[libre] = config;
                activeSlotIndex = libre;
            }
            else
            {
                droppedWeapon = inventorySlots[activeSlotIndex];
                inventorySlots[activeSlotIndex] = config;
            }

            hasSword = true;
            if (swordHitbox != null) swordHitbox.gameObject.SetActive(true);
            ApplyActiveWeapon();
            return true;
        }

        /// <summary>Cambia al otro hueco (si tiene arma y no se está atacando).</summary>
        public void SwapWeapon()
        {
            int otro = 1 - activeSlotIndex;
            if (inventorySlots[otro] == null || attackTimer >= 0f) return;
            if (isCharging) ResetCharge();
            activeSlotIndex = otro;
            ApplyActiveWeapon();
        }

        private WeaponConfig ConfigFor(WeaponType type)
        {
            foreach (WeaponConfig c in weaponCatalog)
                if (c != null && c.weaponType == type) return c;
            return null;
        }

        private WeaponConfig ConfigFor(string id)
        {
            foreach (WeaponConfig c in weaponCatalog)
                if (c != null && c.weaponId == id) return c;
            // Sin catálogo: un arma mínima con el id de la run (mismas animaciones y sprite que ahora).
            return new WeaponConfig { weaponId = id, weaponName = id };
        }

        // Animaciones y sprite del arma activa.
        private void ApplyActiveWeapon()
        {
            WeaponConfig w = ActiveWeapon;
            if (animator != null && baseController != null)
            {
                RuntimeAnimatorController target = w != null && w.animatorOverride != null ? w.animatorOverride : baseController;
                if (animator.runtimeAnimatorController != target) animator.runtimeAnimatorController = target;
            }
            if (weaponRenderer != null)
                weaponRenderer.sprite = w != null && w.weaponSprite != null ? w.weaponSprite : baseWeaponSprite;
            OnInventoryChanged?.Invoke(inventorySlots, activeSlotIndex);
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            UpdateHitWindow();

            if (!hasSword) return;

            if (Input.GetKeyDown(swapKey) && !isCharging) SwapWeapon();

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
                    // Combo de tres golpes: cada golpe seguido (antes de comboResetTime) pasa al siguiente.
                    bool seguido = Time.time - lastLightTime <= comboResetTime;
                    comboStep = seguido && comboStep < 2 ? comboStep + 1 : 0;
                    lastLightTime = Time.time;
                    if (comboStep == 2)
                        PerformAttack(Mathf.CeilToInt(lightDamage * finisherDamageMultiplier), lightCooldown,
                            lightKnockback * finisherKnockbackMultiplier, "attackLight3", finisherHitWindow);
                    else
                        PerformAttack(lightDamage, lightCooldown, lightKnockback, comboStep == 1 ? "attackLight2" : "attackLight", lightHitWindow);
                }
            }
        }

        // Abre y cierra el golpe de la espada según el tiempo del ataque en curso.
        private void UpdateHitWindow()
        {
            if (attackTimer < 0f) return;
            attackTimer += Time.deltaTime;

            // Estela del arma durante el corte (un poco antes de que empiece a dañar): blanca o dorada si es cargado.
            if (attackTimer >= currentHitWindow.x - 0.04f && attackTimer < currentHitWindow.y)
            {
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.02f;
                    CombatFx.Estela(weaponRenderer, currentHeavy ? chargedTintColor : CombatFx.Impacto, currentHeavy ? 0.16f : 0.11f);
                }
            }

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

        private bool SetAnimatorFloat(string name, float value)
        {
            if (animator == null) return false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == name && p.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(name, value);
                    return true;
                }
            return false;
        }

        // Cada arma tiene animaciones de distinta duración: la ventana de golpe se estira o encoge con ellas.
        private float HitWindowScale(string animTrigger)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return 1f;
            string accion = animTrigger == "attackHeavy" ? "AttackHeavy" : "AttackLight";
            // Golpe del combo: "" (primero), "2" o "3"; el clip de cada arma acaba en ese número.
            string paso = animTrigger == "attackLight2" ? "2" : animTrigger == "attackLight3" ? "3" : "";
            float referencia = animTrigger == "attackHeavy" ? SwordHeavy
                : paso == "2" ? SwordLight2 : paso == "3" ? SwordLight3 : SwordLight;
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip == null || !clip.name.StartsWith("Main_Character_" + accion)) continue;
                bool termina = paso == "" ? !clip.name.EndsWith("2") && !clip.name.EndsWith("3") : clip.name.EndsWith(paso);
                if (!termina) continue;
                return Mathf.Clamp(clip.length / referencia, 0.5f, 2f);
            }
            return 1f;
        }

        // Sprites del jugador y su color original (para el brillo del ataque cargado). Se repite si se pierden,
        // p. ej. al recompilar scripts en Play Mode (los campos privados se vacían y Start no vuelve a ejecutarse).
        private void CacheSprites()
        {
            allSprites = GetComponentsInChildren<SpriteRenderer>(true);
            originalColors = new Color[allSprites.Length];
            for (int i = 0; i < allSprites.Length; i++)
            {
                originalColors[i] = allSprites[i].color;
            }
        }

        private void SetSpritesColor(Color targetColor)
        {
            if (allSprites == null || originalColors == null) CacheSprites();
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

            if (allSprites == null || originalColors == null) { CacheSprites(); return; }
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
            currentHeavy = animTrigger == "attackHeavy";
            Sonido.Efecto(currentHeavy ? Sonido.Sfx.AtaqueFuerte : Sonido.Sfx.Ataque);
            // Atacar hace ruido: el Oyente lo oye aunque estés quieto (High Concept).
            PlayerMovement movement = GetComponent<PlayerMovement>();
            if (movement != null) movement.MakeNoise(-1f, currentHeavy ? 0.6f : 0.4f);
            trailTimer = 0f;
            currentHitWindow = hitWindow * HitWindowScale(animTrigger);
            attackTimer = 0f;
            if (hitboxOpen && swordHitbox != null) swordHitbox.DisableHitbox();
            hitboxOpen = false;

            if (useEquippedWeapon)
            {
                // Stats del arma activa del inventario; el desgaste (Forja) solo cuenta para el arma de la run.
                string id = ActiveWeapon != null ? ActiveWeapon.weaponId : RunState.WeaponId;
                EquipmentStats.WeaponStats weapon = EquipmentStats.Weapon(id);
                bool heavy = animTrigger == "attackHeavy";
                damage = heavy ? weapon.Damage * heavyMultiplier : weapon.Damage;
                if (animTrigger == "attackLight3") damage = Mathf.CeilToInt(damage * finisherDamageMultiplier);
                if (id == RunState.WeaponId && RunState.WeaponHits <= 0) damage = Mathf.Max(1, Mathf.CeilToInt(damage * 0.5f));
                cooldownTimer = cooldown * weapon.Cooldown;
                if (swordHitbox != null) swordHitbox.SetReach(weapon.ReachX, weapon.ReachY);

                // Cada arma ataca a su ritmo: las dagas rápido, el hacha lento y pesado (velocidad de la animación
                // y ventana de golpe a la par).
                float speed = Mathf.Clamp(1f / Mathf.Max(0.1f, weapon.Cooldown), 0.7f, 1.6f);
                if (SetAnimatorFloat("attackSpeed", speed)) currentHitWindow /= speed;
            }

            if (swordHitbox != null)
            {
                swordHitbox.PrepareAttack(damage, knockback);
            }

            if (animator != null)
            {
                animator.ResetTrigger("attackLight");
                animator.ResetTrigger("attackLight2");
                animator.ResetTrigger("attackLight3");
                animator.ResetTrigger("attackHeavy");
                animator.SetTrigger(animTrigger);
            }
        }
    }
}