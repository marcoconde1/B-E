using UnityEngine;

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

    private Rigidbody2D rb;
    private Transform currentTargetPoint;
    private Transform playerTransform;
    private bool isChasing = false;
    private Vector3 initialScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        initialScale = transform.localScale;
    }

    private void Start()
    {
        currentTargetPoint = pointB;
        
        pointA.parent = null;
        pointB.parent = null;
    }

    private void Update()
    {
        CheckForPlayer();
    }

    private void FixedUpdate()
    {
        if (isChasing && playerTransform != null)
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
        Vector2 rayDirection = new Vector2(facingDirection, 0);

        RaycastHit2D hit = Physics2D.Raycast(eyesPoint.position, rayDirection, visionDistance, playerLayer);

        Debug.DrawRay(eyesPoint.position, rayDirection * visionDistance, Color.red);

        if (hit.collider != null)
        {
            if (!isChasing)
            {
                isChasing = true;
                playerTransform = hit.transform;
            }
        }
        else
        {
            isChasing = false;
            playerTransform = null;
        }
    }

    private void Patrol()
    {
        Vector2 targetDirection = (currentTargetPoint.position - transform.position).normalized;
        
        rb.linearVelocity = new Vector2(targetDirection.x * patrolSpeed, rb.linearVelocity.y);

        FlipSprite(targetDirection.x);

        if (Vector2.Distance(transform.position, currentTargetPoint.position) < 0.5f)
        {
            currentTargetPoint = currentTargetPoint == pointA ? pointB : pointA;
        }
    }

    private void ChasePlayer()
    {
        Vector2 targetDirection = (playerTransform.position - transform.position).normalized;
        
        rb.linearVelocity = new Vector2(targetDirection.x * chaseSpeed, rb.linearVelocity.y);

        FlipSprite(targetDirection.x);
    }

    private void FlipSprite(float directionX)
    {
        if (directionX > 0)
        {
            transform.localScale = new Vector3(initialScale.x, initialScale.y, initialScale.z);
        }
        else if (directionX < 0)
        {
            transform.localScale = new Vector3(-initialScale.x, initialScale.y, initialScale.z);
        }
    }
}