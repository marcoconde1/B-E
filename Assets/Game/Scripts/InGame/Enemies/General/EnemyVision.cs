using _Scripts.Player;
using UnityEngine;

/// <summary>
/// Vista de los enemigos (Mirón, Centinela, Mago): ven al jugador si está delante, dentro de un cono,
/// a menos de la distancia de visión y sin suelo ni paredes (capa Ground) en medio.
/// Agachado (modo silencioso) se le ve a la mitad de distancia.
/// </summary>
public static class EnemyVision
{
    /// <summary>Ángulo del cono a cada lado de la mirada (grados).</summary>
    public const float MedioAngulo = 40f;
    /// <summary>Multiplica la distancia de visión si el jugador está agachado.</summary>
    public const float FactorAgachado = 0.5f;
    /// <summary>Si el jugador está a menos de esto en horizontal (encima o debajo), el enemigo no se mueve ni se gira.</summary>
    public const float ZonaMuerta = 0.3f;

    private static PlayerMovement cache;
    private static Collider2D cacheCollider;

    public static PlayerMovement Jugador
    {
        get
        {
            if (cache == null)
            {
                cache = Object.FindAnyObjectByType<PlayerMovement>();
                cacheCollider = cache != null ? cache.GetComponent<Collider2D>() : null;
            }
            return cache;
        }
    }

    /// <param name="ojos">Desde dónde mira el enemigo.</param>
    /// <param name="mirada">1 si mira a la derecha, -1 a la izquierda.</param>
    public static bool VeAlJugador(Vector2 ojos, float mirada, float distancia)
    {
        PlayerMovement p = Jugador;
        if (p == null || !p.isActiveAndEnabled) return false;

        Vector2 objetivo = cacheCollider != null ? (Vector2)cacheCollider.bounds.center : (Vector2)p.transform.position;
        Vector2 hacia = objetivo - ojos;
        float d = hacia.magnitude;
        if (p.IsCrouching) distancia *= FactorAgachado;
        if (d > distancia) return false;
        if (d > 0.01f && Vector2.Angle(new Vector2(mirada, 0f), hacia) > MedioAngulo) return false;

        // Algo de la capa Ground entre los ojos y el jugador tapa la vista.
        return !Physics2D.Linecast(ojos, objetivo, LayerMask.GetMask("Ground"));
    }

    public static void Dibujar(Vector2 ojos, float mirada, float distancia)
    {
        Vector2 a = Quaternion.Euler(0, 0, MedioAngulo) * new Vector2(mirada, 0f);
        Vector2 b = Quaternion.Euler(0, 0, -MedioAngulo) * new Vector2(mirada, 0f);
        Debug.DrawRay(ojos, a * distancia, Color.red);
        Debug.DrawRay(ojos, b * distancia, Color.red);
    }
}
