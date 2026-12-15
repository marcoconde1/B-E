using Game.Audio;
using System;
using System.Collections;
using System.Collections.Generic;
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
        [Tooltip("Siempre se empieza con la espada en la mano (ya no hay espada que recoger en las zonas).")]
        [SerializeField] private bool hasSword = true;
        [SerializeField] private SwordHitbox swordHitbox;
        [SerializeField] private Animator animator;

        [Header("Inventario de armas (2 huecos)")]
        [Tooltip("Todas las armas que se pueden recoger. Lo rellena Blood and Essence > Armas > Configurar inventario de armas.")]
        [SerializeField] private WeaponConfig[] weaponCatalog = new WeaponConfig[0];

        [Header("Charge Settings")]
        [SerializeField] private float chargeAnimDelay = 0.15f;
        [SerializeField] private float chargeTimeRequired = 1.5f;
        [Tooltip("Color del jugador con el ataque cargado, uno por arma.")]
        [SerializeField] private Color cargaEspada = new Color(1f, 0.9f, 0.3f, 1f);   // amarillo
        [SerializeField] private Color cargaDagas = new Color(1f, 0.3f, 0.3f, 1f);    // rojo
        [SerializeField] private Color cargaHacha = new Color(0.4f, 0.6f, 1f, 1f);    // azul
        [SerializeField] private Color cargaLanza = new Color(0.4f, 1f, 0.45f, 1f);   // verde
        [SerializeField] private Color cargaGuadana = new Color(0.75f, 0.4f, 1f, 1f); // morado
        [SerializeField] private Color cargaArco = new Color(1f, 0.6f, 0.25f, 1f);    // naranja

        [Header("Arco de espinas")]
        [Tooltip("Velocidad de la flecha en píxeles del arte por segundo.")]
        [SerializeField] private float flechaVelocidad = 380f;
        [Tooltip("Segundos que vuela la flecha antes de apagarse (alcance).")]
        [SerializeField] private float flechaVida = 0.55f;
        [Tooltip("Segundos entre las flechas de la ráfaga cargada.")]
        [SerializeField] private float rafagaIntervalo = 0.08f;
        [Tooltip("Flechas del tercer disparo del combo, una detrás de otra.")]
        [SerializeField] private int flechasTercerGolpe = 3;
        [Tooltip("Segundos entre las flechas del tercer disparo (se oye cada una).")]
        [SerializeField] private float intervaloTercerGolpe = 0.14f;
        [Tooltip("Flechas de la ráfaga cargada.")]
        [SerializeField] private int flechasCargado = 6;
        [Tooltip("Multiplicador de daño de cada flecha cargada (la ráfaga cargada atraviesa enemigos).")]
        [SerializeField] private float flechaCargadaMultiplicador = 2f;
        [Tooltip("Dónde sujeta el arco respecto a la mano de la espada, en píxeles del arte (x hacia delante): el puño pegado al cuerpo.")]
        [SerializeField] private Vector2 arcoDesplazamientoPx = new Vector2(-4f, 0f);
        [Tooltip("Pose al apuntar: giro del brazo y del antebrazo que sujetan el arco (grados).")]
        [SerializeField] private Vector2 poseBrazoArco = new Vector2(80f, -80f);
        [Tooltip("Pose al apuntar: giro del brazo y del antebrazo que tiran de la cuerda (grados).")]
        [SerializeField] private Vector2 poseBrazoCuerda = new Vector2(70f, 150f);

        private Color chargedTintColor
        {
            get
            {
                WeaponConfig w = hasSword ? ActiveWeapon : null;
                switch (w != null ? w.weaponType : WeaponType.Sword)
                {
                    case WeaponType.TwinDaggers: return cargaDagas;
                    case WeaponType.Axe: return cargaHacha;
                    case WeaponType.Spear: return cargaLanza;
                    case WeaponType.Scythe: return cargaGuadana;
                    case WeaponType.Bow: return cargaArco;
                    default: return cargaEspada;
                }
            }
        }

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
        private SwordHitbox espadaHitbox;  // objeto "Sword" de la mano: lo usan espada, hacha y lanza
        // Armas en la mano del jugador por nombre (Sword, Twin DaggerR/L, Scythe...). Cada una con su hitbox.
        private readonly Dictionary<string, SwordHitbox> armasEnMano = new Dictionary<string, SwordHitbox>();
        private int comboStep;
        private float lastLightTime = -10f;
        // Duración de las animaciones de la espada: las ventanas de golpe están medidas con ellas.
        private const float SwordLight = 0.3333f, SwordLight2 = 0.3f, SwordLight3 = 0.4f, SwordHeavy = 0.45f;
        private float trailTimer;
        private bool currentHeavy;
        // Lo último que se aplicó de la run (para rehacer la mano solo si cambia).
        private string syncedId0, syncedId1;
        private int syncedSlot = -1;
        private bool iniciado;

        /// <summary>Huecos del inventario y hueco activo (lo escucha WeaponInventoryHUD).</summary>
        public event Action<WeaponConfig[], int> OnInventoryChanged;
        public WeaponConfig[] InventorySlots => inventorySlots;
        public int ActiveSlotIndex => activeSlotIndex;
        public WeaponConfig ActiveWeapon => inventorySlots[activeSlotIndex];
        public KeyCode SwapKey => Controles.Tecla(Controles.Accion.CambiarArma);
        /// <summary>Está en un ataque o cargándolo (el Centinela lo usa para cubrirse con el escudo).</summary>
        public bool IsAttacking => attackTimer >= 0f;
        public bool IsCharging => isCharging;
        /// <summary>Ya tiene arma (la espada del inicio o una recogida).</summary>
        public bool HasWeapon => hasSword;

        /// <summary>Datos del arma con este id (sprite, animaciones...) del catálogo del jugador.</summary>
        public WeaponConfig ConfigDe(string id) => ConfigFor(id);

        /// <summary>
        /// Arte del arma (el que se ve en la mano): el del catálogo o, si no lo tiene, el del objeto de la mano.
        /// </summary>
        public Sprite SpriteDeArma(string id)
        {
            WeaponConfig c = ConfigFor(id);
            if (c != null && c.weaponSprite != null) return c.weaponSprite;
            foreach (SwordHitbox h in GetComponentsInChildren<SwordHitbox>(true))
            {
                if (c == null || h.gameObject.name != ObjetosEnMano(c.weaponType)[0]) continue;
                SpriteRenderer sr = h.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && sr.sprite != null) return sr.sprite;
            }
            return null;
        }

        private void Start()
        {
            hasSword = true; // aunque una escena antigua lo tenga en false: siempre empiezas armado
            if (swordHitbox == null) swordHitbox = GetComponentInChildren<SwordHitbox>(true);
            if (animator != null) baseController = animator.runtimeAnimatorController;
            espadaHitbox = swordHitbox;
            foreach (SwordHitbox h in GetComponentsInChildren<SwordHitbox>(true))
                if (!armasEnMano.ContainsKey(h.gameObject.name)) armasEnMano[h.gameObject.name] = h;
            if (swordHitbox != null)
            {
                weaponRenderer = swordHitbox.GetComponentInChildren<SpriteRenderer>(true);
                if (weaponRenderer != null) baseWeaponSprite = weaponRenderer.sprite;
            }

            // Los dos huecos son los de la run (RunState): sus armas, su desgaste y cuál va en la mano.
            CrearArcoEnMano();
            iniciado = true;
            SyncFromRun(true);
            CacheSprites();
        }

        private void OnEnable() { RunState.Changed += OnRunChanged; }
        private void OnDisable() { RunState.Changed -= OnRunChanged; }

        // Comprar, recoger o cambiar de arma cambia la run: la mano se pone al día.
        private void OnRunChanged() => SyncFromRun(false);

        /// <summary>Copia los dos huecos y el arma de la mano desde la run (solo si cambiaron, o si "forzar").</summary>
        private void SyncFromRun(bool forzar)
        {
            if (!iniciado) return; // Start lo hace con la mano ya preparada
            string id0 = RunState.WeaponIdAt(0), id1 = RunState.WeaponIdAt(1);
            int slot = RunState.ActiveWeaponSlot;
            if (!forzar && id0 == syncedId0 && id1 == syncedId1 && slot == syncedSlot) return;
            syncedId0 = id0; syncedId1 = id1; syncedSlot = slot;

            if (isCharging) ResetCharge();
            // Sin arma recogida todavía (la espada de la zona), la mano va vacía.
            inventorySlots[0] = hasSword && id0 != null ? ConfigFor(id0) : null;
            inventorySlots[1] = hasSword && id1 != null ? ConfigFor(id1) : null;
            activeSlotIndex = slot;
            ApplyActiveWeapon();
        }

        public void EquipSword()
        {
            hasSword = true;
            SyncFromRun(true);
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
            if (RunState.HasWeapon(config.weaponId)) return false;

            hasSword = true;
            var suelta = RunState.EquipWeapon(config.weaponId, DefaultHits);
            if (suelta.id != null) droppedWeapon = ConfigFor(suelta.id);
            SyncFromRun(true);
            return true;
        }

        /// <summary>Golpes de un arma recogida de la escena (las del Mercader traen los suyos).</summary>
        private const int DefaultHits = 60;

        /// <summary>Cambia al arma del otro hueco (si tiene y no se está atacando).</summary>
        public void SwapWeapon()
        {
            if (!hasSword || inventorySlots[1 - activeSlotIndex] == null || attackTimer >= 0f) return;
            if (isCharging) ResetCharge();
            RunState.SwapWeapon(); // RunState.Changed pone la mano al día
        }

        private WeaponConfig ConfigFor(WeaponType type)
        {
            AsegurarArcoEnCatalogo();
            foreach (WeaponConfig c in weaponCatalog)
                if (c != null && c.weaponType == type) return c;
            return null;
        }

        private WeaponConfig ConfigFor(string id)
        {
            AsegurarArcoEnCatalogo();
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
            MostrarArmaEnMano(w);
            OnInventoryChanged?.Invoke(inventorySlots, activeSlotIndex);
        }

        /// <summary>
        /// Objetos de la mano que usa cada arma (sus animaciones mueven esos objetos). Espada, hacha y lanza
        /// animan "Sword" con su sprite; las dagas, las dos dagas; la guadaña, la suya. El primero da el golpe.
        /// </summary>
        public static string[] ObjetosEnMano(WeaponType tipo)
        {
            switch (tipo)
            {
                case WeaponType.TwinDaggers: return new[] { "Twin DaggerR", "Twin DaggerL" };
                case WeaponType.Scythe: return new[] { "Scythe" };
                default: return new[] { "Sword" };
            }
        }

        // Enciende en la mano el arma activa (y apaga las demás) y toma su hitbox y su sprite.
        private void MostrarArmaEnMano(WeaponConfig w)
        {
            WeaponType tipo = w != null ? w.weaponType : WeaponType.Sword;
            string[] objetos = ObjetosEnMano(tipo);
            if (!armasEnMano.TryGetValue(objetos[0], out SwordHitbox principal) || principal == null) principal = espadaHitbox;

            foreach (KeyValuePair<string, SwordHitbox> kv in armasEnMano)
                if (kv.Value != null) kv.Value.gameObject.SetActive(hasSword && Array.IndexOf(objetos, kv.Key) >= 0);
            if (principal == espadaHitbox && espadaHitbox != null) espadaHitbox.gameObject.SetActive(hasSword);

            if (hitboxOpen && swordHitbox != null && swordHitbox != principal) swordHitbox.DisableHitbox();
            swordHitbox = principal;
            weaponRenderer = principal != null ? principal.GetComponentInChildren<SpriteRenderer>(true) : null;

            // El arco va en su propio objeto (en la mano de la espada, que se queda escondida).
            if (arcoRenderer != null) arcoRenderer.gameObject.SetActive(hasSword && tipo == WeaponType.Bow);
            if (tipo == WeaponType.Bow) return;
            if (estabaApuntando) RestaurarBrazos();
            // Al dejar el arco, la espada vuelve a verse (LateUpdate la escondía).
            if (espadaHitbox != null)
                foreach (SpriteRenderer sr in espadaHitbox.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = true;

            // Solo el objeto "Sword" cambia de sprite (espada, hacha, lanza); las dagas y la guadaña traen el suyo.
            if (principal == espadaHitbox && weaponRenderer != null)
                weaponRenderer.sprite = w != null && w.weaponSprite != null ? w.weaponSprite : baseWeaponSprite;
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            UpdateHitWindow();

            if (!hasSword) return;

            if (Controles.Pulsado(Controles.Accion.CambiarArma) && !isCharging) SwapWeapon();

            if (Controles.Pulsado(Controles.Accion.Atacar) && cooldownTimer <= 0f)
            {
                isCharging = true;
                isChargeAnimPlaying = false;
                isFullyCharged = false;
                chargeTimer = 0f;
            }

            if (Controles.Mantenido(Controles.Accion.Atacar) && isCharging)
            {
                chargeTimer += Time.deltaTime;

                if (!isChargeAnimPlaying && chargeTimer >= chargeAnimDelay)
                {
                    isChargeAnimPlaying = true;
                    if (animator != null && !EsArco)
                    {
                        animator.SetBool("isCharging", true);
                        animator.SetTrigger("chargeStart"); // entra en la carga una vez (Any State)
                    }
                }

                if (!isFullyCharged && chargeTimer >= chargeTimeRequired)
                {
                    isFullyCharged = true;
                    SetSpritesColor(chargedTintColor);
                }
            }

            if (Controles.Soltado(Controles.Accion.Atacar) && isCharging)
            {
                bool executeHeavy = isFullyCharged;
                ResetCharge();

                if (EsArco)
                {
                    // Arco: dos disparos sueltos y el tercero en ráfaga de tres; el cargado, ráfaga más fuerte.
                    bool seguido = Time.time - lastLightTime <= comboResetTime;
                    comboStep = executeHeavy ? 0 : seguido && comboStep < 2 ? comboStep + 1 : 0;
                    lastLightTime = Time.time;
                    DispararArco(executeHeavy ? flechasCargado : comboStep == 2 ? flechasTercerGolpe : 1, executeHeavy);
                }
                else if (executeHeavy)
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
                animator.ResetTrigger("chargeStart");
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
            Sonido.Ataque(RunState.WeaponId, currentHeavy, comboStep + 1);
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

        // ------------------------------------------------------------------ Arco de espinas

        private SpriteRenderer arcoRenderer;
        private float arcoTensoHasta;
        private bool EsArco => hasSword && ActiveWeapon != null && ActiveWeapon.weaponType == WeaponType.Bow;

        /// <summary>El arco no está en el prefab: se añade al catálogo con su arte (Resources/ArteArco).</summary>
        private void AsegurarArcoEnCatalogo()
        {
            if (weaponCatalog == null) weaponCatalog = new WeaponConfig[0];
            foreach (WeaponConfig c in weaponCatalog)
                if (c != null && c.weaponType == WeaponType.Bow) return;
            ArteArco arte = ArteArco.Cargar();
            var arco = new WeaponConfig
            {
                weaponType = WeaponType.Bow,
                weaponId = ArteArco.Id,
                weaponName = ArteArco.Nombre,
                weaponIcon = arte != null ? arte.icono : null,
                weaponSprite = arte != null ? arte.reposo : null,
            };
            var lista = new List<WeaponConfig>(weaponCatalog) { arco };
            weaponCatalog = lista.ToArray();
        }

        // Objeto "Bow" hijo del jugador (no del brazo: así no hereda su giro ni su escala). Sigue la mano en LateUpdate.
        private void CrearArcoEnMano()
        {
            if (arcoRenderer != null || espadaHitbox == null) return;
            ArteArco arte = ArteArco.Cargar();
            var go = new GameObject("Bow");
            go.transform.SetParent(transform, false);
            arcoRenderer = go.AddComponent<SpriteRenderer>();
            arcoRenderer.sprite = arte != null ? arte.reposo : null;
            SpriteRenderer espada = espadaHitbox.GetComponentInChildren<SpriteRenderer>(true);
            if (espada != null)
            {
                arcoRenderer.sortingLayerID = espada.sortingLayerID;
                arcoRenderer.sortingOrder = espada.sortingOrder;
            }
            go.SetActive(false);

            // Huesos de los brazos (el brazo de delante sujeta el arco; el de detrás tira de la cuerda).
            antebrazoArco = espadaHitbox.transform.parent;
            brazoArco = antebrazoArco != null ? antebrazoArco.parent : null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Arm_L") brazoCuerda = t;
                else if (t.name == "anteArm_L") antebrazoCuerda = t;
            }
            // Postura del prefab, para devolver los brazos a su sitio al dejar de apuntar.
            huesosPose = new[] { brazoArco, antebrazoArco, brazoCuerda, antebrazoCuerda };
            giroInicial = new Quaternion[huesosPose.Length];
            for (int i = 0; i < huesosPose.Length; i++)
                if (huesosPose[i] != null) giroInicial[i] = huesosPose[i].localRotation;
        }

        private Transform brazoArco, antebrazoArco, brazoCuerda, antebrazoCuerda;
        private Transform[] huesosPose;
        private Quaternion[] giroInicial;
        private bool estabaApuntando;
        private float apuntarHasta;

        /// <summary>Apuntando: cargando o justo después de disparar (el jugador se queda con el arco levantado).</summary>
        private bool Apuntando => isCharging || Time.time < apuntarHasta;

        private void LateUpdate()
        {
            if (arcoRenderer == null || !arcoRenderer.gameObject.activeSelf || espadaHitbox == null) return;
            // La espada sigue en la mano (escondida); el arco va donde está su empuñadura.
            foreach (SpriteRenderer sr in espadaHitbox.GetComponentsInChildren<SpriteRenderer>())
                sr.enabled = false;

            // Pose de arquero (después del Animator): brazo de delante estirado hacia el blanco con el arco y
            // el de detrás doblado, tirando de la cuerda hacia el pecho.
            if (Apuntando)
            {
                Pose(brazoArco, poseBrazoArco.x);
                Pose(antebrazoArco, poseBrazoArco.y);
                Pose(brazoCuerda, poseBrazoCuerda.x);
                Pose(antebrazoCuerda, poseBrazoCuerda.y);
                estabaApuntando = true;
            }
            else if (estabaApuntando) RestaurarBrazos();

            // El arco, recto y a ×1, en la mano (redondeado a la rejilla de píxeles).
            Transform mano = espadaHitbox.transform;
            Vector3 enMano = mano.parent != null
                ? mano.parent.TransformPoint(mano.localPosition + new Vector3(PixelArt.Px(arcoDesplazamientoPx.x), PixelArt.Px(arcoDesplazamientoPx.y), 0f))
                : mano.position;
            Vector3 local = transform.InverseTransformPoint(enMano);
            local.x = Mathf.Round(local.x * PixelArt.PPU) / PixelArt.PPU;
            local.y = Mathf.Round(local.y * PixelArt.PPU) / PixelArt.PPU;
            local.z = 0f;
            Transform arco = arcoRenderer.transform;
            arco.localPosition = local;
            arco.localRotation = Quaternion.identity;
            arco.localScale = Vector3.one;

            // Cuerda: medio tensada al empezar a cargar, tensada del todo al final o al soltar cada flecha.
            ArteArco arte = ArteArco.Cargar();
            if (arte != null)
            {
                Sprite s = arte.reposo;
                if (Time.time < arcoTensoHasta) s = arte.tenso;
                else if (isCharging)
                    s = chargeTimer >= chargeTimeRequired * 0.5f || isFullyCharged ? arte.tenso
                        : chargeTimer >= chargeAnimDelay && arte.medio != null ? arte.medio : arte.reposo;
                if (s == null) s = arte.reposo;
                if (arcoRenderer.sprite != s) arcoRenderer.sprite = s;
            }
        }

        // Una sola vez al bajar el arco: lo que anima el Animator lo vuelve a poner él en el siguiente fotograma.
        private void RestaurarBrazos()
        {
            estabaApuntando = false;
            if (huesosPose == null) return;
            for (int i = 0; i < huesosPose.Length; i++)
                if (huesosPose[i] != null) huesosPose[i].localRotation = giroInicial[i];
        }

        private static void Pose(Transform hueso, float grados)
        {
            if (hueso == null) return;
            hueso.localRotation = Quaternion.Euler(0f, 0f, grados);
            hueso.localScale = Vector3.one; // la animación de carga los encoge
        }

        private void DispararArco(int flechas, bool cargado)
        {
            string id = ActiveWeapon != null ? ActiveWeapon.weaponId : RunState.WeaponId;
            EquipmentStats.WeaponStats arma = EquipmentStats.Weapon(id);
            int dano = arma.Damage;
            if (cargado) dano = Mathf.CeilToInt(dano * flechaCargadaMultiplicador);
            if (id == RunState.WeaponId && RunState.WeaponHits <= 0) dano = Mathf.Max(1, Mathf.CeilToInt(dano * 0.5f));

            // La ráfaga tarda más en volver a disparar.
            float intervalo = cargado ? rafagaIntervalo : intervaloTercerGolpe;
            cooldownTimer = (flechas > 1 ? lightCooldown + intervalo * flechas : lightCooldown) * arma.Cooldown;
            PlayerMovement movement = GetComponent<PlayerMovement>();
            if (movement != null) movement.MakeNoise(-1f, cargado ? 0.6f : 0.4f);
            apuntarHasta = Time.time + 0.45f + intervalo * flechas;
            StartCoroutine(Rafaga(flechas, dano, cargado, intervalo, comboStep + 1));
        }

        private IEnumerator Rafaga(int flechas, int dano, bool cargado, float intervalo, int golpe)
        {
            ArteArco arte = ArteArco.Cargar();
            if (arte == null || arte.flecha == null || arcoRenderer == null) yield break;
            var volea = new Game.Combat.Flecha.Volea();
            string id = RunState.WeaponId;
            for (int i = 0; i < flechas; i++)
            {
                if (!EsArco) yield break; // cambió de arma a mitad de ráfaga
                arcoTensoHasta = Time.time + 0.06f;
                // Cada flecha suena: la cargada abre con su sonido y sigue alternando; el tercer disparo pasa por
                // las tres variantes (1, 2, 3) para que no suenen iguales.
                if (cargado) Sonido.Ataque(id, i == 0, i == 0 ? 1 : 2 + i % 2);
                else Sonido.Ataque(id, false, flechas > 1 ? 1 + i % 3 : golpe);
                float dir = Mathf.Sign(transform.lossyScale.x);
                // Sale de la cuerda, a la altura de la empuñadura; en la ráfaga cargada, un píxel arriba o abajo
                // (las del tercer disparo van seguidas, en fila).
                float alto = cargado ? (i % 3 == 1 ? 1f : i % 3 == 2 ? -1f : 0f) : 0f;
                Vector2 origen = (Vector2)arcoRenderer.transform.position + new Vector2(dir * PixelArt.Px(4f), PixelArt.Px(alto));
                Color estela = cargado ? cargaArco : PlayerPotions.FireOilActive ? new Color(1f, 0.55f, 0.15f) : CombatFx.Impacto;
                Game.Combat.Flecha.Disparar(arte.flecha, arcoRenderer, origen, dir, PixelArt.Px(flechaVelocidad),
                    dano, cargado ? heavyKnockback * 0.5f : lightKnockback * 0.5f, cargado,
                    cargado ? flechaVida * 1.3f : flechaVida, cargado ? cargaArco : Color.white, estela, volea);
                if (i < flechas - 1) yield return new WaitForSeconds(intervalo);
            }
        }
    }
}
