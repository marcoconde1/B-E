using UnityEngine;
using UnityEngine.UI;

namespace _Scripts.UI
{
    public class HealthBarUI : MonoBehaviour
    {
        [Header("Bar Images")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image damageTrailImage;

        [Header("Animation Settings")]
        [SerializeField] private float trailDelay = 0.35f;
        [SerializeField] private float trailDrainSpeed = 0.8f;

        private float targetFill = 1f;
        private float delayTimer;

        public void SetHealth(int currentHealth, int maxHealth)
        {
            float newFill = Mathf.Clamp01((float)currentHealth / maxHealth);

            if (newFill < targetFill)
            {
                delayTimer = trailDelay;
            }
            else if (damageTrailImage != null)
            {
                damageTrailImage.fillAmount = newFill;
            }

            targetFill = newFill;

            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = targetFill;
            }
        }

        private void Update()
        {
            if (damageTrailImage == null) return;

            if (damageTrailImage.fillAmount > targetFill)
            {
                if (delayTimer > 0f)
                {
                    delayTimer -= Time.deltaTime;
                }
                else
                {
                    damageTrailImage.fillAmount = Mathf.MoveTowards(
                        damageTrailImage.fillAmount,
                        targetFill,
                        trailDrainSpeed * Time.deltaTime
                    );
                }
            }
        }
    }
}