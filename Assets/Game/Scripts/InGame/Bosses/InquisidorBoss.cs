using System.Collections;
using Game.Audio;
using UnityEngine;

/// <summary>
/// El Inquisidor Ciego (minijefe de la Zona 2, Sala 8). Documento de diseño: 350 de vida, 20 de daño, 3 Esencias.
/// Arte: inquisidor_rig.json (mandoble). Animaciones: reposo, caminar, barrido, salto_onda, dano, muerte.
///
/// Es ciego: no te ve, te OYE. Va hacia el último sitio donde oyó al jugador (andar, saltar, atacar o hacer dash
/// hace ruido: PlayerMovement.CurrentNoiseRadius). Quedarse quieto lejos de él lo despista; pegarle lo delata.
///
/// Máquina de estados de combate:
///   Perseguir → camina hacia lo último que oyó.   Jugador al alcance (y oído) → Barrido.
///                                                 Lejos y salto listo → Salto.  Llega y no hay nadie → Escuchar.
///   Escuchar  → quieto, escuchando unos instantes. → Perseguir.
///   Barrido   → tajo horizontal con el mandoble (aviso desde 0,5 s, golpe a 0,9 s), delante a la altura del torso. → Pausa.
///   Salto     → despega a 0,85 s hacia lo que oyó y aterriza a 1,25 s: golpe y dos ondas por el suelo
///               (hay que saltarlas). El arco del salto lo hace la animación; el código solo lo desplaza. → Pausa.
///   Pausa     → quieto pausaEntreAtaques s. → Perseguir.
/// </summary>
public class InquisidorBoss : BossBase
{
    public enum Estado { Perseguir, Escuchar, Barrido, Salto, Pausa }

    [Header("Movimiento")]
    [SerializeField] private float velocidadCaminar = 1.1f;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar no patina.")]
    [SerializeField] private float velocidadNaturalCaminar = 0.9f;
    [SerializeField] private float pausaEntreAtaques = 0.6f;

    [Header("Oído (es ciego)")]
    [Tooltip("Distancia extra a la que oye el ruido del jugador (se suma al radio de ruido que hace).")]
    [SerializeField] private float oidoExtra = 4f;
    [Tooltip("A esta distancia lo oye siempre, aunque esté quieto (respiración).")]
    [SerializeField] private float oidoCerca = 2.5f;
    [SerializeField] private float tiempoEscuchando = 0.9f;

    [Header("Barrido (eventos del rig: aviso 0,5 s, golpe 0,9 s)")]
    [SerializeField] private float alcanceBarrido = 2.2f;
    [SerializeField] private float golpeBarrido = 0.9f;
    [SerializeField] private Vector2 offsetBarrido = new Vector2(1.3f, 1.4f);
    [SerializeField] private Vector2 tamanoBarrido = new Vector2(2.6f, 1.5f);
    [SerializeField] private Vector2 empujeBarrido = new Vector2(10f, 6f);
    [SerializeField] private int danoBarrido = 20;

    [Header("Salto con onda (eventos del rig: despega 0,85 s, aterriza 1,25 s)")]
    [SerializeField] private float distanciaMinSalto = 3f;
    [SerializeField] private float distanciaMaxSalto = 5f;
    [SerializeField] private float recargaSalto = 4.5f;
    [SerializeField] private float despegue = 0.85f;
    [SerializeField] private float aterrizaje = 1.25f;
    [SerializeField] private Vector2 tamanoCaida = new Vector2(3f, 1.4f);
    [SerializeField] private Vector2 empujeCaida = new Vector2(9f, 8f);
    [SerializeField] private int danoCaida = 20;
    [SerializeField] private Sprite[] ondaChoque;
    [SerializeField] private float velocidadOnda = 6f;
    [SerializeField] private Vector2 empujeOnda = new Vector2(7f, 9f);
    [SerializeField] private int danoOnda = 15;
    [SerializeField] private float escalaArte = 1f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Perseguir;

    public Estado EstadoActual => estado;

    private float objetivoX;
    private float ultimaVezOido = -99f;
    private float recargaSaltoRestante = 2f;

    private bool LoOyeAhora => Time.time - ultimaVezOido < 0.6f;

    protected override void Awake()
    {
        base.Awake();
        objetivoX = transform.position.x;
    }

    // Si le pegan sabe dónde estás.
    protected override void AlRecibirDano() => Oir(true);

    private void Oir(bool seguro = false)
    {
        if (player == null) return;
        float d = Vector2.Distance(player.transform.position, transform.position);
        if (seguro || d <= oidoCerca || (player.CurrentNoiseRadius > 0f && d <= player.CurrentNoiseRadius + oidoExtra))
        {
            objetivoX = player.transform.position.x;
            ultimaVezOido = Time.time;
        }
    }

