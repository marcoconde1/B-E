using Game.Audio;
using UnityEngine;
using _Scripts.Player;
using Game.Combat;

/// <summary>
/// Centinela de la Ciudadela, con máquina de estados:
///   Patrulla    → camina despacio entre PuntoA y PuntoB.              Si ve al jugador → Persecución.
///   Persecución → camina hacia el jugador y se planta a distancia.    Si puede golpear → Ataque.
///                                                                    Si lo pierde de vista loseTargetTime s → Patrulla.
///                                                                    Si el jugador ataca de cerca y el escudo está listo → Bloqueo.
///   Ataque      → golpe pesado con anticipación larga (EnemyMeleeAttack). Al terminar → Persecución.
///   Bloqueo     → se cubre con el escudo duracionBloqueo s: los golpes de frente no le hacen daño. → Persecución.
/// Recibir un golpe (EnemyHealth) lo pone en Persecución mirando al jugador.
/// Animator: isWalking (bool), animSpeed (float), ataque / dano / bloqueo (trigger).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(EnemyMeleeAttack))]
public class SentinelEnemy : MonoBehaviour, IBloqueaGolpes
{
    public enum Estado { Patrulla, Persecucion, Ataque, Bloqueo }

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

    [Header("Escudo")]
    [Tooltip("Segundos cubierto (lo que dura la animación Centinela_Bloqueo).")]
    [SerializeField] private float duracionBloqueo = 0.75f;
    [Tooltip("Segundos hasta que puede volver a cubrirse.")]
    [SerializeField] private float recargaBloqueo = 3f;
    [Tooltip("Se cubre si el jugador ataca a esta distancia o menos (× alcance de su golpe).")]
    [SerializeField] private float distanciaBloqueo = 1.6f;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar se ve sin patinar con velocidad de reproducción 1. " +
             "El Animator recibe animSpeed = |velocidad| / este valor.")]
    [SerializeField] private float animNaturalSpeed = 0.3f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Patrulla;

    private Rigidbody2D rb;
    private EnemyJump salto;
    private EnemyMeleeAttack attack;
    private PlayerMovement player;
    private Transform currentTargetPoint;
    private Vector3 initialScale;
    private float loseTimer;
    private float bloqueoTimer;
    private float recargaBloqueoTimer;
    private PlayerAttack playerAttack;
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
        player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) playerAttack = player.GetComponent<PlayerAttack>();
        initialScale = transform.localScale;
        patrulla = new EnemyPatrulla(rb);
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
        if (estado == Estado.Patrulla) Sonido.Alerta(gameObject); // te acaba de detectar
        estado = nuevo;
        if (nuevo == Estado.Ataque)
        {
            FlipSprite(player.transform.position.x - transform.position.x);
            attack.StartAttack();
        }
        else if (nuevo == Estado.Bloqueo)
        {
            FlipSprite(player.transform.position.x - transform.position.x);
            bloqueoTimer = duracionBloqueo;
            if (animator != null) animator.SetTrigger("bloqueo");
        }
    }

    private void Update()
    {
        if (recargaBloqueoTimer > 0f) recargaBloqueoTimer -= Time.deltaTime;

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
                if (DebeCubrirse()) CambiarEstado(Estado.Bloqueo);
                else if (attack.CanAttack(player.transform)) CambiarEstado(Estado.Ataque);
                break;

            case Estado.Bloqueo:
                bloqueoTimer -= Time.deltaTime;
                if (bloqueoTimer <= 0f)
                {
                    recargaBloqueoTimer = recargaBloqueo;
                    CambiarEstado(Estado.Persecucion);
                }
                break;

            case Estado.Ataque:
                if (!attack.IsAttacking) CambiarEstado(Estado.Persecucion);
                break;
        }

        if (animator != null)
        {
            animator.SetBool("isWalking", estado != Estado.Ataque && estado != Estado.Bloqueo && Mathf.Abs(rb.linearVelocity.x) > 0.05f);
            animator.SetFloat("animSpeed", Mathf.Max(0.3f, Mathf.Abs(rb.linearVelocity.x) / animNaturalSpeed));
        }
    }

    private void FixedUpdate()
    {
        switch (estado)
        {
            case Estado.Patrulla: Patrol(); break;
            case Estado.Persecucion: Perseguir(); break;
            case Estado.Ataque:
            case Estado.Bloqueo: Parar(); break;
        }
    }

    // ------------------------------------------------------------------ escudo

    /// <summary>El jugador ataca (o carga el ataque) cerca y delante, y el escudo está listo.</summary>
    private bool DebeCubrirse()
    {
        if (recargaBloqueoTimer > 0f || player == null || playerAttack == null) return false;
        if (!playerAttack.IsAttacking && !playerAttack.IsCharging) return false;
        float dx = player.transform.position.x - transform.position.x;
        return Mathf.Abs(dx) <= attack.AttackRange * distanciaBloqueo && Mathf.Abs(dx) >= EnemyVision.ZonaMuerta;
    }

    /// <summary>EnemyHealth: cubierto, para los golpes que le llegan de frente (no los de la espalda).</summary>
    public bool BloqueaGolpe(Vector2 direccionGolpe)
    {
        if (estado != Estado.Bloqueo) return false;
        float mirando = Mathf.Sign(transform.localScale.x);
        bool deFrente = Mathf.Abs(direccionGolpe.x) < 0.01f || Mathf.Sign(direccionGolpe.x) == -mirando;
        if (!deFrente) return false;
        Vector2 escudo = (Vector2)transform.position + new Vector2(mirando * 0.4f, 0.8f);
        CombatFx.Chispas(escudo, CombatFx.Impacto, 8, 3f, new Vector2(-mirando, 0.4f), 80f, 0.25f);
        return true;
    }

    // ------------------------------------------------------------------ acciones

    private bool VeAlJugador()
    {
        float facing = Mathf.Sign(transform.localScale.x);
        Vector2 origin = eyesPoint != null ? (Vector2)eyesPoint.position : (Vector2)transform.position;
        EnemyVision.Dibujar(origin, facing, visionDistance);
        if (!EnemyVision.VeAlJugador(origin, facing, visionDistance) && !Pegado()) return false;
        loseTimer = loseTargetTime;
        return true;
    }

    /// <summary>Jugador pegado (a distancia de golpe, delante o detrás): lo nota aunque no lo vea y ataca.</summary>
    private bool Pegado()
    {
        PlayerMovement p = EnemyVision.Jugador;
        return attack != null && p != null && p.isActiveAndEnabled && attack.InRange(p.transform);
    }

    private void Parar() => rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

    private void Perseguir()
    {
        if (player == null) { Parar(); return; }
        if (salto != null) salto.Perseguir(player.transform);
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

        if (Mathf.Abs(dx) < 0.3f || Patrulla.DebeGirar(dir))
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
