using System.Collections.Generic;
using UnityEngine;

public class SwordHitbox : MonoBehaviour
{
    [SerializeField] private LayerMask enemyLayer;

    private int currentDamage;
    private float currentKnockback;
    private Collider2D swordCollider;
    private HashSet<EnemyHealth> hitEnemies = new HashSet<EnemyHealth>();

    private void Awake()
    {
        swordCollider = GetComponent<Collider2D>();
        if (swordCollider != null)
        {
            swordCollider.enabled = false;
        }
    }

    public void PrepareAttack(int damage, float knockback)
    {
        currentDamage = damage;
        currentKnockback = knockback;
        hitEnemies.Clear();
    }

    public void EnableHitbox()
    {
        hitEnemies.Clear();
        if (swordCollider != null)
        {
            swordCollider.enabled = true;
        }
    }

    public void DisableHitbox()
    {
        if (swordCollider != null)
        {
            swordCollider.enabled = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & enemyLayer) == 0) return;

        EnemyHealth health = other.GetComponent<EnemyHealth>();
        if (health != null && !hitEnemies.Contains(health))
        {
            hitEnemies.Add(health);
            float facingDir = Mathf.Sign(transform.root.localScale.x);
            health.TakeDamage(currentDamage, new Vector2(facingDir, 0.3f), currentKnockback);
        }
    }
}