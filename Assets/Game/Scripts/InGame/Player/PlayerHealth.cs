using Game.Audio;
using System;
using System.Collections;
using Game.Progress;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace _Scripts.Player
{
    /// <summary>
    /// Vida del jugador en puntos (High Concept): 100 de base, +20 por nivel de Vitalidad (Altares) y la Poción de
    /// vida temporal (+25 hasta salir de la zona).
    ///
    /// Al recibir un golpe, en este orden:
    ///   1. Si hay escudo (Poción de escudo), lo gasta y no recibe daño.
    ///   2. La armadura quita su porcentaje (si le quedan hits) y pierde 1 hit.
    ///   3. Resta la vida, empuja y parpadea (invulnerable un momento).
    /// Al morir vuelve al Hub y se pierde la run (RunState.ResetRun); las Esencias se conservan.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        [Header("Vida")]
        [Tooltip("Usar la vida del High Concept (100 + Vitalidad). Si está apagado se usa \"Vida máxima fija\".")]
        [SerializeField] private bool useProgressHealth = true;
        [Tooltip("Solo si no se usa la vida del High Concept.")]
        [SerializeField] private int maxHealth = 100;

        [Header("Golpes")]
        [SerializeField] private float invulnerabilityDuration = 1.2f;
        [SerializeField] private float knockbackForce = 8f;
        [SerializeField] private float knockbackDuration = 0.2f;

        [Header("Muerte")]
        [Tooltip("Escena a la que vuelve al morir (High Concept: se vuelve al Hub y se pierde la run).")]
        [SerializeField] private string hubScene = "Hub";
        [Tooltip("Segundos de la animación de muerte antes de volver al Hub.")]
        [SerializeField] private float deathDelay = 1.4f;

        [Header("UI antigua (corazones)")]
        [Tooltip("Ya no se usan: la vida se ve en la barra del HUD (HudJugador).")]
        [SerializeField] private Image[] healthIcons;

        /// <summary>Se lanza cuando cambia la vida, la vida máxima o el escudo.</summary>
        public event Action Changed;
        /// <summary>Daño que entró de verdad (después de escudo y armadura).</summary>
        public event Action<int> Damaged;

        private int currentHealth;
        private bool isInvulnerable;
        private int abilityInvulnerable;
        private Rigidbody2D rb;
        private SpriteRenderer[] allSprites;
        private Animator animator;
        private bool dying;

        public bool IsKnockedBack { get; private set; }
        public bool IsInvulnerable => isInvulnerable || abilityInvulnerable > 0;
        /// <summary>Invulnerable por una habilidad (Embestida sangrienta): atraviesa a los enemigos.</summary>
        public bool InvulnerableByAbility => abilityInvulnerable > 0;
        public bool IsDead => currentHealth <= 0;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => useProgressHealth ? PlayerProgress.MaxHealth + RunState.TempMaxHealth : maxHealth;
        public bool HasShield { get; private set; }

        private void Awake()
        {
            RunState.ClearTempMaxHealthIfLeftZone();
            currentHealth = MaxHealth;
            rb = GetComponent<Rigidbody2D>();
            allSprites = GetComponentsInChildren<SpriteRenderer>(true);
            animator = GetComponentInChildren<Animator>();
            UpdateHealthUI();
            // Lo que se ve de la armadura y las pociones (paleta, escudo, brasas).
            if (GetComponent<EfectosEquipo>() == null) gameObject.AddComponent<EfectosEquipo>();
        }
        
        

        // ------------------------------------------------------------------ recibir daño

        public void TakeDamage(int damage, Vector2 damageSourcePosition)
        {
            if (IsInvulnerable || currentHealth <= 0 || damage <= 0) return;

            if (HasShield)
            {
                HasShield = false;
                Changed?.Invoke();
                StartCoroutine(InvulnerabilityFlash());
                return;
            }

            // Armadura: quita su porcentaje mientras le queden hits; cada golpe recibido gasta 1.
            float protection = EquipmentStats.CurrentProtection;
            if (RunState.ArmorHits > 0) RunState.UseArmorHit();
            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(damage * (1f - protection)));
            Sonido.Efecto(Sonido.Sfx.DanoJugador);

            currentHealth = Mathf.Max(0, currentHealth - finalDamage);
            UpdateHealthUI();
            Damaged?.Invoke(finalDamage);
            Changed?.Invoke();

            if (currentHealth <= 0)
            {
                Die();
                return;
            }

            if (animator != null) animator.SetTrigger("hurt");
            StartCoroutine(ApplyKnockback(damageSourcePosition));
            StartCoroutine(InvulnerabilityFlash());
        }
        
        public void InstantKill()
        {
            if (currentHealth <= 0 || dying) return;

            int damageDealt = currentHealth;
            HasShield = false;
            currentHealth = 0;
            UpdateHealthUI();
            Damaged?.Invoke(damageDealt);
            Changed?.Invoke();
            Die();
        }

        // ------------------------------------------------------------------ curar y efectos

        /// <summary>Recupera vida sin pasar del máximo. Devuelve cuánto curó.</summary>
        public int Heal(int amount)
        {
            if (IsDead || amount <= 0) return 0;
            int before = currentHealth;
            currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
            UpdateHealthUI();
            Changed?.Invoke();
            return currentHealth - before;
        }

        public bool IsFull => currentHealth >= MaxHealth;

        /// <summary>Poción de vida temporal: sube el máximo hasta salir de la zona y cura lo mismo.</summary>
        public void AddTemporaryMaxHealth(int amount)
        {
            RunState.AddTempMaxHealth(amount);
            currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
            Changed?.Invoke();
        }

        /// <summary>Poción de escudo: anula por completo el siguiente golpe.</summary>
        public void GiveShield()
        {
            HasShield = true;
            Changed?.Invoke();
        }

        /// <summary>Invulnerable mientras dure una habilidad (Embestida). Llamar con true al empezar y false al terminar.</summary>
        public void SetAbilityInvulnerable(bool on)
        {
            abilityInvulnerable = Mathf.Max(0, abilityInvulnerable + (on ? 1 : -1));
        }

        // ------------------------------------------------------------------ interno

        private IEnumerator ApplyKnockback(Vector2 sourcePosition)
        {
            IsKnockedBack = true;

            if (rb != null)
            {
                float directionX = Mathf.Sign(transform.position.x - sourcePosition.x);
                if (directionX == 0f) directionX = -Mathf.Sign(transform.localScale.x);

                rb.linearVelocity = new Vector2(directionX * knockbackForce, knockbackForce * 0.6f);
            }

            yield return new WaitForSeconds(knockbackDuration);
            IsKnockedBack = false;
        }

        private IEnumerator InvulnerabilityFlash()
        {
            isInvulnerable = true;
            float elapsed = 0f;
            float flashInterval = 0.1f;

            while (elapsed < invulnerabilityDuration)
            {
                SetSpritesAlpha(0.3f);
                yield return new WaitForSeconds(flashInterval);
                SetSpritesAlpha(1f);
                yield return new WaitForSeconds(flashInterval);
                elapsed += flashInterval * 2f;
            }

            SetSpritesAlpha(1f);
            isInvulnerable = false;
        }

        private void SetSpritesAlpha(float alpha)
        {
            for (int i = 0; i < allSprites.Length; i++)
            {
                if (allSprites[i] != null)
                {
                    Color c = allSprites[i].color;
                    c.a = alpha;
                    allSprites[i].color = c;
                }
            }
        }

        // Corazones antiguos: si siguen asignados, se ve uno por cada 20 de vida.
        private void UpdateHealthUI()
        {
            if (healthIcons == null || healthIcons.Length == 0) return;

            int hearts = Mathf.CeilToInt(currentHealth / 20f);
            for (int i = 0; i < healthIcons.Length; i++)
            {
                if (healthIcons[i] != null) healthIcons[i].enabled = i < hearts;
            }
        }

        /// <summary>
        /// Vuelve al Hub: se pierden los Cristales, las pociones y el equipo de la run (RunState.ResetRun).
        /// Las Esencias y lo comprado en los Altares se conservan (PlayerProgress).
        /// </summary>
        private void Die()
        {
            if (dying) return;
            dying = true;
            Sonido.Efecto(Sonido.Sfx.MuerteJugador);
            StartCoroutine(DeathSequence());
        }

        /// <summary>Animación de muerte: se bloquean los controles, cae al suelo y tras deathDelay vuelve al Hub.</summary>
        private IEnumerator DeathSequence()
        {
            Time.timeScale = 1f;
            foreach (var mb in GetComponentsInChildren<MonoBehaviour>())
                if (mb != this && (mb is PlayerMovement || mb.GetType().Name.StartsWith("Player"))) mb.enabled = false;
            if (rb != null) rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
            if (animator != null)
            {
                animator.SetBool("walking", false);
                animator.SetBool("isGrounded", true);
                animator.SetBool("dead", true);
            }
            yield return new WaitForSeconds(deathDelay);

            // Pantalla "HAS MUERTO" (Cristales que se pierden, Esencias que se quedan); con E, vuelta al Hub.
            bool hubInBuild = !string.IsNullOrEmpty(hubScene) && Application.CanStreamedLevelBeLoaded(hubScene);
            string destino = hubInBuild ? hubScene : SceneManager.GetActiveScene().name;
            if (!hubInBuild) Debug.LogWarning($"PlayerHealth: la escena '{hubScene}' no está en Build Settings; se recarga la actual.");
            Game.UI.Pantallas.Muerte(RunState.Crystals, PlayerProgress.Essences, () =>
            {
                RunState.ResetRun();
                Game.UI.Pantallas.CargarEscena(destino);
            });
        }
    }
}
