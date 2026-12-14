using Game.Audio;
using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Mago Explosivo, con máquina de estados:
///   Reposo      → quieto, vigila.                                 Si ve u oye al jugador → Persecución.
///   Persecución → corre hacia el jugador.                         A fuseDistance (o al tocarlo) → Mecha.
///                                                                Si lo pierde loseTargetTime s → Reposo.
///   Mecha       → se detiene y parpadea fuseTime segundos.        Al acabar → Explosión.
///   Explosión   → daña y empuja al jugador en explosionRadius y desaparece.
/// Recibir un golpe (EnemyHealth) lo pone en Persecución.
/// Animator: isChasing, isFusing (bool), animSpeed (float), dano (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ExploderEnemy : MonoBehaviour
{
    public enum Estado { Reposo, Persecucion, Mecha, Explosion }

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

    [Header("Charco (Mago del Caos)")]
    [Tooltip("Segundos que queda un charco dañino en el suelo tras explotar. 0 = sin charco.")]
    [SerializeField] private float charcoDuracion = 0f;
    [Tooltip("Daño por cada medio segundo dentro del charco.")]
    [SerializeField] private int charcoDano = 5;
    [Tooltip("Arte del charco (vfx_charco_caos_1-2). Vacío = se dibuja por código.")]
    [SerializeField] private Sprite[] charcoFotogramas;

    [Header("Optional Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 0.5f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Reposo;

    private Rigidbody2D rb;
    private EnemyJump salto;
    private Vector3 initialScale;
    private float chaseTimer;
    private float fuseTimer;

    public Estado EstadoActual => estado;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        salto = GetComponent<EnemyJump>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        initialScale = transform.localScale;
        estado = Estado.Reposo;
    }

    // ------------------------------------------------------------------ máquina de estados

    private void CambiarEstado(Estado nuevo)
    {
        if (nuevo == estado || estado == Estado.Explosion) return;
        if (estado == Estado.Reposo && nuevo == Estado.Persecucion) Sonido.Alerta(gameObject); // te acaba de detectar
        estado = nuevo;
        switch (nuevo)
        {
            case Estado.Persecucion: chaseTimer = loseTargetTime; break;
            case Estado.Mecha: fuseTimer = fuseTime; break;
            case Estado.Explosion: Explode(); break;
        }
    }

    private void Update()
    {
        switch (estado)
        {
            case Estado.Reposo:
                if (DetectaAlJugador()) CambiarEstado(Estado.Persecucion);
                break;

            case Estado.Persecucion:
                if (DetectaAlJugador()) chaseTimer = loseTargetTime;
                else
                {
                    chaseTimer -= Time.deltaTime;
                    if (chaseTimer <= 0f) { CambiarEstado(Estado.Reposo); break; }
                }
                if (player != null && Vector2.Distance(transform.position, player.transform.position) <= fuseDistance)
                    CambiarEstado(Estado.Mecha);
                break;

            case Estado.Mecha:
                fuseTimer -= Time.deltaTime;
                if (fuseTimer <= 0f) CambiarEstado(Estado.Explosion);
                break;
        }

        UpdateAnimations();
    }

    private void FixedUpdate()
    {
        if (estado == Estado.Persecucion && player != null) ChasePlayer();
        else rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // ------------------------------------------------------------------ acciones

    /// <summary>Lo ve delante o lo oye (ruido del jugador dentro del radio de oído).</summary>
    private bool DetectaAlJugador()
    {
        if (player == null) return false;

        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        float facingDirection = Mathf.Sign(transform.localScale.x);
        EnemyVision.Dibujar(origin, facingDirection, visionDistance);
        if (EnemyVision.VeAlJugador(origin, facingDirection, visionDistance)) return true;

        if (player.CurrentNoiseRadius > 0f)
        {
            float distanceToPlayer = Vector2.Distance(transform.position, player.transform.position);
            if (distanceToPlayer <= hearingRadius + player.CurrentNoiseRadius) return true;
        }
        return false;
    }

    private void ChasePlayer()
    {
        if (salto != null) salto.Perseguir(player.transform);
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
        animator.SetBool("isChasing", estado == Estado.Persecucion);
        animator.SetBool("isFusing", estado == Estado.Mecha);
        animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
    }

    /// <summary>EnemyHealth: al recibir un golpe va a por el jugador.</summary>
    private void AlRecibirGolpe()
    {
        if (estado == Estado.Reposo) CambiarEstado(Estado.Persecucion);
        else if (estado == Estado.Persecucion) chaseTimer = loseTargetTime;
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null && estado != Estado.Mecha) animator.SetTrigger("dano");
    }

    // Tocar al jugador enciende la mecha desde cualquier estado.
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (player != null && collision.gameObject == player.gameObject && estado != Estado.Mecha)
            CambiarEstado(Estado.Mecha);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject && estado != Estado.Mecha)
            CambiarEstado(Estado.Mecha);
    }

    /// <summary>Centro del cuerpo (la explosión sale de ahí, no de los pies).</summary>
    private Vector2 ExplosionCentro
    {
        get
        {
            var col = GetComponent<Collider2D>();
            return col != null ? (Vector2)col.bounds.center : (Vector2)transform.position;
        }
    }

    private void Explode()
    {
        Sonido.DeEnemigo(gameObject, "ataque", Sonido.Sfx.Explosion);

        // Con prefab de arte se usa ese; si no, la explosión en pixel art dibujada por código.
        if (explosionEffectPrefab != null)
            Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
        else
            Game.Combat.FxExplosion.Crear(ExplosionCentro, explosionRadius);

        if (charcoDuracion > 0f) Game.Combat.FxCharco.Crear(ExplosionCentro, explosionRadius, charcoDuracion, charcoDano, charcoFotogramas);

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
