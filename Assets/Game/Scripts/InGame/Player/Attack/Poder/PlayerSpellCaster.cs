using UnityEngine;

namespace _Scripts.Player
{
    public class PlayerSpellCaster : MonoBehaviour
    {
        [Header("Spell Settings")]
        [SerializeField] private KeyCode castKey = KeyCode.Z;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private Transform castPoint;
        [SerializeField] private float castCooldown = 0.5f;
        [SerializeField] private Animator animator;

        [Header("Energy / Soul Settings")]
        [SerializeField] private bool requireEnergy = false;
        [SerializeField] private int maxEnergy = 100;
        [SerializeField] private int spellCost = 33;

        private int currentEnergy;
        private float cooldownTimer;
        private Rigidbody2D rb;
        private PlayerHealth playerHealth;
        private bool hasCastParam;

        public int CurrentEnergy => currentEnergy;
        public int MaxEnergy => maxEnergy;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            playerHealth = GetComponent<PlayerHealth>();
            currentEnergy = maxEnergy;
            hasCastParam = HasAnimatorParameter("castSpell");
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            if (Input.GetKeyDown(castKey) && CanCast())
            {
                CastVengefulSpirit();
            }
        }

        private bool CanCast()
        {
            if (projectilePrefab == null || cooldownTimer > 0f) return false;
            if (playerHealth != null && (playerHealth.IsKnockedBack || playerHealth.IsDead)) return false;
            if (requireEnergy && currentEnergy < spellCost) return false;
            return true;
        }

        private void CastVengefulSpirit()
        {
            cooldownTimer = castCooldown;

            if (requireEnergy)
            {
                currentEnergy = Mathf.Max(0, currentEnergy - spellCost);
            }

            if (rb != null && rb.linearVelocity.y < 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            }

            if (hasCastParam)
            {
                animator.SetTrigger("castSpell");
            }

            Vector3 spawnPos = castPoint != null ? castPoint.position : transform.position;
            float facingDir = Mathf.Sign(transform.localScale.x);

            GameObject spellInstance = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            VengefulSpiritProjectile projectile = spellInstance.GetComponent<VengefulSpiritProjectile>();
            if (projectile != null)
            {
                projectile.Launch(facingDir);
            }
        }

        public void AddEnergy(int amount)
        {
            currentEnergy = Mathf.Clamp(currentEnergy + amount, 0, maxEnergy);
        }

        private bool HasAnimatorParameter(string paramName)
        {
            if (animator == null) return false;
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == paramName) return true;
            }
            return false;
        }
    }
}