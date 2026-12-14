using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Salto de los enemigos: si van andando hacia un obstáculo bajo (escalón, cartel, caja) lo saltan.
/// Precipicios: al llegar a un borde miran qué hay delante:
///   - debajo hay suelo (caer no mata) → se dejan caer andando (los pinchos no dañan a los enemigos);
///   - debajo hay vacío (caer mata) y hay dónde aterrizar a su alcance → saltan, si el salto no choca con nada,
///     y mantienen la velocidad del salto en el aire aunque la IA quiera pararse;
///   - vacío sin sitio al que saltar → se paran en el borde (ParadoEnBorde, para que la IA se dé la vuelta).
/// Persiguiendo (la IA llama a Perseguir): si el jugador está de pie en una plataforma más alta a su alcance,
/// saltan a ella; el arco se prueba antes y las plataformas de un solo sentido se atraviesan al subir.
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
    [SerializeField] private float alturaSalto = 5f;
    [SerializeField] private float jumpCooldown = 0.5f;

    [Header("Ground & Wall Detection")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.15f;
    [SerializeField] private Transform wallCheck;
    [SerializeField] private float wallCheckDistance = 0.4f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Precipicios")]
    [Tooltip("Hueco más ancho (u) que intentan saltar.")]
    [SerializeField] private float huecoMaximo = 7f;
    [Tooltip("Al saltar un vacío, cuánto más bajo (u) puede estar el sitio donde aterrizan.")]
    [SerializeField] private float bajadaMaxima = 2.5f;
    [Tooltip("Velocidad horizontal mínima para intentar saltar un hueco (si van más lentos no llegan).")]
    [SerializeField] private float velocidadMinimaHueco = 0.8f;

    private Rigidbody2D rb;
    private Collider2D body;
    private PhysicsMaterial2D materialSuelo;
    private bool isGrounded;
    private float cooldownTimer;

    // Salto de un vacío en curso: mantiene la velocidad horizontal con la que se calculó el arco aunque la IA
    // quiera pararse o girarse en el aire (si no, cae dentro del vacío).
    private bool enSaltoVacio;
    private float vxSalto;
    private float tiempoSalto;

    // La búsqueda de saltos es cara: se repite como mucho cada IntervaloBusqueda mientras sigue en el mismo sitio.
    private const float IntervaloBusqueda = 0.2f;
    private float proximaBusqueda;
    private float dirBusqueda;
    private Vector2 posBusqueda;
    private bool hayCamino;
    private float vyCamino;
    private static readonly List<Collider2D> choques = new List<Collider2D>();
    private static ContactFilter2D filtroSuelo;

    /// <summary>Este paso de física se paró en el borde de un vacío que no puede saltar (la IA puede darse la vuelta).</summary>
    public bool ParadoEnBorde { get; private set; }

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
        ParadoEnBorde = false;

        if (enSaltoVacio)
        {
            // Aterrizó (ya cayendo y con los pies en el suelo): la IA vuelve a mandar.
            if (isGrounded && Time.time - tiempoSalto > 0.15f && rb.linearVelocity.y <= 0.01f) enSaltoVacio = false;
            else { rb.linearVelocity = new Vector2(vxSalto, rb.linearVelocity.y); return; }
        }

        if (!isGrounded || cooldownTimer > 0f) return;

        // Persiguiendo y el jugador está encima de una plataforma a su alcance: sube a por él.
        if (SubirAlJugador(Mathf.Abs(rb.linearVelocity.x))) return;

        // La IA ya puso la velocidad de este paso (orden de ejecución 100): es lo que quiere andar.
        float quiere = rb.linearVelocity.x;
        if (Mathf.Abs(quiere) < 0.1f) return;
        float facing = Mathf.Sign(transform.localScale.x);
        if (Mathf.Sign(quiere) != facing) return;

        if (Borde(Mathf.Sign(quiere), Mathf.Abs(quiere))) return;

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

    // ------------------------------------------------------------------ precipicios

    private enum Delante { Suelo, Bajada, Hueco, Vacio }

    // Hasta dónde se mira hacia abajo para decidir si la caída es mortal (más que cualquier sala).
    private const float ProfundidadVacio = 40f;

    /// <summary>
    /// ¿Hay un borde delante? Salta el hueco, deja bajar el escalón o frena para no caerse. True si ya se ocupó.
    /// </summary>
    private bool Borde(float dir, float velocidad)
    {
        if (body == null) return false;
        switch (MirarDelante(dir, velocidad, out float vy))
        {
            case Delante.Hueco:
                SaltoCalculado(dir * velocidad, vy);
                return true;
            case Delante.Vacio:
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y); // se queda en el borde
                ParadoEnBorde = true;
                return true;
            default:
                return false; // suelo o bajada: sigue andando
        }
    }

    /// <summary>Para la patrulla: delante hay un hueco que puede saltar (entonces no da la vuelta).</summary>
    public bool PuedeCruzar(float dir)
    {
        float v = Mathf.Max(Mathf.Abs(rb.linearVelocity.x), velocidadMinimaHueco);
        return MirarDelante(dir, v, out _) == Delante.Hueco;
    }

    private Delante MirarDelante(float dir, float velocidad, out float vy)
    {
        vy = 0f;
        Bounds b = body.bounds;
        float pie = b.min.y;
        float punta = dir > 0 ? b.max.x : b.min.x;
        if (SueloEn(punta + dir * 0.1f, pie + 0.1f, 0.6f, out _)) return Delante.Suelo;

        // Debajo del borde hay suelo (aunque esté lejos): no es mortal, se deja caer andando.
        // Solo se salta si caer mata: vacío (fuera del nivel) o pinchos.
        if (SueloEn(punta + dir * 0.35f, pie + 0.1f, ProfundidadVacio, out _)) return Delante.Bajada;

        // La búsqueda es cara: mientras siga en el mismo borde y mirando al mismo lado, vale la de hace un momento.
        if (Time.time < proximaBusqueda && dir == dirBusqueda && ((Vector2)b.center - posBusqueda).sqrMagnitude < 0.04f)
        {
            vy = vyCamino;
            return hayCamino ? Delante.Hueco : Delante.Vacio;
        }
        hayCamino = BuscarSalto(b, dir, velocidad, pie, punta, out vy);
        vyCamino = vy;
        dirBusqueda = dir;
        posBusqueda = b.center;
        proximaBusqueda = Time.time + IntervaloBusqueda;
        return hayCamino ? Delante.Hueco : Delante.Vacio;
    }

    private bool BuscarSalto(Bounds b, float dir, float velocidad, float pie, float punta, out float vy)
    {
        vy = 0f;
        // Más lejos: sitios donde aterrizar (el otro lado del hueco o un obstáculo más alto, como mucho a la altura
        // del salto). Para cada uno se prueba el salto y se descarta si choca con algo por el camino; si choca, se
        // prueba a caer un poco más adentro (salto más largo y más alto, que pasa por encima del obstáculo).
        if (velocidad >= velocidadMinimaHueco)
        {
            float subida = alturaSalto * 0.9f;
            for (float d = 0.5f; d <= huecoMaximo; d += 0.25f)
            {
                float x = punta + dir * d;
                if (!SueloEn(x, pie + subida, subida + bajadaMaxima, out float y)) continue;
                for (float dentro = 0.3f; dentro <= 1.8f && d + dentro <= huecoMaximo + 1f; dentro += 0.5f)
                {
                    // Que quepan los pies donde cae.
                    if (!SueloEn(x + dir * dentro, y + 0.3f, 0.6f, out float yCae)) break;
                    if (SaltoLibre(b, dir, velocidad, (d + dentro) + b.size.x * 0.5f, yCae - pie, out vy))
                        return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// La IA sigue mandando la velocidad horizontal en el aire (su velocidad de carrera): con el recorrido se sabe el
    /// tiempo en el aire y de ahí la velocidad vertical para caer a la altura "desnivel". Después se sigue el arco
    /// con la caja del cuerpo y si toca algo (la pared de un obstáculo, un techo) el salto no vale.
    /// </summary>
    private bool SaltoLibre(Bounds b, float dir, float velocidad, float recorrido, float desnivel, out float vy)
    {
        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        float t = recorrido / Mathf.Max(0.1f, velocidad);
        vy = (desnivel + 0.5f * g * t * t) / t;
        float vMax = Mathf.Sqrt(2f * g * Mathf.Max(0.1f, alturaSalto));
        if (vy <= 0f || vy > vMax) return false;

        return ArcoLibre(b, dir * velocidad, vy, t);
    }

    /// <summary>Suelo (capa Ground) bajo (x, desdeY) a menos de "largo". y = altura del suelo.</summary>
    private bool SueloEn(float x, float desdeY, float largo, out float y)
    {
        y = 0f;
        foreach (RaycastHit2D h in Physics2D.RaycastAll(new Vector2(x, desdeY), Vector2.down, largo, groundLayer))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.fraction <= 0f) return false; // empieza dentro de una pared: ahí no se aterriza
            y = h.point.y;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Sigue el arco (velocidad inicial vx, vy durante t s) con la caja del cuerpo: si toca algo (la pared de un
    /// obstáculo, un techo) el salto no vale. Las plataformas de un solo sentido se atraviesan mientras sube.
    /// </summary>
    private bool ArcoLibre(Bounds b, float vx, float vy, float t)
    {
        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        filtroSuelo.useTriggers = false;
        filtroSuelo.SetLayerMask(groundLayer);
        Vector2 tam = new Vector2(b.size.x * 0.9f, b.size.y * 0.9f);
        Vector2 inicio = new Vector2(b.center.x, b.center.y + 0.08f);
        const float paso = 0.04f;
        for (float tau = paso; tau < t - 0.06f; tau += paso)
        {
            Vector2 c = inicio + new Vector2(vx * tau, vy * tau - 0.5f * g * tau * tau);
            if (Physics2D.OverlapBox(c, tam, 0f, filtroSuelo, choques) == 0) continue;
            bool subiendo = vy - g * tau > 0f;
            foreach (Collider2D col in choques)
            {
                if (col == body) continue;
                if (col.usedByEffector && (subiendo || c.y - tam.y * 0.5f < col.bounds.max.y - 0.15f)) continue;
                return false;
            }
        }
        return true;
    }

    /// <summary>Empezar un salto calculado: mantiene vx en el aire hasta aterrizar.</summary>
    private void SaltoCalculado(float vx, float vy)
    {
        vxSalto = vx;
        rb.linearVelocity = new Vector2(vx, vy);
        enSaltoVacio = true;
        tiempoSalto = Time.time;
        proximaBusqueda = 0f;
        proximaSubida = Time.time + IntervaloSubida;
        cooldownTimer = jumpCooldown;
    }

    // ------------------------------------------------------------------ subir a por el jugador

    private const float IntervaloSubida = 0.25f;
    private float proximaSubida;
    private float persiguiendoHasta;
    private Transform objetivo;

    /// <summary>
    /// Lo llama la IA en cada paso de física mientras persigue: si el jugador está encima de una plataforma a su
    /// alcance, el enemigo salta a ella (aunque la IA lo tenga quieto porque el jugador está justo encima).
    /// </summary>
    public void Perseguir(Transform jugador)
    {
        objetivo = jugador;
        persiguiendoHasta = Time.time + 0.15f;
    }

    private bool SubirAlJugador(float velocidad)
    {
        if (objetivo == null || Time.time > persiguiendoHasta || body == null) return false;
        if (Time.time < proximaSubida) return false;
        proximaSubida = Time.time + IntervaloSubida;

        Bounds b = body.bounds;
        float pie = b.min.y;
        Collider2D cj = null;
        foreach (Collider2D c in objetivo.GetComponentsInChildren<Collider2D>())
            if (!c.isTrigger) { cj = c; break; }
        Vector2 pj = cj != null ? new Vector2(cj.bounds.center.x, cj.bounds.min.y) : (Vector2)objetivo.position;

        // El jugador tiene que estar de pie sobre algo más alto que el enemigo y a su alcance.
        if (!SueloEn(pj.x, pj.y + 0.2f, 0.6f, out float yPlat)) return false;
        float h = yPlat - pie;
        float apice = 0.6f;
        if (h < 0.8f || h + apice > alturaSalto) return false;
        float dx = pj.x - b.center.x;
        if (Mathf.Abs(dx) > huecoMaximo + 1f) return false;

        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        float vy = Mathf.Sqrt(2f * g * (h + apice));
        float t = (vy + Mathf.Sqrt(vy * vy - 2f * g * h)) / g; // tiempo hasta caer a la altura de la plataforma
        float vxMax = Mathf.Max(velocidad, velocidadMinimaHueco) * 1.6f;

        // Sitios donde aterrizar en esa plataforma: del borde más cercano hacia el jugador (y hasta un poco más allá).
        float dir = Mathf.Abs(dx) < 0.1f ? Mathf.Sign(transform.localScale.x) : Mathf.Sign(dx);
        float mitad = b.size.x * 0.5f;
        for (float d = 0f; d <= Mathf.Abs(dx) + 1.5f; d += 0.25f)
        {
            float x = b.center.x + dir * d;
            if (!SueloEn(x, yPlat + 0.3f, 0.6f, out float y) || Mathf.Abs(y - yPlat) > 0.3f) continue;
            if (!SueloEn(x - mitad * 0.8f, yPlat + 0.3f, 0.6f, out _) || !SueloEn(x + mitad * 0.8f, yPlat + 0.3f, 0.6f, out _))
                continue; // que quepa el cuerpo entero
            float vx = (x - b.center.x) / t;
            if (Mathf.Abs(vx) > vxMax) continue;
            if (!ArcoLibre(b, vx, vy, t)) continue;
            if (Mathf.Abs(vx) > 0.05f) FlipHacia(vx);
            SaltoCalculado(vx, vy);
            return true;
        }
        return false;
    }

    private void FlipHacia(float vx)
    {
        Vector3 e = transform.localScale;
        if (Mathf.Sign(e.x) != Mathf.Sign(vx)) transform.localScale = new Vector3(-e.x, e.y, e.z);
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
