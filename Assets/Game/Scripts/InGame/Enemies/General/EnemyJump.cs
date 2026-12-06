using UnityEngine;

/// <summary>
/// Salto de los enemigos: si van andando hacia un obstáculo bajo (escalón, cartel, caja) lo saltan.
///   - Salta a "alturaSalto" unidades (la fuerza se calcula con la gravedad del Rigidbody), no a lo loco.
///   - Solo salta si el obstáculo se puede superar: si a esa altura sigue habiendo pared, no salta.
///   - Mira la velocidad que pide la IA en este paso de física (se ejecuta después de ella), así salta
///     aunque la pared ya lo haya frenado.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[DefaultExecutionOrder(100)]
public class EnemyJump : MonoBehaviour
{
    [Header("Jump Settings")]
    [Tooltip("Altura (unidades del mundo) que sube el salto. Debe pasar los escalones y carteles de las salas.")]
    [SerializeField] private float alturaSalto = 2f;
    [SerializeField] private float jumpCooldown = 0.5f;

    [Header("Ground & Wall Detection")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.15f;
    [SerializeField] private Transform wallCheck;
    [SerializeField] private float wallCheckDistance = 0.4f;
    [SerializeField] private LayerMask groundLayer;

    private Rigidbody2D rb;
    private Collider2D body;
    private PhysicsMaterial2D materialSuelo;
    private bool isGrounded;
    private float cooldownTimer;

    // En el aire sin fricción: si roza una pared o la esquina de un escalón resbala en vez de quedarse pegado.
    private static PhysicsMaterial2D sinFriccion;

    public bool IsGrounded => isGrounded;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        materialSuelo = rb.sharedMaterial;
        foreach (var c in GetComponents<Collider2D>())
            if (!c.isTrigger) { body = c; break; }
        if (groundLayer.value == 0) groundLayer = LayerMask.GetMask("Ground");
        if (sinFriccion == null) sinFriccion = new PhysicsMaterial2D("SinFriccion") { friction = 0f, bounciness = 0f };
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
    }

    private void FixedUpdate()
    {
        if (groundCheck == null || wallCheck == null) return;

        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        PhysicsMaterial2D material = isGrounded ? materialSuelo : sinFriccion;
        if (rb.sharedMaterial != material) rb.sharedMaterial = material;
        if (!isGrounded || cooldownTimer > 0f) return;

        // La IA ya puso la velocidad de este paso (orden de ejecución 100): es lo que quiere andar.
        float quiere = rb.linearVelocity.x;
        if (Mathf.Abs(quiere) < 0.1f) return;
        float facing = Mathf.Sign(transform.localScale.x);
        if (Mathf.Sign(quiere) != facing) return;

        Vector2 dir = new Vector2(facing, 0f);
        float distancia = wallCheckDistance * Mathf.Abs(transform.lossyScale.x);
        if (!Physics2D.Raycast(wallCheck.position, dir, distancia, groundLayer)) return;

        // ¿Se puede pasar por encima? A la altura del salto no debe haber pared.
        Vector2 alto = new Vector2(wallCheck.position.x, groundCheck.position.y + alturaSalto * 0.9f);
        if (Physics2D.Raycast(alto, dir, distancia + 0.3f, groundLayer)) return;

        // ¿Hay techo encima (p. ej. el tablón de un cartel)? Saltaría y se daría con la cabeza: no salta.
        if (body != null)
        {
            Bounds b = body.bounds;
            Vector2 tam = new Vector2(b.size.x * 0.9f, 0.1f);
            Vector2 desde = new Vector2(b.center.x, b.max.y - 0.05f);
            float subida = Mathf.Max(0f, alturaSalto - 0.1f);
            if (Physics2D.BoxCast(desde, tam, 0f, Vector2.up, subida, groundLayer)) return;
        }

        Jump();
    }

    private void Jump()
    {
        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        float v = Mathf.Sqrt(2f * g * Mathf.Max(0.1f, alturaSalto));
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, v);
        cooldownTimer = jumpCooldown;
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }

        if (wallCheck != null)
        {
            Gizmos.color = Color.blue;
            float facingDirection = Mathf.Sign(transform.localScale.x);
            Gizmos.DrawLine(wallCheck.position, wallCheck.position + Vector3.right * facingDirection * wallCheckDistance);
            if (groundCheck != null)
            {
                Vector3 alto = new Vector3(wallCheck.position.x, groundCheck.position.y + alturaSalto * 0.9f, 0f);
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(alto, alto + Vector3.right * facingDirection * wallCheckDistance);
            }
        }
    }
}
