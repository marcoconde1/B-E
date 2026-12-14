using System.Collections;
using Game.Audio;
using UnityEngine;

/// <summary>
/// El Carcelero (minijefe de la Zona 1, Sala 8). Documento de diseño: 250 de vida, 15 de daño,
/// golpe con mazo y cadenas que atraen al jugador. 3 Esencias.
///
/// Máquina de estados de combate:
///   Perseguir → camina hacia el jugador.            Cerca → GolpeMazo.
///                                                   A media distancia y cadena lista → Cadena.
///   GolpeMazo → alza el mazo desde 0,45 s y golpea el suelo a 1,15 s (onda de choque visual). → Pausa.
///   Cadena    → lanza la cadena (0,6 s). Si engancha al jugador lo atrae (1,1 – 1,4 s) → GolpeMazo; si no → Pausa.
///   Pausa     → quieto pausaEntreAtaques s. → Perseguir.
/// Tiempos sacados de carcelero_rig.json (eventos y cadena).
/// </summary>
public class CarceleroBoss : BossBase
{
    public enum Estado { Perseguir, GolpeMazo, Cadena, Pausa }

    [Header("Movimiento")]
    [SerializeField] private float velocidadCaminar = 0.87f;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar no patina.")]
    [SerializeField] private float velocidadNaturalCaminar = 0.87f;
    [SerializeField] private float pausaEntreAtaques = 0.7f;

    [Header("Golpe con mazo")]
    [SerializeField] private float alcanceMazo = 1.9f;
    [SerializeField] private float impactoMazo = 1.15f;
    [Tooltip("Centro del golpe delante del Carcelero (x) y sobre el suelo (y).")]
    [SerializeField] private Vector2 offsetGolpe = new Vector2(1.9f, 0.65f);
    [SerializeField] private Vector2 tamanoGolpe = new Vector2(1.9f, 1.3f);
    [SerializeField] private Vector2 empujeMazo = new Vector2(9f, 7f);
    [Tooltip("Daño del mazo (vida del jugador: 100).")]
    [SerializeField] private int danoMazo = 15;
    [SerializeField] private Sprite[] ondaChoque;

    [Header("Cadena")]
    [Tooltip("Mano de la que sale la cadena (antebrazo_d/mano).")]
    [SerializeField] private Transform mano;
    [SerializeField] private Sprite eslabon;
    [SerializeField] private Sprite grillete;
    [Tooltip("Alcance de la cadena: 140 px del arte (140 × 0,0375).")]
    [SerializeField] private float alcanceCadena = 5.25f;
    [Tooltip("No lanza la cadena si el jugador está más cerca que esto (mejor el mazo).")]
    [SerializeField] private float distanciaMinCadena = 2.5f;
    [SerializeField] private float recargaCadena = 5f;
    [SerializeField] private float lanzarS = 0.6f;
    [SerializeField] private float extendidaS = 0.75f;
    [SerializeField] private float tirarS = 1.1f;
    [SerializeField] private float recogidaS = 1.4f;
    [Tooltip("Dónde deja al jugador al atraerlo, delante del Carcelero.")]
    [SerializeField] private float distanciaTiron = 1.4f;

    [Tooltip("Escala de los sprites de la cadena y la onda: 1 según la norma de PixelArt.")]
    [SerializeField] private float escalaArte = 1f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Perseguir;

    private BossChain cadena;
    private float recargaCadenaRestante = 1.5f;

    public Estado EstadoActual => estado;

    protected override void Awake()
    {
        base.Awake();
        cadena = BossChain.Crear(eslabon, grillete, escalaArte, 20);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (cadena != null) Destroy(cadena.gameObject);
    }

    protected override void AlMorir()
    {
        if (cadena != null) cadena.Ocultar();
    }

    protected override void AlReiniciar()
    {
        if (cadena != null) cadena.Ocultar();
        recargaCadenaRestante = 1.5f;
        estado = Estado.Perseguir;
    }

    private void CambiarEstado(Estado nuevo) => estado = nuevo;

    protected override IEnumerator Combate()
    {
        CambiarEstado(Estado.Perseguir);
        while (!Muerto)
        {
            recargaCadenaRestante -= Time.deltaTime;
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
                    if (distancia <= alcanceMazo) CambiarEstado(Estado.GolpeMazo);
                    else if (recargaCadenaRestante <= 0f && distancia >= distanciaMinCadena && distancia <= alcanceCadena)
                        CambiarEstado(Estado.Cadena);
                    else
                    {
                        CaminarHaciaJugador(velocidadCaminar, velocidadNaturalCaminar);
                        yield return null;
                    }
                    break;
                }

                case Estado.GolpeMazo:
                    yield return GolpeMazo();
                    CambiarEstado(Estado.Pausa);
                    break;

                case Estado.Cadena:
                {
                    recargaCadenaRestante = recargaCadena;
                    bool enganchado = false;
                    yield return LanzarCadena(r => enganchado = r);
                    CambiarEstado(enganchado && !Muerto ? Estado.GolpeMazo : Estado.Pausa);
                    break;
                }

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
        yield return new WaitForSeconds(pausaEntreAtaques);
    }

