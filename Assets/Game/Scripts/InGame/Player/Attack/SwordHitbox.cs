using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Golpe de la espada. PlayerAttack abre la ventana de golpe (EnableHitbox) y la cierra (DisableHitbox).
/// Mientras está abierta, cada paso de física busca enemigos dentro de la forma del collider de la espada
/// (aunque la animación lo tenga apagado) y les quita vida una sola vez por ataque.
/// El collider es trigger: nunca empuja físicamente a nadie.
/// </summary>
public class SwordHitbox : MonoBehaviour
{
    [SerializeField] private LayerMask enemyLayer;

    private int currentDamage;
    private float currentKnockback;
    private bool active;
    private Collider2D swordCollider;
    private readonly HashSet<EnemyHealth> hitEnemies = new HashSet<EnemyHealth>();

    private void Awake()
    {
        swordCollider = GetComponent<Collider2D>();
        if (swordCollider != null)
        {
            swordCollider.isTrigger = true;
            swordCollider.enabled = false;
        }
        if (enemyLayer.value == 0) enemyLayer = LayerMask.GetMask("Enemy");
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
        active = true;
    }

    public void DisableHitbox()
    {
        active = false;
    }

    private void FixedUpdate()
    {
        if (!active) return;

        foreach (Collider2D other in Query())
        {
            if (other == null) continue;
            EnemyHealth health = other.GetComponentInParent<EnemyHealth>();
            if (health == null || health.IsDead || hitEnemies.Contains(health)) continue;

            hitEnemies.Add(health);
            float facingDir = Mathf.Sign(transform.root.localScale.x);
            health.TakeDamage(currentDamage, new Vector2(facingDir, 0.3f), currentKnockback);
        }
    }

    /// <summary>Enemigos dentro de la forma de la espada, sin depender de que el collider esté encendido.</summary>
    private Collider2D[] Query()
    {
        Vector3 s = transform.lossyScale;
        Vector2 scale = new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y));
        float angle = transform.eulerAngles.z;

        switch (swordCollider)
        {
            case CapsuleCollider2D cap:
                return Physics2D.OverlapCapsuleAll(transform.TransformPoint(cap.offset), Vector2.Scale(cap.size, scale),
                    cap.direction, angle, enemyLayer);
            case BoxCollider2D box:
                return Physics2D.OverlapBoxAll(transform.TransformPoint(box.offset), Vector2.Scale(box.size, scale),
                    angle, enemyLayer);
            case CircleCollider2D circle:
                return Physics2D.OverlapCircleAll(transform.TransformPoint(circle.offset),
                    circle.radius * Mathf.Max(scale.x, scale.y), enemyLayer);
            default:
                return Physics2D.OverlapCircleAll(transform.position, 0.5f, enemyLayer);
        }
    }
}
