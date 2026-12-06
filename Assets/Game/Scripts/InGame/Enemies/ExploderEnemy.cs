using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Mago Explosivo: si ve u oye al jugador camina hacia él. Al estar cerca (o tocarlo)
/// se detiene, parpadea durante fuseTime segundos y explota.
/// Animator: isChasing, isFusing (bool), dano (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ExploderEnemy : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private LayerMask playerLayer;

    [Header("Detection (Reduced Scale)")]
    [SerializeField] private Transform eyesPoint;
    [SerializeField] private float visionDistance = 2.5f;
    [SerializeField] private float hearingRadius = 1.5f;
    [SerializeField] private float loseTargetTime = 2.5f;

    [Header("Movement & Explosion")]
    [SerializeField] private float chaseSpeed = 5f;
    [Tooltip("Distancia al jugador a la que empieza la cuenta regresiva.")]
    [SerializeField] private float fuseDistance = 1f;
    [Tooltip("Segundos de parpadeo antes de explotar.")]
    [SerializeField] private float fuseTime = 1f;
    [SerializeField] private float explosionRadius = 1.8f;
    [SerializeField] private float explosionForce = 12f;
    [SerializeField] private GameObject explosionEffectPrefab;
    [SerializeField] private int explosionDamage = 2;

    [Header("Optional Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 0.5f;

    private Rigidbody2D rb;
    private Vector3 initialScale;
    private bool isChasing = false;
    private float chaseTimer = 0f;
    private bool isFusing = false;
    private float fuseTimer = 0f;
    private bool hasExploded = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        initialScale = transform.localScale;
    }

    private void Update()
    {
        if (isFusing)
        {
            fuseTimer -= Time.deltaTime;
            if (fuseTimer <= 0f)
                Explode();
        }
        else
        {
            DetectPlayer();
            UpdateTimers();
            CheckFuseDistance();
        }

        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (isChasing && !isFusing && player != null)
        {
            ChasePlayer();
        }
        else
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    private void DetectPlayer()
    {
        if (player == null) return;

        bool detected = false;

        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        float facingDirection = Mathf.Sign(transform.localScale.x);
        EnemyVision.Dibujar(origin, facingDirection, visionDistance);

        if (EnemyVision.VeAlJugador(origin, facingDirection, visionDistance))
        {
            detected = true;
        }

        if (!detected && player.CurrentNoiseRadius > 0f)
        {
            float distanceToPlayer = Vector2.Distance(transform.position, player.transform.position);
            if (distanceToPlayer <= hearingRadius + player.CurrentNoiseRadius)
            {
                detected = true;
            }
        }

        if (detected)
        {
            isChasing = true;
            chaseTimer = loseTargetTime;
        }
    }

    private void UpdateTimers()
    {
        if (isChasing)
        {
            chaseTimer -= Time.deltaTime;
            if (chaseTimer <= 0f)
            {
                isChasing = false;
            }
        }
    }

    private void CheckFuseDistance()
    {
        if (!isChasing || player == null) return;

        if (Vector2.Distance(transform.position, player.transform.position) <= fuseDistance)
            StartFuse();
    }

    private void StartFuse()
    {
        if (isFusing || hasExploded) return;
        isFusing = true;
        fuseTimer = fuseTime;
    }

    private void ChasePlayer()
    {
        float dx = player.transform.position.x - transform.position.x;
        // Jugador justo encima o debajo: quieto, sin girarse a cada frame.
        if (Mathf.Abs(dx) < EnemyVision.ZonaMuerta)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        float dir = Mathf.Sign(dx);
        rb.linearVelocity = new Vector2(dir * chaseSpeed, rb.linearVelocity.y);
        FlipSprite(dir);
    }

    private void FlipSprite(float directionX)
    {
        if (directionX > 0)
            transform.localScale = new Vector3(Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
        else if (directionX < 0)
            transform.localScale = new Vector3(-Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
    }

    private void UpdateAnimations()
    {
        if (animator == null) return;
        animator.SetBool("isChasing", isChasing && !isFusing);
        animator.SetBool("isFusing", isFusing);
        animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    /// <summary>EnemyHealth: al recibir un golpe va a por el jugador.</summary>
    private void AlRecibirGolpe()
    {
        isChasing = true;
        chaseTimer = loseTargetTime;
    }

    public void PlayHurt()
    {
        if (animator != null && !isFusing) animator.SetTrigger("dano");
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (player != null && collision.gameObject == player.gameObject)
        {
            StartFuse();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject)
        {
            StartFuse();
        }
    }

    private void Explode()
    {
        if (hasExploded) return;
        hasExploded = true;

        if (explosionEffectPrefab != null)
        {
            Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
        }

        Collider2D hitPlayer = Physics2D.OverlapCircle(transform.position, explosionRadius, playerLayer);
        if (hitPlayer != null)
        {
            Rigidbody2D playerRb = hitPlayer.GetComponent<Rigidbody2D>();
            if (playerRb != null)
            {
                Vector2 knockbackDir = (hitPlayer.transform.position - transform.position).normalized;
                knockbackDir.y = 0.5f;
                playerRb.linearVelocity = knockbackDir.normalized * explosionForce;
            }

            PlayerHealth playerHealth = hitPlayer.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(explosionDamage, transform.position);
            }
        }

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, hearingRadius);

        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, fuseDistance);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
