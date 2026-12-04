using UnityEngine;
using _Scripts.Player;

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
    [SerializeField] private float explosionRadius = 1.8f;
    [SerializeField] private float explosionForce = 12f;
    [SerializeField] private GameObject explosionEffectPrefab;
    [SerializeField] private int explosionDamage = 2;

    [Header("Optional Animator")]
    [SerializeField] private Animator animator;

    private Rigidbody2D rb;
    private Vector3 initialScale;
    private bool isChasing = false;
    private float chaseTimer = 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        initialScale = transform.localScale;
    }

    private void Update()
    {
        DetectPlayer();
        UpdateTimers();
        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (isChasing && player != null)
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
        Vector2 rayDirection = new Vector2(facingDirection, 0f);

        RaycastHit2D hit = Physics2D.Raycast(origin, rayDirection, visionDistance, playerLayer);
        Debug.DrawRay(origin, rayDirection * visionDistance, Color.red);

        if (hit.collider != null)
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

    private void ChasePlayer()
    {
        float dir = Mathf.Sign(player.transform.position.x - transform.position.x);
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
        animator.SetBool("isChasing", isChasing);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (player != null && collision.gameObject == player.gameObject)
        {
            Explode();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject)
        {
            Explode();
        }
    }

    private void Explode()
    {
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

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}