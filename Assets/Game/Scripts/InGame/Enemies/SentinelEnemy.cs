using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Centinela de la Ciudadela: patrulla despacio entre PuntoA y PuntoB. Si ve al jugador camina hacia él
/// y, al tenerlo a distancia, lanza un golpe pesado con anticipación larga (EnemyMeleeAttack).
/// Animator: isWalking (bool), ataque / dano / bloqueo (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(EnemyMeleeAttack))]
public class SentinelEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float patrolSpeed = 1.2f;
    [SerializeField] private float chaseSpeed = 1.8f;
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;

    [Header("Vision")]
    [SerializeField] private float visionDistance = 5f;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private Transform eyesPoint;
    [SerializeField] private float loseTargetTime = 2f;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 0.3f;

    private Rigidbody2D rb;
    private EnemyMeleeAttack attack;
    private PlayerMovement player;
    private Transform currentTargetPoint;
    private Vector3 initialScale;
    private bool isChasing;
    private float loseTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        attack = GetComponent<EnemyMeleeAttack>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        player = FindAnyObjectByType<PlayerMovement>();
        initialScale = transform.localScale;
    }

    private void Start()
    {
        currentTargetPoint = pointB;
        if (pointA != null) pointA.parent = null;
        if (pointB != null) pointB.parent = null;
    }

    private void Update()
    {
        if (!attack.IsAttacking)
        {
            CheckForPlayer();

            if (isChasing && player != null && attack.CanAttack(player.transform))
            {
                FlipSprite(player.transform.position.x - transform.position.x);
                attack.StartAttack();
            }
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", !attack.IsAttacking && Mathf.Abs(rb.linearVelocity.x) > 0.05f);
            animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
        }
    }

    private void FixedUpdate()
    {
        if (attack.IsAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
        else if (isChasing && player != null)
        {
            float dx = player.transform.position.x - transform.position.x;
            float dir = Mathf.Sign(dx);
            if (Mathf.Abs(dx) < EnemyVision.ZonaMuerta)
            {
                // Jugador justo encima o debajo: quieto, sin girarse a cada frame.
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }
            FlipSprite(dir);
            // se planta al llegar a distancia de golpe
            float speed = Mathf.Abs(dx) > attack.AttackRange * 0.8f ? chaseSpeed : 0f;
            rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
        }
        else
        {
            Patrol();
        }
    }

    private void CheckForPlayer()
    {
        float facing = Mathf.Sign(transform.localScale.x);
        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        EnemyVision.Dibujar(origin, facing, visionDistance);

        if (EnemyVision.VeAlJugador(origin, facing, visionDistance))
        {
            isChasing = true;
            loseTimer = loseTargetTime;
        }
        else if (isChasing)
        {
            loseTimer -= Time.deltaTime;
            if (loseTimer <= 0f) isChasing = false;
        }
    }

    private void Patrol()
    {
        if (currentTargetPoint == null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float dx = currentTargetPoint.position.x - transform.position.x;
        float dir = Mathf.Sign(dx);
        rb.linearVelocity = new Vector2(dir * patrolSpeed, rb.linearVelocity.y);
        FlipSprite(dir);

        if (Mathf.Abs(dx) < 0.3f)
            currentTargetPoint = currentTargetPoint == pointA ? pointB : pointA;
    }

    private void FlipSprite(float directionX)
    {
        if (directionX > 0)
            transform.localScale = new Vector3(Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
        else if (directionX < 0)
            transform.localScale = new Vector3(-Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
    }

    /// <summary>EnemyHealth: al recibir un golpe se gira hacia el jugador y va a por él.</summary>
    private void AlRecibirGolpe()
    {
        if (player == null) return;
        isChasing = true;
        loseTimer = loseTargetTime * 2f;
        FlipSprite(player.transform.position.x - transform.position.x);
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null) animator.SetTrigger("dano");
    }
}