    private IEnumerator GolpeMazo()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        Reproducir("golpe_mazo");

        yield return EsperarSonando(impactoMazo, Sonido.Sfx.CarceleroMazo, 0.2f);
        Golpear(offsetGolpe.x, offsetGolpe.y, tamanoGolpe, danoMazo, empujeMazo);
        Vector2 suelo = (Vector2)transform.position + new Vector2(offsetGolpe.x * Mirando, 0f);
        BossShockwave.Lanzar(suelo, Mirando, ondaChoque, escalaArte, 0f, suelo.x, 0.35f, false, 0, Vector2.zero, playerLayer, 20);

        yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("golpe_mazo") - impactoMazo));
        enAccion = false;
    }

    private IEnumerator LanzarCadena(System.Action<bool> resultado)
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        Reproducir("lanzar_cadena");

        float t = 0f;
        bool enganchado = false, sonoCadena = false;
        Vector2 direccion = Vector2.right * Mirando;
        float largoMax = alcanceCadena;
        Rigidbody2D playerRb = player != null ? player.GetComponent<Rigidbody2D>() : null;
        Collider2D playerCol = player != null ? player.GetComponent<Collider2D>() : null;

        while (t < DuracionDe("lanzar_cadena"))
        {
            t += Time.deltaTime;
            Vector2 desde = mano != null ? (Vector2)mano.position : (Vector2)transform.position + Vector2.up * 2f;

            if (t < lanzarS)
            {
                // Apunta al jugador hasta que lanza (casi horizontal: ±25°).
                if (player != null)
                {
                    Vector2 objetivo = playerCol != null ? (Vector2)playerCol.bounds.center : (Vector2)player.transform.position;
                    Vector2 d = objetivo - desde;
                    float ang = Mathf.Clamp(Mathf.Atan2(d.y, Mathf.Abs(d.x)) * Mathf.Rad2Deg, -25f, 25f) * Mathf.Deg2Rad;
                    direccion = new Vector2(Mathf.Cos(ang) * Mirando, Mathf.Sin(ang));
                }
                yield return null;
                continue;
            }

            if (!sonoCadena) { sonoCadena = true; Sonido.Jefe(Sonido.Sfx.CarceleroCadena); }

            Vector2 punta;
            if (enganchado)
            {
                punta = playerCol != null ? (Vector2)playerCol.bounds.center : (Vector2)player.transform.position;
                player.LockControl(0.1f);

                if (t >= tirarS && t < recogidaS && playerRb != null)
                {
                    // Atrae al jugador hasta delante del Carcelero.
                    float destinoX = transform.position.x + Mirando * distanciaTiron;
                    float resta = Mathf.Max(0.05f, recogidaS - t);
                    float vx = (destinoX - playerRb.position.x) / resta;
                    playerRb.linearVelocity = new Vector2(vx, Mathf.Max(playerRb.linearVelocity.y, 0.5f));
                }
                else if (t < tirarS && playerRb != null)
                {
                    playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
                }

                if (t >= recogidaS)
                {
                    enganchado = false;
                    if (playerRb != null) playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
                    largoMax = 0f;
                }
            }
            else
            {
                float largo;
                if (t < extendidaS) largo = Mathf.Lerp(0f, alcanceCadena, (t - lanzarS) / (extendidaS - lanzarS));
                else if (t < tirarS) largo = alcanceCadena;
                else largo = Mathf.Lerp(alcanceCadena, 0f, (t - tirarS) / (recogidaS - tirarS));
                largo = Mathf.Min(largo, largoMax);
                punta = desde + direccion * largo;

                // Engancha si la cadena toca al jugador mientras sale.
                if (t < tirarS && player != null && largo > 0.1f &&
                    Physics2D.Linecast(desde, punta, playerLayer).collider != null)
                {
                    enganchado = true;
                    resultado(true);
                    Sonido.Jefe(Sonido.Sfx.CarceleroEnganche);
                }
            }

            if (t >= recogidaS && !enganchado) cadena.Ocultar();
            else cadena.Dibujar(desde, punta);
            yield return null;
        }

        cadena.Ocultar();
        enAccion = false;
    }
}
