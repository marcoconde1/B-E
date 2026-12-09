using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Centinela de la Ciudadela, con máquina de estados:
///   Patrulla    → camina despacio entre PuntoA y PuntoB.              Si ve al jugador → Persecución.
///   Persecución → camina hacia el jugador y se planta a distancia.    Si puede golpear → Ataque.
///                                                                    Si lo pierde de vista loseTargetTime s → Patrulla.
///   Ataque      → golpe pesado con anticipación larga (EnemyMeleeAttack). Al terminar → Persecución.
/// Recibir un golpe (EnemyHealth) lo pone en Persecución mirando al jugador.
/// Animator: isWalking (bool), animSpeed (float), ataque / dano / bloqueo (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(EnemyMeleeAttack))]
public class SentinelEnemy : MonoBehaviour
{
    public enum Estado { Patrulla, Persecucion, Ataque }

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

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Patrulla;

    private Rigidbody2D rb;
    private EnemyMeleeAttack attack;
    private PlayerMovement player;
    private Transform currentTargetPoint;
    private Vector3 initialScale;
    private float loseTimer;

    public Estado EstadoActual => estado;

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
        estado = Estado.Patrulla;
        if (pointA != null) pointA.parent = null;
        if (pointB != null) pointB.parent = null;
    }

    // ------------------------------------------------------------------ máquina de estados

    private void CambiarEstado(Estado nuevo)
    {
        if (nuevo == estado) return;
        estado = nuevo;
        if (nuevo == Estado.Ataque)
        {
            FlipSprite(player.transform.position.x - transform.position.x);
            attack.StartAttack();
        }
    }

    private void Update()
    {
        switch (estado)
        {
            case Estado.Patrulla:
                if (VeAlJugador()) CambiarEstado(Estado.Persecucion);
                break;

            case Estado.Persecucion:
                if (!VeAlJugador())
                {
                    loseTimer -= Time.deltaTime;
                    if (loseTimer <= 0f || player == null) { CambiarEstado(Estado.Patrulla); break; }
                }
                if (attack.CanAttack(player.transform)) CambiarEstado(Estado.Ataque);
                break;

            case Estado.Ataque:
                if (!attack.IsAttacking) CambiarEstado(Estado.Persecucion);
                break;
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", estado != Estado.Ataque && Mathf.Abs(rb.linearVelocity.x) > 0.05f);
            animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
        }
    }

    private void FixedUpdate()
    {
        switch (estado)
        {
            case Estado.Patrulla: Patrol(); break;
            case Estado.Persecucion: Perseguir(); break;
            case Estado.Ataque: Parar(); break;
        }
    }

    // ------------------------------------------------------------------ acciones

    private bool VeAlJugador()
    {
        float facing = Mathf.Sign(transform.localScale.x);
        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        EnemyVision.Dibujar(origin, facing, visionDistance);
        if (!EnemyVision.VeAlJugador(origin, facing, visionDistance)) return false;
        loseTimer = loseTargetTime;
        return true;
    }

    private void Parar() => rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

    private void Perseguir()
    {
        if (player == null) { Parar(); return; }
        float dx = player.transform.position.x - transform.position.x;
        // Jugador justo encima o debajo: quieto, sin girarse a cada frame.
        if (Mathf.Abs(dx) < EnemyVision.ZonaMuerta) { Parar(); return; }
        float dir = Mathf.Sign(dx);
        FlipSprite(dir);
        // Se planta al llegar a distancia de golpe.
        float speed = Mathf.Abs(dx) > attack.AttackRange * 0.8f ? chaseSpeed : 0f;
        rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
    }

    private void Patrol()
    {
        if (currentTargetPoint == null) { Parar(); return; }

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
        loseTimer = loseTargetTime * 2f;
        if (estado == Estado.Ataque) return;
        CambiarEstado(Estado.Persecucion);
        FlipSprite(player.transform.position.x - transform.position.x);
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null) animator.SetTrigger("dano");
    }
}
