using UnityEngine;

/// <summary>
/// Ayuda para patrullar sin quedarse atascado (Mirón, Centinela):
///   - Borde: si delante no hay suelo (fin de la plataforma), da la vuelta en vez de caerse o empujar al vacío,
///     salvo que haya un hueco que pueda saltar (EnemyJump lo salta).
///   - Atasco: si quiere andar pero lleva tiempoAtasco s sin moverse (pared que no puede saltar), da la vuelta.
/// Así un punto de patrulla que quedó fuera de su plataforma ya no lo deja empujando contra la pared.
/// </summary>
public class EnemyPatrulla
{
    private const float TiempoAtasco = 0.5f;
    private const float Sondeo = 0.6f;

    private readonly Rigidbody2D rb;
    private readonly Collider2D cuerpo;
    private readonly int suelo;
    private readonly EnemyJump salto;
    private float atasco;

    public EnemyPatrulla(Rigidbody2D rb)
    {
        this.rb = rb;
        foreach (var c in rb.GetComponents<Collider2D>())
            if (!c.isTrigger) { cuerpo = c; break; }
        suelo = LayerMask.GetMask("Ground");
        salto = rb.GetComponent<EnemyJump>();
    }

    /// <summary>¿Debe dar la vuelta andando en dirección dir (±1)? Llamar en FixedUpdate mientras patrulla.</summary>
    public bool DebeGirar(float dir)
    {
        if (cuerpo == null || dir == 0f) return false;
        Bounds b = cuerpo.bounds;

        // Solo con los pies en el suelo (en el aire no hay borde que mirar).
        bool enSuelo = Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.05f), Vector2.down, 0.2f, suelo);
        if (enSuelo)
        {
            Vector2 punta = new Vector2(dir > 0 ? b.max.x + 0.1f : b.min.x - 0.1f, b.min.y + 0.05f);
            // Sin suelo delante: da la vuelta, salvo que sea un hueco que puede saltar (EnemyJump salta).
            if (!Physics2D.Raycast(punta, Vector2.down, Sondeo, suelo) && (salto == null || !salto.PuedeCruzar(dir)))
            { atasco = 0f; return true; }
        }

        if (Mathf.Abs(rb.linearVelocity.x) < 0.05f) atasco += Time.fixedDeltaTime;
        else atasco = 0f;
        if (atasco >= TiempoAtasco) { atasco = 0f; return true; }
        return false;
    }

    public void Reiniciar() => atasco = 0f;
}
