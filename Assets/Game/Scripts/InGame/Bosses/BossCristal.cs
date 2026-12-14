using UnityEngine;

/// <summary>Cristal de la lluvia del Rey Maldito: primero un aviso en el suelo y luego cae desde arriba.</summary>
public class BossCristal : MonoBehaviour
{
    private const float Altura = 7f, Velocidad = 15f;
    private float aviso, edad, sueloY;
    private int dano;
    private LayerMask playerLayer;
    private SpriteRenderer marca, cristal;
    private bool golpeo;

    /// <param name="x">Donde cae.</param>
    /// <param name="sueloY">Altura del suelo en x (el aviso se dibuja ahí).</param>
    public static void Lanzar(float x, float sueloY, float aviso, int dano, LayerMask playerLayer)
    {
        var go = new GameObject("CristalCaida");
        go.transform.position = new Vector3(x, sueloY, 0f);
        var c = go.AddComponent<BossCristal>();
        c.aviso = aviso; c.dano = dano; c.playerLayer = playerLayer; c.sueloY = sueloY;
        c.marca = go.AddComponent<SpriteRenderer>();
        c.marca.sprite = ArteJefes.Aviso();
        c.marca.sortingOrder = 4;
        var cGo = new GameObject("Cristal");
        cGo.transform.SetParent(go.transform, false);
        c.cristal = cGo.AddComponent<SpriteRenderer>();
        c.cristal.sprite = Game.Combat.PixelShapes.FallingShard; // el de la Lluvia de cristales del jugador
        c.cristal.sortingOrder = 21;
        c.cristal.enabled = false;
    }

    private void Update()
    {
        edad += Time.deltaTime;
        if (edad < aviso)
        {
            // Parpadea cada vez más rápido.
            float ritmo = Mathf.Lerp(6f, 18f, edad / aviso);
            marca.color = new Color(1f, 1f, 1f, Mathf.Sin(edad * ritmo) > -0.2f ? 1f : 0.35f);
            return;
        }

        cristal.enabled = true;
        float caida = (edad - aviso) * Velocidad;
        float y = Mathf.Max(0f, Altura - caida);
        cristal.transform.localPosition = new Vector3(0f, y - cristal.sprite.bounds.min.y, 0f); // la punta toca el suelo

        if (!golpeo)
        {
            Bounds b = cristal.bounds;
            Collider2D hit = Physics2D.OverlapBox(b.center, b.size * 0.8f, 0f, playerLayer);
            if (hit != null)
            {
                var pm = hit.GetComponentInParent<_Scripts.Player.PlayerMovement>();
                float dir = Mathf.Sign(hit.transform.position.x - transform.position.x);
                golpeo = BossBase.GolpearJugador(pm, dano, b.center, new Vector2((dir == 0 ? 1 : dir) * 5f, 6f));
            }
        }

        if (y <= 0f)
        {
            Game.Audio.Sonido.Jefe(Game.Audio.Sonido.Sfx.ReyCristal);
            Game.Combat.CombatFx.Chispas(new Vector2(transform.position.x, sueloY + PixelArt.Px(3f)), ArteJefes.Brillo, 10, 3.5f,
                Vector2.up, 150f, 0.35f);
            Destroy(gameObject);
        }
    }
}
