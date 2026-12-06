using System.Collections;
using UnityEngine;

/// <summary>
/// Caballero Acorazado (jefe de la Zona 1, Sala 9). Documento de diseño: 300 de vida, 20 de daño, 6 Esencias.
///   - Golpe pesado: alza la espada (~0,9 s de aviso) y golpea el suelo; suelta una onda de choque
///     que recorre el suelo y hay que saltar.
///   - Embestida con escudo: carga por la sala; si choca contra una pared queda aturdido 2-3 s (ventana de daño).
///   - Con el 50 % de vida acelera (×1,4) y encadena dos golpes pesados.
/// El impacto del golpe pesado (1,58 s) se midió en el rig: es cuando la espada toca el suelo.
/// </summary>
public class CaballeroBoss : BossBase
{
    [Header("Movimiento")]
    [SerializeField] private float velocidadCaminar = 1.0f;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar no patina (medida en el rig: ~1,05).")]
    [SerializeField] private float velocidadNaturalCaminar = 1.05f;
    [SerializeField] private float pausaEntreAtaques = 0.8f;

    [Header("Golpe pesado")]
    [SerializeField] private float alcanceGolpe = 2.45f;
    [SerializeField] private float impactoGolpe = 1.58f;
    [Tooltip("Centro del golpe delante del Caballero (x) y sobre el suelo (y).")]
    [SerializeField] private Vector2 offsetGolpe = new Vector2(2.3f, 0.8f);
    [SerializeField] private Vector2 tamanoGolpe = new Vector2(2.2f, 1.6f);
    [SerializeField] private Vector2 empujeGolpe = new Vector2(10f, 8f);
    [Tooltip("Daño del golpe pesado (vida del jugador: 100).")]
    [SerializeField] private int danoGolpe = 20;

    [Header("Onda de choque")]
    [SerializeField] private Sprite[] ondaChoque;
    [SerializeField] private float velocidadOnda = 7f;
    [SerializeField] private Vector2 empujeOnda = new Vector2(7f, 9f);
    [Tooltip("Daño de la onda de choque.")]
    [SerializeField] private int danoOnda = 15;

    [Header("Embestida con escudo")]
    [Tooltip("Solo embiste si el jugador está al menos a esta distancia.")]
    [SerializeField] private float distanciaMinEmbestida = 3.25f;
    [SerializeField] private float velocidadEmbestida = 7f;
    [Tooltip("Velocidad (u/s) a la que embestida_carrera no patina.")]
    [SerializeField] private float velocidadNaturalCarrera = 3.25f;
    [SerializeField] private float recargaEmbestida = 4f;
    [SerializeField] private float duracionMaxCarrera = 4f;
    [SerializeField] private Vector2 tamanoEmbestida = new Vector2(1.15f, 2.6f);
    [SerializeField] private Vector2 empujeEmbestida = new Vector2(13f, 7f);
    [Tooltip("Daño de la embestida con escudo.")]
    [SerializeField] private int danoEmbestida = 15;
    [Tooltip("Segundos aturdido al chocar contra la pared (el diseño dice 2-3 s).")]
    [SerializeField] private float tiempoAturdido = 2.5f;

    [Header("Fase 2 (50 % de vida)")]
    [SerializeField, Range(0f, 1f)] private float umbralFase2 = 0.5f;
    [SerializeField] private float multiplicadorFase2 = 1.4f;

    [Tooltip("Escala de los sprites de la cadena y la onda: 1 según la norma de PixelArt.")]
    [SerializeField] private float escalaArte = 1f;

    public bool Fase2 { get; private set; }
    public bool Aturdido { get; private set; }

    private float recargaEmbestidaRestante = 2f;
    private float Ritmo => Fase2 ? multiplicadorFase2 : 1f;

    protected override void AlRecibirDano()
    {
        if (!Fase2 && Vida <= VidaMaxima * umbralFase2)
        {
            Fase2 = true;
            Debug.Log($"{Nombre}: fase 2 (×{multiplicadorFase2}).");
        }
    }

    protected override IEnumerator Combate()
    {
        while (!Muerto)
        {
            recargaEmbestidaRestante -= Time.deltaTime;
            if (player == null || enAccion)
            {
                yield return null;
                continue;
            }

            float distancia = Mathf.Abs(DistanciaX);
            if (distancia <= alcanceGolpe)
            {
                yield return GolpePesado();
                if (Fase2 && !Muerto) yield return GolpePesado();
                yield return Pausa();
            }
            else if (recargaEmbestidaRestante <= 0f && distancia >= distanciaMinEmbestida)
            {
                recargaEmbestidaRestante = recargaEmbestida;
                yield return Embestida();
                yield return Pausa();
            }
            else
            {
                CaminarHaciaJugador(velocidadCaminar, velocidadNaturalCaminar, Ritmo);
                yield return null;
            }
        }
    }

    private IEnumerator Pausa()
    {
        Mover(0f);
        Reproducir("reposo");
        yield return new WaitForSeconds(pausaEntreAtaques / Ritmo);
    }

    private IEnumerator GolpePesado()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        float ritmo = Ritmo;
        Reproducir("golpe_pesado", ritmo);

        yield return new WaitForSeconds(impactoGolpe / ritmo);
        Golpear(offsetGolpe.x, offsetGolpe.y, tamanoGolpe, danoGolpe, empujeGolpe);

        // La onda nace donde la espada toca el suelo y recorre la sala hasta la pared.
        Vector2 suelo = (Vector2)transform.position + new Vector2(offsetGolpe.x * Mirando, 0f);
        float pared = arena != null ? (Mirando > 0 ? arena.Derecha + 1f : arena.Izquierda - 1f) : suelo.x + Mirando * 15f;
        BossShockwave.Lanzar(suelo, Mirando, ondaChoque, escalaArte, velocidadOnda * ritmo, pared, 4f, true,
            danoOnda, empujeOnda, playerLayer, 20);

        yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("golpe_pesado") - impactoGolpe) / ritmo);
        enAccion = false;
    }

    private IEnumerator Embestida()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        float ritmo = Ritmo;

        // Se prepara (alza el escudo) y sale disparado hacia donde estaba el jugador.
        yield return ReproducirYEsperar("embestida_inicio", ritmo);

        float velocidad = velocidadEmbestida * ritmo;
        Reproducir("embestida_carrera", velocidad / velocidadNaturalCarrera);
        bool golpeo = false;
        float t = 0f;

        while (t < duracionMaxCarrera && !ParedDelante(0.2f))
        {
            t += Time.deltaTime;
            rb.linearVelocity = new Vector2(Mirando * velocidad, rb.linearVelocity.y);

            if (!golpeo)
                golpeo = Golpear(tamanoEmbestida.x * 0.5f, tamanoEmbestida.y * 0.5f, tamanoEmbestida, danoEmbestida, empujeEmbestida);
            yield return null;
        }

        Mover(0f);
        if (ParedDelante(0.4f))
        {
            // Se estrella: rebota un poco y queda aturdido (ventana de daño).
            rb.linearVelocity = new Vector2(-Mirando * 2f, 3f);
            Aturdido = true;
            Reproducir("aturdido"); // recibe daño (ventana de daño) pero sigue con la animación de aturdido
            yield return new WaitForSeconds(tiempoAturdido);
            Aturdido = false;
        }
        enAccion = false;
    }
}
