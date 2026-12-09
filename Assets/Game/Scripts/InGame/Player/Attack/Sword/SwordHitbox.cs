using System.Collections.Generic;
using Game.Combat;
using Game.Progress;
using UnityEngine;

/// <summary>
/// Golpe de la espada. PlayerAttack abre la ventana de golpe (EnableHitbox) y la cierra (DisableHitbox).
/// Mientras está abierta, cada paso de física busca enemigos dentro de la forma del collider de la espada
/// (aunque la animación lo tenga apagado) y les quita vida una sola vez por ataque.
/// El collider es trigger: nunca empuja físicamente a nadie.
/// También golpea a los jefes (BossBase.RecibirDano) con el mismo daño, una vez por ataque.
///
/// Cuando un ataque acierta (High Concept):
///   - el arma pierde 1 hit de durabilidad (RunState.UseWeaponHit);
///   - el jugador gana corrupción (+5, +2 con la Vestidura corrupta);
///   - con el Aceite de fuego activo: +5 de daño y quemadura de 2 por segundo durante 3 s;
///   - con Drenar preparado: el jugador se cura el 50 % del daño de ese golpe.
/// </summary>
public class SwordHitbox : MonoBehaviour
{
    [SerializeField] private LayerMask enemyLayer;

    private int currentDamage;
    private float currentKnockback;
    private bool active;
    private bool landedThisAttack;
    private Vector2 sizeMultiplier = Vector2.one;
    private Collider2D swordCollider;
    private readonly HashSet<Component> hitTargets = new HashSet<Component>();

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
        hitTargets.Clear();
        landedThisAttack = false;
    }

    /// <summary>Alcance del arma: x = largo (Lanza), y = alto (Guadaña, golpe en arco).</summary>
    public void SetReach(float x, float y)
    {
        sizeMultiplier = new Vector2(Mathf.Max(0.1f, x), Mathf.Max(0.1f, y));
    }

    public void EnableHitbox()
    {
        hitTargets.Clear();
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
            Component target = CombatUtil.TargetOf(other);
            if (target == null || !hitTargets.Add(target)) continue;

            int damage = currentDamage;
            bool fire = PlayerPotions.FireOilActive;
            if (fire) damage += PlayerPotions.FireOilBonusDamage;

            float facingDir = Mathf.Sign(transform.root.localScale.x);
            CombatUtil.Damage(target, damage, new Vector2(facingDir, 0.3f), currentKnockback);
            CombatFx.Chispas(other.bounds.center, fire ? new Color(1f, 0.55f, 0.15f) : CombatFx.Impacto,
                fire ? 8 : 6, 3.5f, new Vector2(facingDir, 0.3f), 100f, 0.25f);

            if (fire) BurnEffect.Apply(target, PlayerPotions.BurnDamagePerSecond, PlayerPotions.BurnDuration);

            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (abilities != null) abilities.OnSwordDamage(damage);

            if (!landedThisAttack)
            {
                landedThisAttack = true;
                RunState.UseWeaponHit();
                if (PlayerCorruption.Instance != null) PlayerCorruption.Instance.OnSwordHit();
            }
        }
    }

    /// <summary>Enemigos dentro de la forma de la espada, sin depender de que el collider esté encendido.</summary>
    private Collider2D[] Query()
    {
        Vector3 s = transform.lossyScale;
        Vector2 scale = Vector2.Scale(new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y)), sizeMultiplier);
        float angle = transform.eulerAngles.z;

        switch (swordCollider)
        {
            case CapsuleCollider2D cap:
                return Physics2D.OverlapCapsuleAll(Center(cap.offset, cap.size), Vector2.Scale(cap.size, scale),
                    cap.direction, angle, enemyLayer);
            case BoxCollider2D box:
                return Physics2D.OverlapBoxAll(Center(box.offset, box.size), Vector2.Scale(box.size, scale),
                    angle, enemyLayer);
            case CircleCollider2D circle:
                return Physics2D.OverlapCircleAll(transform.TransformPoint(circle.offset),
                    circle.radius * Mathf.Max(scale.x, scale.y), enemyLayer);
            default:
                return Physics2D.OverlapCircleAll(transform.position, 0.5f * Mathf.Max(sizeMultiplier.x, sizeMultiplier.y), enemyLayer);
        }
    }

    /// <summary>
    /// Centro de la forma agrandada: crece hacia delante (no hacia el jugador), así la Lanza llega más lejos
    /// sin golpear por detrás.
    /// </summary>
    private Vector2 Center(Vector2 offset, Vector2 size)
    {
        float extraX = size.x * (sizeMultiplier.x - 1f) * 0.5f;
        float facing = Mathf.Sign(transform.lossyScale.x);
        return transform.TransformPoint(offset) + new Vector3(extraX * facing * Mathf.Abs(transform.lossyScale.x), 0f, 0f);
    }
}
