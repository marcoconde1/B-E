using Game.Audio;
using UnityEngine;

/// <summary>
/// El Mirón, con máquina de estados:
///   Patrulla    → va y viene entre PuntoA y PuntoB.             Si ve al jugador → Persecución.
///   Persecución → carga contra el jugador; cerca se planta.     Si puede atacar → Ataque.
///                                                              Si lo pierde de vista loseTargetTime s → Patrulla.
///   Ataque      → quieto, da el zarpazo (EnemyMeleeAttack).    Al terminar el golpe → Persecución.
/// Recibir un golpe (EnemyHealth) lo pone en Persecución aunque no viera al jugador.
/// Animator: isChasing (bool), animSpeed (float), ataque / dano (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PatrolEnemy : MonoBehaviour
{
    public enum Estado { Patrulla, Persecucion, Ataque }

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
    [Tooltip("Velocidad de las animaciones al detectar, cargar y atacar (Mirón de Élite: ×2).")]
    [SerializeField] private float multiplicadorAnimAlerta = 1f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Patrulla;

    private Rigidbody2D rb;
    private EnemyJump salto;
    private EnemyMeleeAttack attack;
    private Transform currentTargetPoint;
    private Transform playerTransform;
    private float loseTimer;
    private Vector3 initialScale;
    private EnemyPatrulla patrulla;
    /// <summary>Se recrea si falta: al recompilar en Play Unity no conserva esta clase y Awake no vuelve a ejecutarse.</summary>
    private EnemyPatrulla Patrulla => patrulla ??= new EnemyPatrulla(rb);

    public Estado EstadoActual => estado;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        salto = GetComponent<EnemyJump>();
        attack = GetComponent<EnemyMeleeAttack>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        initialScale = transform.localScale;
        patrulla = new EnemyPatrulla(rb);
    }

    private void Start()
    {
        currentTargetPoint = pointB;
        estado = Estado.Patrulla;

        // Los puntos vienen como hijos en el prefab: se sueltan para que no se muevan con el enemigo.
        if (pointA != null) pointA.parent = null;
        if (pointB != null) pointB.parent = null;
    }

    // ------------------------------------------------------------------ máquina de estados

    private void CambiarEstado(Estado nuevo)
    {
        if (nuevo == estado) return;
        if (estado == Estado.Patrulla) Sonido.Alerta(gameObject); // te acaba de detectar
        estado = nuevo;
        switch (nuevo)
        {
            case Estado.Patrulla:
                playerTransform = null;
                break;
            case Estado.Persecucion:
                if (EnemyVision.Jugador != null) playerTransform = EnemyVision.Jugador.transform;
                break;
            case Estado.Ataque:
                FlipSprite(playerTransform.position.x - transform.position.x);
                attack.StartAttack();
                break;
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
                if (VeAlJugador()) loseTimer = loseTargetTime;
                else
                {
                    loseTimer -= Time.deltaTime;
                    if (loseTimer <= 0f || playerTransform == null) { CambiarEstado(Estado.Patrulla); break; }
                }
                if (attack != null && attack.CanAttack(playerTransform)) CambiarEstado(Estado.Ataque);
                break;

            case Estado.Ataque:
                if (!attack.IsAttacking) CambiarEstado(Estado.Persecucion);
                break;
        }

        if (animator != null)
        {
            animator.SetBool("isChasing", estado != Estado.Patrulla);
            animator.speed = estado != Estado.Patrulla ? multiplicadorAnimAlerta : 1f;
            animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
        }
    }

    private void FixedUpdate()
    {
        switch (estado)
        {
            case Estado.Patrulla: Patrol(); break;
            case Estado.Persecucion: ChasePlayer(); break;
            case Estado.Ataque: Parar(); break;
        }
    }

    // ------------------------------------------------------------------ acciones

    private bool VeAlJugador()
    {
        float facingDirection = Mathf.Sign(transform.localScale.x);
        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        EnemyVision.Dibujar(origin, facingDirection, visionDistance);
        if (!EnemyVision.VeAlJugador(origin, facingDirection, visionDistance) && !Pegado()) return false;
        loseTimer = loseTargetTime;
        return true;
    }

    /// <summary>Jugador pegado (a distancia de golpe, delante o detrás): lo nota aunque no lo vea y ataca.</summary>
    private bool Pegado()
    {
        _Scripts.Player.PlayerMovement p = EnemyVision.Jugador;
        return attack != null && p != null && p.isActiveAndEnabled && attack.InRange(p.transform);
    }

    private void Parar() => rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

    private void Patrol()
    {
        if (currentTargetPoint == null) { Parar(); return; }

        Vector2 targetDirection = (currentTargetPoint.position - transform.position).normalized;
        rb.linearVelocity = new Vector2(targetDirection.x * patrolSpeed, rb.linearVelocity.y);
        FlipSprite(targetDirection.x);

        if (Mathf.Abs(currentTargetPoint.position.x - transform.position.x) < 0.5f
            || Patrulla.DebeGirar(Mathf.Sign(targetDirection.x)))
            currentTargetPoint = currentTargetPoint == pointA ? pointB : pointA;
    }

    private void ChasePlayer()
    {
        if (playerTransform == null) { Parar(); return; }
        if (salto != null) salto.Perseguir(playerTransform);
        Vector2 targetDirection = (playerTransform.position - transform.position).normalized;
        // Jugador justo encima o debajo: quieto, sin girarse a cada frame.
        if (Mathf.Abs(playerTransform.position.x - transform.position.x) < EnemyVision.ZonaMuerta) { Parar(); return; }
        FlipSprite(targetDirection.x);

        // Cerca: se planta mirando al jugador hasta que pueda atacar. Lejos: lo persigue.
        if (attack != null && attack.InRange(playerTransform)) { Parar(); return; }
        rb.linearVelocity = new Vector2(targetDirection.x * chaseSpeed, rb.linearVelocity.y);
    }

    private void FlipSprite(float directionX)
    {
        if (directionX > 0)
            transform.localScale = new Vector3(Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
        else if (directionX < 0)
            transform.localScale = new Vector3(-Mathf.Abs(initialScale.x), initialScale.y, initialScale.z);
    }

    /// <summary>EnemyHealth: al recibir un golpe va a por el jugador aunque no lo viera.</summary>
    private void AlRecibirGolpe()
    {
        if (EnemyVision.Jugador == null) return;
        if (estado != Estado.Ataque) CambiarEstado(Estado.Persecucion);
        playerTransform = EnemyVision.Jugador.transform;
        loseTimer = loseTargetTime * 2f;
        if (estado != Estado.Ataque) FlipSprite(playerTransform.position.x - transform.position.x);
    }

    /// <summary>Para usar cuando exista sistema de daño.</summary>
    public void PlayHurt()
    {
        if (animator != null) animator.SetTrigger("dano");
    }
}
