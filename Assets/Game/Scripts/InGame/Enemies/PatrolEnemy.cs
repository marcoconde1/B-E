using UnityEngine;

/// <summary>
/// El Mirón: patrulla entre PuntoA y PuntoB y, si ve al jugador, carga contra él. Al alcanzarlo da un zarpazo
/// (EnemyMeleeAttack, opcional).
/// Animator: isChasing (bool), ataque / dano (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PatrolEnemy : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float chaseSpeed = 4f;
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;

    [Header("Vision Settings")]
    [SerializeField] private float visionDistance = 5f;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private Transform eyesPoint;
    [Tooltip("Segundos que sigue cargando después de dejar de ver al jugador.")]
    [SerializeField] private float loseTargetTime = 1f;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 0.6f;

    private Rigidbody2D rb;
    private EnemyMeleeAttack attack;
    private Transform currentTargetPoint;
    private Transform playerTransform;
    private bool isChasing = false;
    private float loseTimer;
    private Vector3 initialScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        attack = GetComponent<EnemyMeleeAttack>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        initialScale = transform.localScale;
    }

    private void Start()
    {
        currentTargetPoint = pointB;

        // Los puntos vienen como hijos en el prefab: se sueltan para que no se muevan con el enemigo.
        if (pointA != null) pointA.parent = null;
        if (pointB != null) pointB.parent = null;
    }

    private void Update()
    {
        if (attack != null && attack.IsAttacking) return;

        CheckForPlayer();

        if (isChasing && attack != null && playerTransform != null && attack.CanAttack(playerTransform))
        {
            FlipSprite(playerTransform.position.x - transform.position.x);
            attack.StartAttack();
        }

        if (animator != null)
        {
            animator.SetBool("isChasing", isChasing);
            animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
        }
    }

    private void FixedUpdate()
    {
        if (attack != null && attack.IsAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
        else if (isChasing && playerTransform != null)
        {
            ChasePlayer();
        }
        else
        {
            Patrol();
        }
    }

    private void CheckForPlayer()
    {
        float facingDirection = Mathf.Sign(transform.localScale.x);
        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        EnemyVision.Dibujar(origin, facingDirection, visionDistance);

        if (EnemyVision.VeAlJugador(origin, facingDirection, visionDistance))
        {
            isChasing = true;
            playerTransform = EnemyVision.Jugador.transform;
            loseTimer = loseTargetTime;
        }
        else if (isChasing)
        {
            loseTimer -= Time.deltaTime;
            if (loseTimer <= 0f)
            {
                isChasing = false;
                playerTransform = null;
            }
        }
    }

    private void Patrol()
    {
        if (currentTargetPoint == null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        Vector2 targetDirection = (currentTargetPoint.position - transform.position).normalized;

        rb.linearVelocity = new Vector2(targetDirection.x * patrolSpeed, rb.linearVelocity.y);

        FlipSprite(targetDirection.x);

        if (Mathf.Abs(currentTargetPoint.position.x - transform.position.x) < 0.5f)
        {
            currentTargetPoint = currentTargetPoint == pointA ? pointB : pointA;
        }
    }

    private void ChasePlayer()
    {
        Vector2 targetDirection = (playerTransform.position - transform.position).normalized;
        // Jugador justo encima o debajo: quieto, sin girarse a cada frame.
        if (Mathf.Abs(playerTransform.position.x - transform.position.x) < EnemyVision.ZonaMuerta)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        FlipSprite(targetDirection.x);

        // Cerca: se planta mirando al jugador y ataca (Update lanza el zarpazo en cuanto acaba el cooldown).
        // Lejos: lo persigue.
        if (attack != null && attack.InRange(playerTransform))
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        rb.linearVelocity = new Vector2(targetDirection.x * chaseSpeed, rb.linearVelocity.y);
    }

    private void FlipSprite(float directionX)
    {
        if (directionX > 0)
        {
            transform.localScale = new Vector3(Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
        }
        else if (directionX < 0)
        {
            transform.localScale = new Vector3(-Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
        }
    }

    /// <summary>EnemyHealth: al recibir un golpe va a por el jugador aunque no lo viera.</summary>
    private void AlRecibirGolpe()
    {
        if (EnemyVision.Jugador == null) return;
        isChasing = true;
        playerTransform = EnemyVision.Jugador.transform;
        loseTimer = loseTargetTime * 2f;
        FlipSprite(playerTransform.position.x - transform.position.x);
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null) animator.SetTrigger("dano");
    }
}