    protected override IEnumerator Combate()
    {
        estado = Estado.Perseguir;
        Oir(true);
        while (!Muerto)
        {
            recargaSaltoRestante -= Time.deltaTime;
            Oir();
            if (player == null || enAccion) { yield return null; continue; }

            switch (estado)
            {
                case Estado.Perseguir:
                {
                    float alJugador = Mathf.Abs(DistanciaX);
                    float alObjetivo = objetivoX - transform.position.x;
                    if (LoOyeAhora && alJugador <= alcanceBarrido * 0.85f) estado = Estado.Barrido;
                    else if (LoOyeAhora && recargaSaltoRestante <= 0f && Mathf.Abs(alObjetivo) >= distanciaMinSalto) estado = Estado.Salto;
                    else if (Mathf.Abs(alObjetivo) < 0.3f) estado = Estado.Escuchar;
                    else
                    {
                        Mirar(alObjetivo);
                        Mover(Mirando * velocidadCaminar);
                        float v = Mathf.Abs(rb.linearVelocity.x);
                        Reproducir(v > 0.05f ? "caminar" : "reposo", v > 0.05f ? v / velocidadNaturalCaminar : 1f, false);
                        if (animator != null && v > 0.05f) animator.speed = v / velocidadNaturalCaminar;
                        yield return null;
                    }
                    break;
                }

                case Estado.Escuchar:
                {
                    Mover(0f);
                    Reproducir("reposo");
                    float t = 0f;
                    while (t < tiempoEscuchando && !LoOyeAhora && !Muerto) { t += Time.deltaTime; Oir(); yield return null; }
                    estado = Estado.Perseguir;
                    break;
                }

                case Estado.Barrido:
                    yield return Barrido();
                    estado = Estado.Pausa;
                    break;

                case Estado.Salto:
                    recargaSaltoRestante = recargaSalto;
                    yield return Salto();
                    estado = Estado.Pausa;
                    break;

                case Estado.Pausa:
                    Mover(0f);
                    Reproducir("reposo");
                    yield return new WaitForSeconds(pausaEntreAtaques);
                    estado = Estado.Perseguir;
                    break;
            }
        }
    }

    /// <summary>Tajo horizontal con el mandoble: avisa (alza el arma) y golpea delante a la altura del torso.</summary>
    private IEnumerator Barrido()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        Reproducir("barrido");
        yield return EsperarSonando(golpeBarrido, Sonido.Sfx.InquisidorBarrido, 0.36f);
        if (Golpear(offsetBarrido.x, offsetBarrido.y, tamanoBarrido, danoBarrido, empujeBarrido))
            Game.Combat.CombatFx.Chispas((Vector2)transform.position + new Vector2(offsetBarrido.x * Mirando * 1.4f, offsetBarrido.y),
                Game.Combat.CombatFx.Impacto, 8, 3f);
        yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("barrido") - golpeBarrido));
        enAccion = false;
    }

    /// <summary>Se agacha, salta hacia lo que oyó y al aterrizar golpea y suelta dos ondas, una a cada lado.</summary>
    private IEnumerator Salto()
    {
        enAccion = true;
        Mover(0f);
        Mirar(objetivoX - transform.position.x);
        Reproducir("salto_onda");
        yield return new WaitForSeconds(despegue);
        Sonido.Jefe(Sonido.Sfx.InquisidorSalto);

        float destino = transform.position.x + Mathf.Clamp(objetivoX - transform.position.x, -distanciaMaxSalto, distanciaMaxSalto);
        if (arena != null) destino = Mathf.Clamp(destino, arena.Izquierda, arena.Derecha);
        float vuelo = Mathf.Max(0.1f, aterrizaje - despegue);
        float vx = (destino - transform.position.x) / vuelo;
        Game.Combat.CombatFx.Chispas((Vector2)transform.position, new Color(0.6f, 0.55f, 0.5f), 8, 2f, Vector2.up, 160f);

        // El arco lo dibuja la animación; aquí solo avanza en horizontal.
        float t = 0f;
        while (t < vuelo) { t += Time.deltaTime; rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y); yield return null; }
        Mover(0f);

        Sonido.Jefe(Sonido.Sfx.InquisidorAterrizaje);
        Golpear(0f, tamanoCaida.y * 0.5f, tamanoCaida, danoCaida, empujeCaida);
        Vector2 pie = transform.position;
        foreach (int lado in new[] { -1, 1 })
        {
            float pared = arena != null ? (lado > 0 ? arena.Derecha + 1f : arena.Izquierda - 1f) : pie.x + lado * 15f;
            BossShockwave.Lanzar(pie + Vector2.right * lado * 0.9f, lado, ondaChoque, escalaArte, velocidadOnda, pared, 4f, true,
                danoOnda, empujeOnda, playerLayer, 20);
        }
        Game.Combat.CombatFx.Chispas(pie + Vector2.up * 0.2f, new Color(0.6f, 0.55f, 0.5f), 14, 4f, Vector2.up, 170f, 0.4f);

        yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("salto_onda") - aterrizaje));
        enAccion = false;
    }
}
