using UnityEngine;

/// <summary>
/// Cristal de corrupción del Rey Maldito (el mismo del Disparo de corrupción del jugador): vuela recto, daña al
/// jugador y se rompe contra el escenario.
/// </summary>
public class BossProyectil : MonoBehaviour
{
    private Vector2 velocidad;
    private int dano;
    private float vida = 4f, edad;
    private LayerMask playerLayer, suelo;
    private SpriteRenderer sr;

    public static BossProyectil Lanzar(Vector2 desde, Vector2 velocidad, int dano, LayerMask playerLayer)
    {
        var go = new GameObject("CristalCorrupcion");
        go.transform.position = desde;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocidad.y, velocidad.x) * Mathf.Rad2Deg);
        var p = go.AddComponent<BossProyectil>();
        p.velocidad = velocidad; p.dano = dano; p.playerLayer = playerLayer;
        p.suelo = LayerMask.GetMask("Ground");
        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sprite = Game.Combat.PixelShapes.Shard;
        p.sr.sortingOrder = 21;
        return p;
    }

    private void Update()
    {
        edad += Time.deltaTime;
        transform.position += (Vector3)(velocidad * Time.deltaTime);
        Vector2 p = transform.position;
        if (Random.value < Time.deltaTime * 20f)
            Game.Combat.CombatFx.Chispas(p, ArteJefes.Magenta, 1, 0.6f, -velocidad, 40f, 0.25f);

        Collider2D jugador = Physics2D.OverlapCircle(p, PixelArt.Px(4f), playerLayer);
        if (jugador != null)
        {
            var pm = jugador.GetComponentInParent<_Scripts.Player.PlayerMovement>();
            BossBase.GolpearJugador(pm, dano, p, new Vector2(Mathf.Sign(velocidad.x) * 6f, 5f));
            Romper();
            return;
        }
        Collider2D pared = Physics2D.OverlapCircle(p, PixelArt.Px(2f), suelo);
        if ((pared != null && !pared.isTrigger && pared.GetComponent<PlatformEffector2D>() == null) || edad >= vida) Romper();
    }

    private void Romper()
    {
        Game.Combat.CombatFx.Chispas(transform.position, ArteJefes.Brillo, 7, 2.5f);
        Destroy(gameObject);
    }
}
