using Game.Audio;
using UnityEngine;

/// <summary>
/// Ataque cuerpo a cuerpo común a los enemigos (zarpazo del Mirón, mordisco del Oyente, golpe del Centinela).
/// El script de comportamiento pregunta CanAttack, se voltea hacia el jugador y llama StartAttack.
/// Dispara el trigger "ataque" del Animator; tras windup segundos revisa el área de golpe, quita corazones (PlayerHealth) y empuja al jugador.
/// </summary>
[DisallowMultipleComponent]
public class EnemyMeleeAttack : MonoBehaviour
{
    [SerializeField] private LayerMask playerLayer;

    [Tooltip("Distancia horizontal al jugador para empezar el ataque.")]
    [SerializeField] private float attackRange = 1f;
    [SerializeField] private float maxHeightDifference = 1.5f;
    [Tooltip("También ataca si su cuerpo está a menos de esto del jugador (los colliders no dejan acercar más los centros).")]
    [SerializeField] private float contactMargin = 0.2f;

    [Tooltip("Segundos desde que empieza la animación hasta el impacto.")]
    [SerializeField] private float windup = 0.3f;
    [Tooltip("Duración total de la animación de ataque.")]
    [SerializeField] private float duration = 0.6f;
    [SerializeField] private float cooldown = 1f;

    [SerializeField] private Transform hitPoint;
    [SerializeField] private float hitRadius = 0.6f;
    [SerializeField] private float hitForce = 8f;
    [Tooltip("Corazones que quita el golpe.")]
    [SerializeField] private int damage = 1;

    [Header("Onda de choque (Centinela Corrupto)")]
    [Tooltip("Fotogramas de la onda que sale por el suelo al golpear. Vacío = sin onda.")]
    [SerializeField] private Sprite[] ondaChoque;
    [SerializeField] private int danoOnda = 10;
    [SerializeField] private float velocidadOnda = 5f;
    [SerializeField] private float escalaOnda = 0.6f;
    [Tooltip("Distancia que recorre la onda antes de deshacerse.")]
    [SerializeField] private float alcanceOnda = 5f;

    [SerializeField] private Animator animator;

    public bool IsAttacking { get; private set; }
    public float AttackRange => attackRange;

    private float timer;
    private float cooldownTimer;
    private Collider2D body;
    private Transform cachedTarget;
    private Collider2D cachedTargetCollider;
    private bool hitDone;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        foreach (var c in GetComponents<Collider2D>())
            if (!c.isTrigger) { body = c; break; }
    }

    public bool CanAttack(Transform target)
    {
        if (IsAttacking || cooldownTimer > 0f) return false;
        return InRange(target);
    }

    /// <summary>¿Está el objetivo a distancia de golpe? (sin mirar el cooldown). Sirve para dejar de perseguir.</summary>
    public bool InRange(Transform target)
    {
        if (target == null) return false;
        Vector2 d = target.position - transform.position;
        if (Mathf.Abs(d.y) > maxHeightDifference) return false;
        if (Mathf.Abs(d.x) <= attackRange) return true;

        // Cuerpo a cuerpo: con los dos colliders pegados los centros quedan más lejos que attackRange.
        if (target != cachedTarget)
        {
            cachedTarget = target;
            cachedTargetCollider = target.GetComponent<Collider2D>();
        }
        if (body == null || cachedTargetCollider == null || !cachedTargetCollider.enabled) return false;
        ColliderDistance2D dist = Physics2D.Distance(body, cachedTargetCollider);
        return dist.isValid && dist.distance <= contactMargin;
    }

    public void StartAttack()
    {
        if (IsAttacking) return;
        IsAttacking = true;
        hitDone = false;
        timer = 0f;
        Sonido.DeEnemigo(gameObject, "ataque", null);
        if (animator != null) animator.SetTrigger("ataque");
    }

    /// <summary>Interrumpe el ataque (p. ej. al recibir un golpe).</summary>
    public void Cancel()
    {
        if (!IsAttacking) return;
        IsAttacking = false;
        cooldownTimer = cooldown;
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
        if (!IsAttacking) return;

        timer += Time.deltaTime;

        if (!hitDone && timer >= windup)
        {
            hitDone = true;
            DoHit();
        }

        if (timer >= duration)
        {
            IsAttacking = false;
            cooldownTimer = cooldown;
        }
    }

    private Vector2 HitCenter()
    {
        if (hitPoint != null) return hitPoint.position;
        // Altura del golpe ligada al cuerpo (norma pixel art: 0,6 × 0,723).
        return (Vector2)transform.position + new Vector2(Mathf.Sign(transform.localScale.x) * attackRange * 0.7f, 0.43f);
    }

    /// <summary>Onda pequeña por el suelo hacia donde mira (solo si tiene fotogramas de onda).</summary>
    private void LanzarOnda()
    {
        if (ondaChoque == null || ondaChoque.Length == 0) return;
        int dir = transform.localScale.x >= 0f ? 1 : -1;
        Vector2 pie = transform.position;
        var col = GetComponent<Collider2D>();
        if (col != null) pie = new Vector2(col.bounds.center.x, col.bounds.min.y);
        BossShockwave.Lanzar(pie + Vector2.right * dir * 0.5f, dir, ondaChoque, escalaOnda, velocidadOnda,
            pie.x + dir * alcanceOnda, alcanceOnda / Mathf.Max(0.1f, velocidadOnda), true, danoOnda,
            new Vector2(6f, 7f), playerLayer, 20);
    }

    private void DoHit()
    {
        LanzarOnda();
        Collider2D hit = Physics2D.OverlapCircle(HitCenter(), hitRadius, playerLayer);
        if (hit == null) return;

        // Mismo camino que los jefes: corazones con PlayerHealth (respeta su invulnerabilidad) y luego el empuje.
        var player = hit.GetComponentInParent<_Scripts.Player.PlayerMovement>();
        if (player != null)
        {
            Vector2 dir = new Vector2(Mathf.Sign(hit.transform.position.x - transform.position.x), 0.6f).normalized;
            BossBase.GolpearJugador(player, damage, transform.position, dir * hitForce);
            return;
        }

        Rigidbody2D playerRb = hit.attachedRigidbody;
        if (playerRb != null)
        {
            Vector2 dir = new Vector2(Mathf.Sign(hit.transform.position.x - transform.position.x), 0.6f).normalized;
            playerRb.linearVelocity = dir * hitForce;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(HitCenter(), hitRadius);
    }
}
