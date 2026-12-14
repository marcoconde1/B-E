using Game.Audio;
using System.Collections;
using Game.Loot;
using Game.Progress;
using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Base de los jefes y minijefes. El combate empieza cuando el jugador entra en su arena (BossArena):
/// sale el cartel del jefe y arranca la corrutina Combate() de cada jefe.
///
/// Las animaciones vienen del rig del arte (importador "Blood and Essence > Jefes"): cada animación es un estado
/// del Animator con su mismo nombre (reposo, caminar, dano, muerte...) y se reproducen con Play().
///
/// Vida y daño siguen el documento de diseño:
///   - Sus golpes quitan vida con PlayerHealth (parpadeo de invulnerabilidad y muerte incluidos) y empujan
///     al jugador. La vida del jugador va en puntos (100 de base), así que cada ataque lleva su daño en puntos.
///   - RecibirDano() lo llama la espada del jugador (SwordHitbox) con su daño actual. También se puede probar con
///     el menú contextual del componente (clic derecho en el título): "Prueba: recibir 50 de daño".
///   - Al morir suelta sus Esencias como objetos flotantes (Botin_Esencia); si no tiene prefab, se suman directo.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public abstract class BossBase : MonoBehaviour
{
    /// <summary>
    /// Estados generales de todo jefe (cada jefe tiene además su propia máquina de estados de combate):
    /// Inactivo (esperando en su arena) → Presentacion (sale el cartel) → Combate → Muerto.
    /// </summary>
    public enum EstadoJefe { Inactivo, Presentacion, Combate, Muerto }

    [Header("Datos (documento de diseño)")]
    [SerializeField] protected string nombre = "Jefe";
    [SerializeField] protected float vidaMaxima = 250f;
    [Tooltip("Daño del documento de diseño (sobre 100 de vida). Cada ataque tiene su propio daño: ver sus campos.")]
    [SerializeField] protected float dano = 15f;
    [Tooltip("Esencias de los Caídos que da al morir.")]
    [SerializeField] protected int esencias = 3;
    [Tooltip("Prefab Botin_Esencia que suelta al morir (una pieza por Esencia). Vacío = se suman directamente.")]
    [SerializeField] protected CurrencyPickup esenciaPrefab;
    [Tooltip("Altura desde el pivote del jefe a la que aparecen las Esencias.")]
    [SerializeField] protected float alturaEsencias = 1.5f;

    [Header("Referencias")]
    [SerializeField] protected Animator animator;
    [SerializeField] protected LayerMask playerLayer;
    [Tooltip("Paredes reales de la sala (para la embestida). Si se deja vacío, solo cuentan los límites de la arena.")]
    [SerializeField] protected LayerMask paredLayer;

    [Header("Contacto")]
    [Tooltip("Daño al jugador si se mete dentro del jefe (además lo echa fuera). 0 = solo lo empuja.")]
    [SerializeField] protected int danoContacto = 10;
    [Tooltip("Empujón al tocar el cuerpo del jefe (x hacia fuera, y hacia arriba).")]
    [SerializeField] protected Vector2 empujeContacto = new Vector2(9f, 6f);
    [Tooltip("Parte central del cuerpo que cuenta como contacto (fracción del collider del jefe).")]
    [SerializeField] protected Vector2 nucleoContacto = new Vector2(0.6f, 0.8f);

    [Header("Inicio")]
    [Tooltip("Segundos desde que el jugador entra en la arena hasta que el jefe empieza a moverse (deja leer el cartel).")]
    [SerializeField] private float retrasoInicio = 1.5f;

    public string Nombre => nombre;
    public float Vida { get; private set; }
    public float VidaMaxima => vidaMaxima;
    public float Dano => dano;
    public bool Activo { get; private set; }
    public bool Muerto { get; private set; }
    public EstadoJefe EstadoGeneral { get; private set; } = EstadoJefe.Inactivo;

    /// <summary>Se lanza al morir (por ejemplo, para abrir la salida de la arena).</summary>
    public event System.Action Murio;

    /// <summary>El jefe con el que se está luchando (la barra de vida del HUD lo sigue). Null si no hay combate.</summary>
    public static BossBase Actual { get; private set; }

    protected virtual void OnDestroy()
    {
        if (Actual == this) Actual = null;
    }

    protected Rigidbody2D rb;
    protected PlayerMovement player;
    protected BossArena arena;

    /// <summary>Mientras es true el jefe está atacando y no reacciona al daño con la animación "dano".</summary>
    protected bool enAccion;

    private Vector3 escalaInicial;
    private Vector3 posicionInicial;
    private SpriteRenderer[] sprites;
    private Color[] coloresIniciales;
    private Collider2D cuerpo;
    private string estadoActual;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        escalaInicial = transform.localScale;
        posicionInicial = transform.position;
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        coloresIniciales = new Color[sprites.Length];
        for (int i = 0; i < sprites.Length; i++) coloresIniciales[i] = sprites[i].color;
        Vida = vidaMaxima;
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>())
            if (!c.isTrigger) { cuerpo = c; break; }
    }

    /// <summary>
    /// El jugador y los jefes no chocan (CapasFisica), así que podía quedarse dentro del jefe, donde sus golpes
    /// (que salen hacia delante) no le daban. Ahora tocar el centro del jefe hace daño y lo echa hacia fuera.
    /// </summary>
    protected virtual void FixedUpdate()
    {
        if (!Activo || Muerto || cuerpo == null || player == null) return;
        Bounds b = cuerpo.bounds;
        Vector2 tam = new Vector2(b.size.x * nucleoContacto.x, b.size.y * nucleoContacto.y);
        if (Physics2D.OverlapBox(b.center, tam, 0f, playerLayer) == null) return;

        // Atravesarlo con la Embestida sangrienta o el dash sigue permitido.
        var health = player.GetComponent<PlayerHealth>();
        if (player.IsDashing || (health != null && health.InvulnerableByAbility)) return;

        float dx = player.transform.position.x - b.center.x;
        float fuera = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : -Mirando;
        Vector2 empuje = new Vector2(fuera * empujeContacto.x, empujeContacto.y);
        // Parpadeando tras un golpe no recibe daño, pero igualmente sale del jefe.
        if (!GolpearJugador(player, danoContacto, b.center, empuje)) player.Push(new Vector2(empuje.x, player.GetComponent<Rigidbody2D>().linearVelocity.y), 0.1f);
    }

    protected virtual void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        Reproducir("reposo");
    }

    /// <summary>Lo llama la arena al entrar el jugador.</summary>
    public void Activar(BossArena desde)
    {
        if (Activo || Muerto) return;
        arena = desde;
        Activo = true;
        Actual = this;
        EstadoGeneral = EstadoJefe.Presentacion;
        if (Sonido.ExisteMusica(Sonido.Musica.Jefe)) Sonido.PonerMusica(Sonido.Musica.Jefe, 1f);
        StartCoroutine(Empezar());
    }

    private IEnumerator Empezar()
    {
        MirarAlJugador();
        yield return new WaitForSeconds(retrasoInicio);
        if (Muerto) yield break;
        EstadoGeneral = EstadoJefe.Combate;
        yield return Combate();
    }

    /// <summary>Máquina de estados de combate de cada jefe (un estado por acción). Debe terminar cuando Muerto sea true.</summary>
    protected abstract IEnumerator Combate();

    /// <summary>
    /// Lo llama la arena cuando el jugador sale de la sala a mitad del combate: el jefe vuelve a su sitio con toda
    /// la vida, como al principio, y espera a que vuelva a entrar.
    /// </summary>
    public void Reiniciar()
    {
        if (Muerto || !Activo) return;
        StopAllCoroutines();
        AlReiniciar();
        Activo = false;
        enAccion = false;
        if (Actual == this) Actual = null;
        EstadoGeneral = EstadoJefe.Inactivo;
        Vida = vidaMaxima;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        transform.position = posicionInicial;
        transform.localScale = escalaInicial;
        for (int i = 0; i < sprites.Length; i++) if (sprites[i] != null) sprites[i].color = coloresIniciales[i];
        Reproducir("reposo");
        Sonido.MusicaDeLaEscena();
        Debug.Log($"{nombre}: el jugador salió de la sala, se reinicia.");
    }

    /// <summary>Para volver al estado inicial (fase, recargas, efectos propios) al reiniciar el combate.</summary>
    protected virtual void AlReiniciar() { }

    // ------------------------------------------------------------------ daño y muerte

    public void RecibirDano(float cantidad) => RecibirDano(cantidad, true);

    /// <summary>Con reaccionar = false no reproduce "dano" (quemadura y otros daños por segundo).</summary>
    public void RecibirDano(float cantidad, bool reaccionar)
    {
        if (Muerto || cantidad <= 0f) return;
        if (!Activo) Activar(arena);

        Vida = Mathf.Max(0f, Vida - cantidad);
        if (reaccionar) Sonido.DeEnemigo(gameObject, "golpe", Sonido.Sfx.GolpeEnemigo);
        Collider2D col = GetComponentInChildren<Collider2D>();
        Vector3 cabeza = col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, 0f) : transform.position;
        Game.UI.Pantallas.Numero(cabeza, Mathf.RoundToInt(cantidad), Game.UI.Pantallas.TipoNumero.Dano);
        if (Vida <= 0f)
        {
            Morir();
            return;
        }

        AlRecibirDano();
        if (reaccionar && !enAccion) StartCoroutine(ReaccionDano());
    }

    /// <summary>Para cambios de fase (por ejemplo, el Caballero al 50 % de vida).</summary>
    protected virtual void AlRecibirDano() { }

    private IEnumerator ReaccionDano()
    {
        enAccion = true;
        Mover(0f);
        yield return ReproducirYEsperar("dano");
        enAccion = false;
    }

    private void Morir()
    {
        Muerto = true;
        EstadoGeneral = EstadoJefe.Muerto;
        Sonido.DeEnemigo(gameObject, "muerte", Sonido.Sfx.MuerteJefe);
        // Al vencer al jefe suena la música del menú (la misma de la historia y el Hub).
        if (Sonido.ExisteMusica(Sonido.Musica.Menu)) Sonido.PonerMusica(Sonido.Musica.Menu, 1.5f);
        else Sonido.MusicaDeLaEscena();
        StopAllCoroutines();
        AlMorir();
        Mover(0f);
        Reproducir("muerte");
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>())
            if (c.isTrigger) c.enabled = false;
        CurrencyPickup.Spawn(esenciaPrefab, transform.position + Vector3.up * alturaEsencias, esencias, 1, Currency.Esencias);
        Debug.Log($"{nombre} derrotado: suelta {esencias} Esencias."); 
        Murio?.Invoke();
    }

    /// <summary>Para limpiar efectos propios (la cadena, etc.) al morir.</summary>
    protected virtual void AlMorir() { }

    [ContextMenu("Prueba: recibir 50 de daño")]
    private void PruebaDano50() => RecibirDano(50f);

    [ContextMenu("Prueba: dejar a la mitad de vida")]
    private void PruebaMitad() => RecibirDano(Vida - vidaMaxima * 0.5f + 0.01f);

    // ------------------------------------------------------------------ ayudantes

    protected float DistanciaX => player != null ? player.transform.position.x - transform.position.x : 0f;

    /// <summary>1 si mira a la derecha, -1 si mira a la izquierda (todo el arte mira a la derecha).</summary>
    protected int Mirando => transform.localScale.x >= 0f ? 1 : -1;

    protected void MirarAlJugador() => Mirar(DistanciaX);

    protected void Mirar(float direccionX)
    {
        if (direccionX > 0.01f)
            transform.localScale = new Vector3(Mathf.Abs(escalaInicial.x), escalaInicial.y, escalaInicial.z);
        else if (direccionX < -0.01f)
            transform.localScale = new Vector3(-Mathf.Abs(escalaInicial.x), escalaInicial.y, escalaInicial.z);
    }

    /// <summary>Reproduce un estado del Animator desde el principio (o lo deja seguir si ya está en él).</summary>
    protected void Reproducir(string estado, float velocidad = 1f, bool reiniciar = true)
    {
        if (animator == null) return;
        animator.speed = velocidad;
        if (!reiniciar && estadoActual == estado) return;
        estadoActual = estado;
        animator.Play(estado, 0, 0f);
    }

    /// <summary>Reproduce un estado y espera a que termine (su duración real, dividida por la velocidad).</summary>
    protected IEnumerator ReproducirYEsperar(string estado, float velocidad = 1f)
    {
        Reproducir(estado, velocidad);
        yield return new WaitForSeconds(DuracionDe(estado) / Mathf.Max(0.01f, velocidad));
    }

    /// <summary>Espera hasta el impacto de un ataque y hace sonar su sonido 'adelanto' segundos antes, para que el
    /// golpe del sonido (que empieza con el aire que corta) coincida con el impacto.</summary>
    protected IEnumerator EsperarSonando(float espera, string clave, float adelanto)
    {
        float a = Mathf.Clamp(adelanto, 0f, espera);
        if (espera - a > 0f) yield return new WaitForSeconds(espera - a);
        Sonido.Jefe(clave);
        if (a > 0f) yield return new WaitForSeconds(a);
    }

    protected float DuracionDe(string estado)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0.5f;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip.name.EndsWith("_" + estado)) return clip.length;
        return 0.5f;
    }

    protected void Mover(float velocidadX)
    {
        // No salir de la arena.
        if (arena != null)
        {
            float x = transform.position.x;
            if ((velocidadX < 0f && x <= arena.Izquierda) || (velocidadX > 0f && x >= arena.Derecha)) velocidadX = 0f;
        }
        rb.linearVelocity = new Vector2(velocidadX, rb.linearVelocity.y);
    }

    /// <summary>Camina hacia el jugador con la animación de caminar a la velocidad adecuada.</summary>
    protected void CaminarHaciaJugador(float velocidad, float velocidadNaturalAnim, float multiplicador = 1f)
    {
        MirarAlJugador();
        Mover(Mirando * velocidad * multiplicador);
        float animSpeed = Mathf.Abs(rb.linearVelocity.x) > 0.05f
            ? Mathf.Abs(rb.linearVelocity.x) / Mathf.Max(0.01f, velocidadNaturalAnim)
            : 1f;
        Reproducir(Mathf.Abs(rb.linearVelocity.x) > 0.05f ? "caminar" : "reposo", animSpeed, false);
        if (animator != null) animator.speed = animSpeed;
    }

    /// <summary>¿Hay una pared delante (límite de la arena o un collider de pared)?</summary>
    protected bool ParedDelante(float margen)
    {
        float x = transform.position.x;
        if (arena != null && ((Mirando < 0 && x <= arena.Izquierda + margen) || (Mirando > 0 && x >= arena.Derecha - margen)))
            return true;

        if (paredLayer.value == 0) return false;
        Vector2 origen = (Vector2)transform.position + Vector2.up * 1.5f;
        return Physics2D.Raycast(origen, Vector2.right * Mirando, margen + 0.5f, paredLayer).collider != null;
    }

    /// <summary>
    /// Golpe en un rectángulo delante del jefe (offsetX hacia donde mira). Si alcanza al jugador le quita
    /// "dano" puntos de vida y lo empuja. Devuelve true si le dio.
    /// </summary>
    protected bool Golpear(float offsetX, float offsetY, Vector2 tamano, int corazones, Vector2 empuje)
    {
        Vector2 centro = (Vector2)transform.position + new Vector2(offsetX * Mirando, offsetY);
        Collider2D hit = Physics2D.OverlapBox(centro, tamano, 0f, playerLayer);
        DebugCaja(centro, tamano);
        if (hit == null || player == null) return false;

        float direccionX = Mathf.Sign(hit.transform.position.x - transform.position.x);
        if (Mathf.Abs(direccionX) < 0.01f) direccionX = Mirando;
        GolpearJugador(player, corazones, transform.position, new Vector2(direccionX * empuje.x, empuje.y));
        return true;
    }

    /// <summary>
    /// Daña y empuja al jugador. Primero PlayerHealth (vida, armadura, parpadeo, muerte) y luego el empujón del jefe,
    /// que sustituye al retroceso genérico. Si el jugador está parpadeando (invulnerable) no le pasa nada.
    /// Devuelve true si el golpe contó.
    /// </summary>
    public static bool GolpearJugador(PlayerMovement player, int corazones, Vector2 origen, Vector2 empuje)
    {
        if (player == null) return false;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null)
        {
            if (health.IsInvulnerable) return false;
            if (corazones > 0) health.TakeDamage(corazones, origen);
            if (health.IsDead) return true;
        }
        player.Push(empuje);
        return true;
    }

    protected static void DebugCaja(Vector2 c, Vector2 s)
    {
        Vector2 h = s * 0.5f;
        Debug.DrawLine(c + new Vector2(-h.x, -h.y), c + new Vector2(h.x, -h.y), Color.red, 0.5f);
        Debug.DrawLine(c + new Vector2(h.x, -h.y), c + new Vector2(h.x, h.y), Color.red, 0.5f);
        Debug.DrawLine(c + new Vector2(h.x, h.y), c + new Vector2(-h.x, h.y), Color.red, 0.5f);
        Debug.DrawLine(c + new Vector2(-h.x, h.y), c + new Vector2(-h.x, -h.y), Color.red, 0.5f);
    }
}
