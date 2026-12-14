using System.Collections;
using Game.Audio;
using UnityEngine;

/// <summary>
/// Caballero Acorazado (jefe de la Zona 1, Sala 9). Documento de diseño: 300 de vida, 20 de daño, 6 Esencias.
///   - Golpe pesado: alza la espada (~0,9 s de aviso) y golpea el suelo; suelta una onda de choque
///     que recorre el suelo y hay que saltar.
///   - Embestida con escudo: carga por la sala; si choca contra una pared queda aturdido 2-3 s (ventana de daño).
///   - Con el 50 % de vida acelera (×1,4) y encadena dos golpes pesados.
/// Máquina de estados de combate:
///   Perseguir   → camina hacia el jugador.             Cerca → GolpePesado. Lejos y embestida lista → Embestida.
///   GolpePesado → golpe + onda de choque.               En fase 2 repite una vez; después → Pausa.
///   Embestida   → carga hasta la pared o el tiempo máx.  Si se estrella → Aturdido; si no → Pausa.
///   Aturdido    → tiempoAturdido s quieto (ventana de daño). → Pausa.
///   Pausa       → quieto pausaEntreAtaques s.           → Perseguir.
/// El impacto del golpe pesado (1,58 s) se midió en el rig: es cuando la espada toca el suelo.
/// </summary>
public class CaballeroBoss : BossBase
{
    public enum Estado { Perseguir, GolpePesado, Embestida, Aturdido, Pausa }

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

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Perseguir;

    public bool Fase2 { get; private set; }
    public bool Aturdido => estado == Estado.Aturdido;
    public Estado EstadoActual => estado;

    private float recargaEmbestidaRestante = 2f;
    private int golpesSeguidos;
    private bool chocoPared;
    private float Ritmo => Fase2 ? multiplicadorFase2 : 1f;

    protected override void AlReiniciar()
    {
        Fase2 = false;
        golpesSeguidos = 0;
        chocoPared = false;
        recargaEmbestidaRestante = 2f;
        estado = Estado.Perseguir;
    }

    protected override void AlRecibirDano()
    {
        if (!Fase2 && Vida <= VidaMaxima * umbralFase2)
        {
            Fase2 = true;
            Debug.Log($"{Nombre}: fase 2 (×{multiplicadorFase2}).");
        }
    }

    private void CambiarEstado(Estado nuevo)
    {
        estado = nuevo;
        if (nuevo == Estado.GolpePesado) golpesSeguidos = 0;
    }

    protected override IEnumerator Combate()
    {
        CambiarEstado(Estado.Perseguir);
        while (!Muerto)
        {
            recargaEmbestidaRestante -= Time.deltaTime;
            // Reaccionando a un golpe (BossBase) o sin jugador: espera.
            if (player == null || enAccion)
            {
                yield return null;
                continue;
            }

            switch (estado)
            {
                case Estado.Perseguir:
                {
                    float distancia = Mathf.Abs(DistanciaX);
                    if (distancia <= alcanceGolpe) CambiarEstado(Estado.GolpePesado);
                    else if (recargaEmbestidaRestante <= 0f && distancia >= distanciaMinEmbestida) CambiarEstado(Estado.Embestida);
                    else
                    {
                        CaminarHaciaJugador(velocidadCaminar, velocidadNaturalCaminar, Ritmo);
                        yield return null;
                    }
                    break;
                }

                case Estado.GolpePesado:
                    yield return GolpePesado();
                    golpesSeguidos++;
                    // En fase 2 encadena dos golpes pesados.
                    if (!(Fase2 && golpesSeguidos < 2 && !Muerto)) CambiarEstado(Estado.Pausa);
                    break;

                case Estado.Embestida:
                    recargaEmbestidaRestante = recargaEmbestida;
                    yield return Embestida();
                    CambiarEstado(chocoPared ? Estado.Aturdido : Estado.Pausa);
                    break;

                case Estado.Aturdido:
                    yield return Aturdimiento();
                    CambiarEstado(Estado.Pausa);
                    break;

                case Estado.Pausa:
                    yield return Pausa();
                    CambiarEstado(Estado.Perseguir);
                    break;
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

        yield return EsperarSonando(impactoGolpe / ritmo, Sonido.Sfx.CaballeroGolpe, 0.28f);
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
        Sonido.Jefe(Sonido.Sfx.CaballeroCarga);
        yield return ReproducirYEsperar("embestida_inicio", ritmo);
        Sonido.Jefe(Sonido.Sfx.CaballeroEmbestida);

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
        chocoPared = ParedDelante(0.4f);
        if (chocoPared) Sonido.Jefe(Sonido.Sfx.CaballeroChoque);
        enAccion = false;
    }

    // Se estrelló contra la pared: rebota un poco y queda aturdido (ventana de daño).
    private IEnumerator Aturdimiento()
    {
        enAccion = true;
        rb.linearVelocity = new Vector2(-Mirando * 2f, 3f);
        Reproducir("aturdido"); // recibe daño (ventana de daño) pero sigue con la animación de aturdido
        yield return new WaitForSeconds(tiempoAturdido);
        enAccion = false;
    }
}
