using Game.Audio;
using UnityEngine;
using _Scripts.Player;

/// <summary>
/// El Oyente: duerme en su sitio; si oye al jugador despierta, patrulla y lo persigue. De cerca muerde
/// (EnemyMeleeAttack, opcional).
/// Animator: isCrouched, isWalking, isChasing (bool), ataque / dano (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class HearingEnemy : MonoBehaviour
{
    private enum EnemyState { Crouched, Patrol, Chase }

    [Header("Target")]
    [SerializeField] private PlayerMovement player;

    [Header("Hearing Radii")]
    [SerializeField] private float suspicionRadius = 4f;
    [SerializeField] private float chaseRadius = 1.5f;

    [Header("Movement & Timers")]
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float chaseSpeed = 4.5f;
    [SerializeField] private float patrolRange = 3f;
    [SerializeField] private float patrolDuration = 5f;
    [SerializeField] private float loseTargetTime = 2f;

    [Header("Salto-embestida (Gran Oyente)")]
    [Tooltip("Si el jugador está a menos de esto (y fuera de su alcance de mordisco) salta hacia él. 0 = no salta.")]
    [SerializeField] private float distanciaEmbestida = 0f;
    [SerializeField] private Vector2 fuerzaEmbestida = new Vector2(6f, 4f);
    [SerializeField] private float recargaEmbestida = 2.5f;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 3.7f;

    private Rigidbody2D rb;
    private EnemyJump salto;
    private EnemyMeleeAttack attack;
    private EnemyState currentState = EnemyState.Crouched;
    private Vector2 homePosition;
    private Vector3 initialScale;

    private float stateTimer;
    private int patrolDirection = 1;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        salto = GetComponent<EnemyJump>();
        attack = GetComponent<EnemyMeleeAttack>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        initialScale = transform.localScale;
    }

    private void Start()
    {
        homePosition = transform.position;
    }

    private EnemyState estadoAnterior = EnemyState.Crouched;

    private void Update()
    {
        // Te acaba de oír (o le has pegado): pasa a perseguirte.
        if (currentState == EnemyState.Chase && estadoAnterior != EnemyState.Chase) Sonido.Alerta(gameObject);
        estadoAnterior = currentState;

        if (attack == null || !attack.IsAttacking)
        {
            ListenToPlayer();
            UpdateTimers();

            if (currentState == EnemyState.Chase && attack != null && player != null && attack.CanAttack(player.transform))
            {
                FlipSprite(player.transform.position.x - transform.position.x);
                attack.StartAttack();
            }
        }
        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (attack != null && attack.IsAttacking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        switch (currentState)
        {
            case EnemyState.Crouched:
                HandleCrouched();
                break;
            case EnemyState.Patrol:
                HandlePatrol();
                break;
            case EnemyState.Chase:
                HandleChase();
                break;
        }
    }

    private void ListenToPlayer()
    {
        if (player == null) return;

        // Pegado a él (aunque vayas agachado y sin ruido): se despierta y ataca.
        if (attack != null && attack.InRange(player.transform))
        {
            currentState = EnemyState.Chase;
            stateTimer = loseTargetTime;
            return;
        }

        if (player.CurrentNoiseRadius > 0f)
        {
            float distanceToPlayer = Vector2.Distance(transform.position, player.transform.position);

            if (distanceToPlayer <= chaseRadius + player.CurrentNoiseRadius)
            {
                currentState = EnemyState.Chase;
                stateTimer = loseTargetTime;
            }
            else if (distanceToPlayer <= suspicionRadius + player.CurrentNoiseRadius)
            {
                if (currentState != EnemyState.Chase)
                {
                    currentState = EnemyState.Patrol;
                    stateTimer = patrolDuration;
                }
            }
        }
    }

    private void UpdateTimers()
    {
        if (currentState == EnemyState.Patrol)
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f)
            {
                currentState = EnemyState.Crouched;
            }
        }
        else if (currentState == EnemyState.Chase)
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f)
            {
                currentState = EnemyState.Patrol;
                stateTimer = patrolDuration;
            }
        }
    }

    private void HandleCrouched()
    {
        float distanceToHome = homePosition.x - transform.position.x;
        if (Mathf.Abs(distanceToHome) > 0.2f)
        {
            float dir = Mathf.Sign(distanceToHome);
            rb.linearVelocity = new Vector2(dir * patrolSpeed, rb.linearVelocity.y);
            FlipSprite(dir);
        }
        else
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    private void HandlePatrol()
    {
        if (transform.position.x >= homePosition.x + patrolRange)
            patrolDirection = -1;
        else if (transform.position.x <= homePosition.x - patrolRange)
            patrolDirection = 1;
        // Parado en el borde de un vacío que no puede saltar: da la vuelta en vez de quedarse ahí.
        if (salto != null && salto.ParadoEnBorde && salto.IsGrounded)
            patrolDirection = -(int)Mathf.Sign(transform.localScale.x);

        rb.linearVelocity = new Vector2(patrolDirection * patrolSpeed, rb.linearVelocity.y);
        FlipSprite(patrolDirection);
    }

    private float embestidaTimer;
    private float enEmbestida;

    private void HandleChase()
    {
        if (player == null) return;
        if (salto != null) salto.Perseguir(player.transform);
        if (embestidaTimer > 0f) embestidaTimer -= Time.fixedDeltaTime;
        if (enEmbestida > 0f) { enEmbestida -= Time.fixedDeltaTime; return; } // en el aire: no frena el salto

        float distX = player.transform.position.x - transform.position.x;
        if (distanciaEmbestida > 0f && embestidaTimer <= 0f && Mathf.Abs(rb.linearVelocity.y) < 0.05f
            && Mathf.Abs(distX) <= distanciaEmbestida && (attack == null || !attack.InRange(player.transform)))
        {
            float d = Mathf.Sign(distX);
            FlipSprite(d);
            rb.linearVelocity = new Vector2(d * fuerzaEmbestida.x, fuerzaEmbestida.y);
            if (animator != null) animator.SetTrigger("salto"); // animación salto_embestida (Gran Oyente)
            embestidaTimer = recargaEmbestida;
            enEmbestida = 0.35f;
            return;
        }

        float dx = player.transform.position.x - transform.position.x;
        // Jugador justo encima o debajo: se queda quieto (si no, el signo de dx cambia cada frame y tiembla).
        if (Mathf.Abs(dx) < EnemyVision.ZonaMuerta)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        float dir = Mathf.Sign(dx);
        FlipSprite(dir);
        // Cerca: se planta y muerde; lejos: lo persigue.
        if (attack != null && attack.InRange(player.transform))
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }
        rb.linearVelocity = new Vector2(dir * chaseSpeed, rb.linearVelocity.y);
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

        bool isAtHome = Mathf.Abs(homePosition.x - transform.position.x) <= 0.2f;
        animator.SetBool("isCrouched", currentState == EnemyState.Crouched && isAtHome);
        animator.SetBool("isWalking", Mathf.Abs(rb.linearVelocity.x) > 0.1f);
        animator.SetBool("isChasing", currentState == EnemyState.Chase);
        animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
    }

    /// <summary>EnemyHealth: un golpe lo despierta y lo pone a perseguir aunque no hayas hecho ruido.</summary>
    private void AlRecibirGolpe()
    {
        currentState = EnemyState.Chase;
        stateTimer = loseTargetTime * 2f;
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null) animator.SetTrigger("dano");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, suspicionRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, chaseRadius);
    }
}