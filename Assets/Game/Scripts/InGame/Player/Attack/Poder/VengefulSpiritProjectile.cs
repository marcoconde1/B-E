using System.Collections.Generic;
using UnityEngine;

public class VengefulSpiritProjectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private float speed = 16f;
    [SerializeField] private int damage = 2;
    [SerializeField] private float knockbackForce = 6f;
    [SerializeField] private float lifeTime = 1.5f;
    [SerializeField] private bool pierceEnemies = true;

    [Header("Layers")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private LayerMask wallLayer;

    private float direction = 1f;
    private Rigidbody2D rb;
    private HashSet<GameObject> hitTargets = new HashSet<GameObject>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void Launch(float facingDirection)
    {
        direction = Mathf.Sign(facingDirection);

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * direction;
        transform.localScale = scale;

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(direction * speed, 0f);
        }

        Destroy(gameObject, lifeTime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        int otherLayerMask = 1 << other.gameObject.layer;

        if ((otherLayerMask & wallLayer) != 0)
        {
            Destroy(gameObject);
            return;
        }

        if ((otherLayerMask & enemyLayer) != 0)
        {
            GameObject rootTarget = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            if (hitTargets.Contains(rootTarget)) return;
            hitTargets.Add(rootTarget);

            EnemyHealth enemyHealth = other.GetComponentInParent<EnemyHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damage, new Vector2(direction, 0.2f), knockbackForce);
            }

            BossBase boss = other.GetComponentInParent<BossBase>();
            if (boss != null)
            {
                boss.RecibirDano(damage * 10f);
            }

            if (!pierceEnemies)
            {
                Destroy(gameObject);
            }
        }
    }
}