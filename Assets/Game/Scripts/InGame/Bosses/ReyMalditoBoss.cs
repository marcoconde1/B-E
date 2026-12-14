using System.Collections;
using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using UnityEngine;

/// <summary>
/// El Rey Maldito (jefe final, Zona 2, Sala 9). Documento de diseño: 800 de vida, 25 de daño, 6 Esencias.
/// Arte: rey_rig.json (esqueleto del jugador a 2×, corona, capa y espada corrompida). Animaciones: reposo, caminar,
/// combo_espada, disparo_corrupcion, lluvia_cristales, transicion_fase2, dano, muerte.
///   - Fase 1: combo de espada (dos tajos: 0,65 s y 1,4 s; el segundo suelta una onda de choque).
///   - Al 50 % de vida: transicion_fase2 (se corrompe: tinte morado y más rápido).
///   - Fase 2: además dispara cristales de corrupción desde la mano (0,5 s) y hace llover cristales (0,6 s).
///     Los cristales son los mismos de las habilidades del jugador (PixelShapes).
/// Al morir termina la Zona 2 (ZoneExit abre el portal).
///
/// Máquina de estados de combate:
///   Perseguir  → camina hacia el jugador. Cerca → Combo. En fase 2, lejos → Disparos o Lluvia (con recarga).
///   Combo      → combo_espada. → Pausa.
///   Disparos   → ráfagas de cristales en abanico. → Pausa.
///   Lluvia     → invoca cristales: los primeros sobre el jugador, el resto por la arena (ventana para pegarle). → Pausa.
///   Corrupcion → transicion_fase2. → Lluvia.
///   Pausa      → quieto. → Perseguir.
/// </summary>
public class ReyMalditoBoss : BossBase
{
    public enum Estado { Perseguir, Combo, Disparos, Lluvia, Corrupcion, Pausa }

    [Header("Movimiento")]
    [SerializeField] private float velocidadCaminar = 1.3f;
    [Tooltip("Velocidad (u/s) a la que la animación de caminar no patina.")]
    [SerializeField] private float velocidadNaturalCaminar = 1.2f;
    [SerializeField] private float pausaEntreAtaques = 0.7f;

    [Header("Combo de espada (eventos del rig: 0,65 s y 1,4 s)")]
    [SerializeField] private float alcanceGolpe = 2.2f;
    [SerializeField] private float[] golpesCombo = { 0.65f, 1.4f };
    [SerializeField] private Vector2 offsetGolpe = new Vector2(1.6f, 1.2f);
    [SerializeField] private Vector2 tamanoGolpe = new Vector2(2.4f, 2f);
    [SerializeField] private Vector2 empujeGolpe = new Vector2(10f, 8f);
    [SerializeField] private int danoGolpe = 25;

    [Header("Onda de choque (último tajo del combo)")]
    [SerializeField] private Sprite[] ondaChoque;
    [SerializeField] private float velocidadOnda = 7f;
    [SerializeField] private Vector2 empujeOnda = new Vector2(7f, 9f);
    [SerializeField] private int danoOnda = 20;
    [SerializeField] private float escalaArte = 1f;

    [Header("Fase 2 (50 % de vida)")]
    [SerializeField, Range(0f, 1f)] private float umbralFase2 = 0.5f;
    [SerializeField] private float multiplicadorFase2 = 1.25f;
    [SerializeField] private Color tinteFase2 = new Color(0.85f, 0.6f, 1f);

    [Header("Disparo de corrupción (evento del rig: 0,5 s, desde la mano)")]
    [SerializeField] private Transform mano;
    [SerializeField] private float disparo = 0.5f;
    [SerializeField] private int rafagas = 2;
    [SerializeField] private int cristalesPorRafaga = 3;
    [SerializeField] private float abanico = 14f;
    [SerializeField] private float velocidadCristal = 7f;
    [SerializeField] private int danoCristalDisparo = 15;
    [SerializeField] private float recargaDisparos = 5f;

    [Header("Lluvia de cristales (evento del rig: 0,6 s)")]
    [SerializeField] private float invocar = 0.6f;
    [SerializeField] private int cristales = 10;
    [Tooltip("Cuántos caen sobre el jugador (el resto, por toda la arena).")]
    [SerializeField] private int cristalesApuntados = 4;
    [SerializeField] private float entreCristales = 0.22f;
    [SerializeField] private float avisoCristal = 0.75f;
    [SerializeField] private int danoCristalLluvia = 20;
    [SerializeField] private float recargaLluvia = 9f;

    [Header("Estado (solo lectura, para depurar)")]
    [SerializeField] private Estado estado = Estado.Perseguir;

