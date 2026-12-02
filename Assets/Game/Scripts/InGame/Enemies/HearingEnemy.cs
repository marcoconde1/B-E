using UnityEngine;
using _Scripts.Player;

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

    [Header("Animator")]
    [SerializeField] private Animator animator;

    private Rigidbody2D rb;
    private EnemyState currentState = EnemyState.Crouched;
    private Vector2 homePosition;
    private Vector3 initialScale;

    private float stateTimer;
    private int patrolDirection = 1;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        initialScale = transform.localScale;
    }

    private void Start()
    {
        homePosition = transform.position;
    }

    private void Update()
    {
        ListenToPlayer();
        UpdateTimers();
        UpdateAnimations();
    }

    private void FixedUpdate()
    {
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

        rb.linearVelocity = new Vector2(patrolDirection * patrolSpeed, rb.linearVelocity.y);
        FlipSprite(patrolDirection);
    }

    private void HandleChase()
    {
        if (player == null) return;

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

        bool isAtHome = Mathf.Abs(homePosition.x - transform.position.x) <= 0.2f;
        animator.SetBool("isCrouched", currentState == EnemyState.Crouched && isAtHome);
        animator.SetBool("isWalking", Mathf.Abs(rb.linearVelocity.x) > 0.1f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, suspicionRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, chaseRadius);
    }
}