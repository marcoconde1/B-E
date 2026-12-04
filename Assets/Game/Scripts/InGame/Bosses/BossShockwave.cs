using UnityEngine;
using _Scripts.Player;

/// <summary>
/// Onda de choque (vfx_onda_choque_1..3). Dos usos:
///   - Viaja por el suelo y daña y empuja al jugador si no la salta (golpe pesado del Caballero).
///   - Solo efecto en el sitio del impacto (mazo del Carcelero): velocidad 0 y sin golpe.
/// Se crea por código con Lanzar(); no necesita prefab.
/// </summary>
public class BossShockwave : MonoBehaviour
{
    private Sprite[] frames;
    private SpriteRenderer sr;
    private float velocidad;
    private float limiteX;
    private int direccion;
    private float vida;
    private float edad;
    private bool golpea;
    private bool yaGolpeo;
    private Vector2 empuje;
    private int corazones;
    private LayerMask playerLayer;
    private const float TiempoFotograma = 0.08f;

    /// <param name="posicion">Punto del suelo donde nace.</param>
    /// <param name="direccion">1 derecha, -1 izquierda.</param>
    /// <param name="escala">Escala del sprite: 1 según la norma de PixelArt.</param>
    /// <param name="limiteX">X donde se deshace (la pared de la arena).</param>
    public static BossShockwave Lanzar(Vector2 posicion, int direccion, Sprite[] frames, float escala, float velocidad,
        float limiteX, float duracionMax, bool golpea, int corazones, Vector2 empuje, LayerMask playerLayer, int ordenDibujo)
    {
        if (frames == null || frames.Length == 0) return null;

        var go = new GameObject("OndaDeChoque");
        go.transform.position = posicion;
        go.transform.localScale = new Vector3(escala * (direccion < 0 ? -1f : 1f), escala, 1f);

        var wave = go.AddComponent<BossShockwave>();
        wave.frames = frames;
        wave.sr = go.AddComponent<SpriteRenderer>();
        wave.sr.sprite = frames[0];
        wave.sr.sortingOrder = ordenDibujo;
        wave.velocidad = velocidad;
        wave.direccion = direccion < 0 ? -1 : 1;
        wave.limiteX = limiteX;
        wave.vida = duracionMax;
        wave.golpea = golpea;
        wave.empuje = empuje;
        wave.corazones = corazones;
        wave.playerLayer = playerLayer;
        return wave;
    }

    private void Update()
    {
        edad += Time.deltaTime;

        // Crece con los 3 fotogramas y luego alterna los dos más grandes.
        int i = (int)(edad / TiempoFotograma);
        int frame = i < frames.Length ? i : frames.Length - 2 + (i % 2);
        sr.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];

        if (velocidad > 0f)
        {
            transform.position += Vector3.right * (direccion * velocidad * Time.deltaTime);
            bool pasada = direccion > 0 ? transform.position.x >= limiteX : transform.position.x <= limiteX;
            if (pasada) vida = Mathf.Min(vida, edad + 0.1f);
        }

        if (golpea && !yaGolpeo)
        {
            Bounds b = sr.bounds;
            // Solo la parte baja: se puede saltar.
            Vector2 centro = new Vector2(b.center.x, b.min.y + b.size.y * 0.35f);
            Vector2 tamano = new Vector2(b.size.x * 0.8f, b.size.y * 0.7f);
            Collider2D hit = Physics2D.OverlapBox(centro, tamano, 0f, playerLayer);
            if (hit != null)
            {
                PlayerMovement p = hit.GetComponentInParent<PlayerMovement>();
                // Si el jugador parpadea (invulnerable) la onda sigue y puede darle más adelante.
                yaGolpeo = BossBase.GolpearJugador(p, corazones, transform.position, new Vector2(direccion * empuje.x, empuje.y));
            }
        }

        // Se desvanece al final.
        float resta = vida - edad;
        if (resta < 0.15f)
        {
            Color c = sr.color;
            c.a = Mathf.Clamp01(resta / 0.15f);
            sr.color = c;
        }
        if (edad >= vida) Destroy(gameObject);
    }
}