    public bool Fase2 { get; private set; }
    public Estado EstadoActual => estado;

    private float recargaDisparosRestante, recargaLluviaRestante;
    private bool corrupcionPendiente;
    private float Ritmo => Fase2 ? multiplicadorFase2 : 1f;

    // Jefe final: al caer, la pantalla de victoria ("La maldición se rompe") y luego los créditos.
    protected override void AlMorir() => Game.UI.Pantallas.Victoria(4f);

    protected override void AlReiniciar()
    {
        Fase2 = false;
        corrupcionPendiente = false;
        recargaDisparosRestante = recargaLluviaRestante = 0f;
        estado = Estado.Perseguir;
    }

    protected override void AlRecibirDano()
    {
        if (!Fase2 && Vida <= VidaMaxima * umbralFase2)
        {
            Fase2 = true;
            corrupcionPendiente = true;
        }
    }

    protected override IEnumerator Combate()
    {
        estado = Estado.Perseguir;
        while (!Muerto)
        {
            recargaDisparosRestante -= Time.deltaTime;
            recargaLluviaRestante -= Time.deltaTime;
            if (player == null || enAccion) { yield return null; continue; }
            if (corrupcionPendiente) { corrupcionPendiente = false; estado = Estado.Corrupcion; }

            switch (estado)
            {
                case Estado.Perseguir:
                {
                    float d = Mathf.Abs(DistanciaX);
                    if (d <= alcanceGolpe) estado = Estado.Combo;
                    else if (Fase2 && recargaLluviaRestante <= 0f) estado = Estado.Lluvia;
                    else if (Fase2 && recargaDisparosRestante <= 0f && d >= 3f) estado = Estado.Disparos;
                    else
                    {
                        CaminarHaciaJugador(velocidadCaminar, velocidadNaturalCaminar, Ritmo);
                        yield return null;
                    }
                    break;
                }

                case Estado.Combo:
                    yield return Combo();
                    estado = Estado.Pausa;
                    break;

                case Estado.Disparos:
                    recargaDisparosRestante = recargaDisparos;
                    yield return Disparos();
                    estado = Estado.Pausa;
                    break;

                case Estado.Lluvia:
                    recargaLluviaRestante = recargaLluvia;
                    yield return Lluvia();
                    estado = Estado.Pausa;
                    break;

                case Estado.Corrupcion:
                    yield return Corrupcion();
                    recargaDisparosRestante = 3f;
                    estado = Estado.Lluvia;
                    break;

                case Estado.Pausa:
                    Mover(0f);
                    Reproducir("reposo");
                    yield return new WaitForSeconds(pausaEntreAtaques / Ritmo);
                    estado = Estado.Perseguir;
                    break;
            }
        }
    }

    // ------------------------------------------------------------------ ataques

