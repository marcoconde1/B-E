using _Scripts.Player;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Charco dañino que deja el Mago del Caos al explotar (High Concept): queda en el suelo unos segundos y quita
    /// vida cada medio segundo al jugador que lo pisa. Se dibuja en pixel art por código y burbujea.
    /// </summary>
    public class FxCharco : MonoBehaviour
    {
        private static readonly Color32 Borde = new Color32(0x3a, 0x12, 0x3a, 0xff);
        private static readonly Color32 Oscuro = new Color32(0x6b, 0x1f, 0x5e, 0xff);
        private static readonly Color32 Medio = new Color32(0xa8, 0x2f, 0x7a, 0xff);
        private static readonly Color32 Brillo = new Color32(0xe0, 0x6a, 0xb0, 0xff);

        private float vida, duracion, tic;
        private int dano;
        private Sprite[] fotogramas;
        private SpriteRenderer sr;
        private BoxCollider2D zona;

        /// <param name="centro">Centro de la explosión: el charco cae al suelo que haya debajo.</param>
        /// <param name="fotogramas">Arte del charco (vfx_charco_caos_1-2, alternan). Vacío = se dibuja por código.</param>
        public static void Crear(Vector2 centro, float radio, float duracion, int dano, Sprite[] fotogramas = null)
        {
            RaycastHit2D suelo = Physics2D.Raycast(centro, Vector2.down, 4f, LayerMask.GetMask("Ground"));
            if (suelo.collider == null) return;
            int anchoPx = Mathf.Clamp(Mathf.RoundToInt(radio * 2f * PixelArt.PPU), 16, 120);
            var go = new GameObject("Charco");
            go.transform.position = new Vector3(suelo.point.x, suelo.point.y + PixelArt.Px(1.5f), 0f);
            var c = go.AddComponent<FxCharco>();
            c.duracion = duracion; c.dano = dano;
            c.sr = go.AddComponent<SpriteRenderer>();
            if (fotogramas != null && fotogramas.Length > 0 && fotogramas[0] != null)
            {
                c.fotogramas = fotogramas;
                anchoPx = Mathf.RoundToInt(fotogramas[0].rect.width);
                c.sr.sprite = fotogramas[0];
                go.transform.position = new Vector3(suelo.point.x, suelo.point.y, 0f);
            }
            else c.sr.sprite = Sprite(anchoPx);
            c.sr.sortingOrder = 4;
            c.zona = go.AddComponent<BoxCollider2D>();
            c.zona.isTrigger = true;
            c.zona.size = new Vector2(PixelArt.Px(Mathf.Max(4, anchoPx - 4)), PixelArt.Px(6f));
            c.zona.offset = new Vector2(0f, PixelArt.Px(2f));
        }

        private void Update()
        {
            vida += Time.deltaTime;
            if (fotogramas != null) sr.sprite = fotogramas[(int)(vida * 6f) % fotogramas.Length];
            // Aparece rápido, burbujea y se seca al final.
            float a = vida < 0.15f ? vida / 0.15f : vida > duracion - 0.4f ? Mathf.Clamp01((duracion - vida) / 0.4f) : 1f;
            sr.color = new Color(1f, 1f, 1f, a);
            if (Random.value < Time.deltaTime * 6f)
            {
                Vector2 p = (Vector2)transform.position + new Vector2(Random.Range(-zona.size.x, zona.size.x) * 0.45f, PixelArt.Px(2f));
                CombatFx.Subir(p, Brillo, 1, 0.05f);
            }
            if (vida >= duracion) Destroy(gameObject);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (Time.time < tic) return;
            var salud = other.GetComponentInParent<PlayerHealth>();
            if (salud == null) return;
            tic = Time.time + 0.5f;
            salud.TakeDamage(dano, transform.position);
        }

        private static Sprite Sprite(int w)
        {
            const int h = 7;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float cx = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Elipse aplanada, más gruesa en el centro.
                float nx = (x - cx) / (w * 0.5f);
                float alto = (1f - nx * nx) * (h - 1);
                Color32 col = new Color32(0, 0, 0, 0);
                if (y <= alto)
                {
                    bool borde = y >= alto - 1f || Mathf.Abs(nx) > 0.94f;
                    col = borde ? Borde : y == 0 ? Oscuro : ((x * 7 + y * 3) % 11 == 0 ? Brillo : Medio);
                }
                tex.SetPixel(x, y, col);
            }
            tex.Apply();
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), PixelArt.PPU);
        }
    }
}
