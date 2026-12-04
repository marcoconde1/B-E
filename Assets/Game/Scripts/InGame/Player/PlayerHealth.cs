using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace _Scripts.Player
{
    public class PlayerHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 5;
        [SerializeField] private float invulnerabilityDuration = 1.2f;
        [SerializeField] private float knockbackForce = 8f;
        [SerializeField] private float knockbackDuration = 0.2f;

        [Header("UI")]
        [SerializeField] private Image[] healthIcons;

        private int currentHealth;
        private bool isInvulnerable;
        private Rigidbody2D rb;
        private SpriteRenderer[] allSprites;

        public bool IsKnockedBack { get; private set; }
        public bool IsInvulnerable => isInvulnerable;
        public bool IsDead => currentHealth <= 0;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;

        private void Awake()
        {
            currentHealth = maxHealth;
            rb = GetComponent<Rigidbody2D>();
            allSprites = GetComponentsInChildren<SpriteRenderer>(true);
            UpdateHealthUI();
        }

        public void TakeDamage(int damage, Vector2 damageSourcePosition)
        {
            if (isInvulnerable || currentHealth <= 0) return;

            currentHealth = Mathf.Max(0, currentHealth - damage);
            UpdateHealthUI();

            if (currentHealth <= 0)
            {
                Die();
                return;
            }

            StartCoroutine(ApplyKnockback(damageSourcePosition));
            StartCoroutine(InvulnerabilityFlash());
        }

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

        private void UpdateHealthUI()
        {
            if (healthIcons == null || healthIcons.Length == 0) return;

            for (int i = 0; i < healthIcons.Length; i++)
            {
                if (healthIcons[i] != null)
                {
                    healthIcons[i].enabled = i < currentHealth;
                }
            }
        }

        private void Die()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}