    private IEnumerator Combo()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        float v = Ritmo;
        Reproducir("combo_espada", v);
        float t = 0f;
        for (int i = 0; i < golpesCombo.Length && !Muerto; i++)
        {
            bool ultimo = i == golpesCombo.Length - 1;
            yield return EsperarSonando((golpesCombo[i] - t) / v, ultimo ? Sonido.Sfx.ReyTajoFinal : Sonido.Sfx.ReyTajo, 0.27f);
            t = golpesCombo[i];
            Golpear(offsetGolpe.x, offsetGolpe.y, tamanoGolpe, danoGolpe, empujeGolpe);
            if (i == golpesCombo.Length - 1) LanzarOnda(Mirando, v);
        }
        yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("combo_espada") - t) / v);
        enAccion = false;
    }

    private void LanzarOnda(int direccion, float ritmo)
    {
        Vector2 suelo = (Vector2)transform.position + new Vector2((offsetGolpe.x + tamanoGolpe.x * 0.3f) * direccion, 0f);
        float pared = arena != null ? (direccion > 0 ? arena.Derecha + 1f : arena.Izquierda - 1f) : suelo.x + direccion * 15f;
        BossShockwave.Lanzar(suelo, direccion, ondaChoque, escalaArte, velocidadOnda * ritmo, pared, 4f, true,
            danoOnda, empujeOnda, playerLayer, 20);
    }

    /// <summary>Ráfagas de cristales de corrupción en abanico, desde la mano, apuntando al jugador.</summary>
    private IEnumerator Disparos()
    {
        enAccion = true;
        Mover(0f);
        for (int r = 0; r < rafagas && !Muerto; r++)
        {
            MirarAlJugador();
            Reproducir("disparo_corrupcion", Ritmo);
            yield return new WaitForSeconds(disparo / Ritmo);

            Vector2 boca = mano != null ? (Vector2)mano.position : (Vector2)transform.position + new Vector2(0.8f * Mirando, 2f);
            CombatFx.Chispas(boca, ArteJefes.Brillo, 6, 1.5f);
            Sonido.Jefe(Sonido.Sfx.ReyDisparo);
            Vector2 objetivo = player.GetComponent<Collider2D>() is Collider2D c ? (Vector2)c.bounds.center : (Vector2)player.transform.position;
            Vector2 dir = (objetivo - boca).normalized;
            for (int i = 0; i < cristalesPorRafaga; i++)
            {
                float ang = (i - (cristalesPorRafaga - 1) * 0.5f) * abanico;
                Vector2 d = Quaternion.Euler(0f, 0f, ang) * dir;
                BossProyectil.Lanzar(boca, d * velocidadCristal * Ritmo, danoCristalDisparo, playerLayer);
            }
            yield return new WaitForSeconds(Mathf.Max(0f, DuracionDe("disparo_corrupcion") - disparo) / Ritmo);
        }
        enAccion = false;
    }

    /// <summary>Invoca la lluvia: los primeros cristales caen sobre el jugador y el resto por la arena.</summary>
    private IEnumerator Lluvia()
    {
        enAccion = true;
        Mover(0f);
        MirarAlJugador();
        Reproducir("lluvia_cristales");
        Sonido.Jefe(Sonido.Sfx.ReyLluvia);
        yield return new WaitForSeconds(invocar);
        CombatFx.Chispas((Vector2)transform.position + Vector2.up * 2.6f, ArteJefes.Magenta, 12, 3f, Vector2.up, 120f, 0.5f);

        float izq = arena != null ? arena.Izquierda : transform.position.x - 8f;
        float der = arena != null ? arena.Derecha : transform.position.x + 8f;
        var usados = new List<float>();
        float t = invocar;
        bool enReposo = false;
        for (int i = 0; i < cristales && !Muerto; i++)
        {
            float x;
            if (i < cristalesApuntados && player != null) x = player.transform.position.x + Random.Range(-0.4f, 0.4f);
            else
            {
                x = Random.Range(izq, der);
                for (int k = 0; k < 6 && usados.Exists(u => Mathf.Abs(u - x) < 1f); k++) x = Random.Range(izq, der);
            }
            usados.Add(x);
            BossCristal.Lanzar(x, SueloEn(x), avisoCristal, danoCristalLluvia, playerLayer);
            yield return new WaitForSeconds(entreCristales);
            t += entreCristales;
            // Termina la animación y se queda quieto mientras cae la lluvia (ventana de daño).
            if (!enReposo && t >= DuracionDe("lluvia_cristales")) { Reproducir("reposo"); enReposo = true; }
        }
        yield return new WaitForSeconds(avisoCristal + 0.4f);
        enAccion = false;
    }

    private float SueloEn(float x)
    {
        float y0 = player != null ? Mathf.Max(player.transform.position.y, transform.position.y) : transform.position.y;
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, y0 + 1f), Vector2.down, 8f, LayerMask.GetMask("Ground"));
        return hit.collider != null ? hit.point.y : transform.position.y;
    }

    /// <summary>Paso a la fase 2: transicion_fase2 y su cuerpo se tiñe de corrupción.</summary>
    private IEnumerator Corrupcion()
    {
        enAccion = true;
        Mover(0f);
        Reproducir("transicion_fase2");
        Sonido.Jefe(Sonido.Sfx.ReyFase2);
        float dur = DuracionDe("transicion_fase2");
        var srs = GetComponentsInChildren<SpriteRenderer>();
        var origen = new Color[srs.Length];
        for (int i = 0; i < srs.Length; i++) origen[i] = srs[i].color;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float pulso = 0.8f + 0.2f * Mathf.Sin(t * 18f);
            for (int i = 0; i < srs.Length; i++)
                if (srs[i] != null) srs[i].color = Color.Lerp(origen[i], tinteFase2, k) * new Color(pulso, pulso, pulso, 1f);
            if (Random.value < Time.deltaTime * 25f)
                CombatFx.Subir((Vector2)transform.position + new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.2f, 3f)), ArteJefes.Magenta, 2, 0.3f);
            yield return null;
        }
        for (int i = 0; i < srs.Length; i++) if (srs[i] != null) srs[i].color = Color.Lerp(origen[i], tinteFase2, 1f);
        CombatFx.Chispas((Vector2)transform.position + Vector2.up * 1.8f, ArteJefes.Brillo, 24, 5f, null, 360f, 0.5f);
        enAccion = false;
    }
}
