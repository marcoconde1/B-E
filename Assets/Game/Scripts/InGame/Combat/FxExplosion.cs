using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Explosión en pixel art dibujada por código (Mago Explosivo): una bola de fuego que crece del blanco al
    /// amarillo y naranja, se rompe en llamas rojas y acaba en humo. Los fotogramas se generan una vez por tamaño
    /// (tamaño de píxel del mundo, PixelArt.PPU, sin filtro) y se reutilizan.
    /// Uso: FxExplosion.Crear(posicion, radioEnUnidades).
    /// </summary>
    public class FxExplosion : MonoBehaviour
    {
        private const int Fotogramas = 8;
        private const float DuracionFotograma = 0.055f;

        // Paleta del fuego (de caliente a frío) y del humo.
        private static readonly Color32 Blanco = new Color32(0xff, 0xf6, 0xd5, 0xff);
        private static readonly Color32 Amarillo = new Color32(0xff, 0xd2, 0x3f, 0xff);
        private static readonly Color32 Naranja = new Color32(0xf0, 0x8a, 0x24, 0xff);
        private static readonly Color32 Rojo = new Color32(0xc8, 0x32, 0x2a, 0xff);
        private static readonly Color32 RojoOscuro = new Color32(0x6e, 0x1a, 0x2a, 0xff);
        private static readonly Color32 Humo = new Color32(0x5b, 0x46, 0x52, 0xff);
        private static readonly Color32 HumoOscuro = new Color32(0x3a, 0x2a, 0x34, 0xff);
        private static readonly Color32 Nada = new Color32(0, 0, 0, 0);

        private static readonly Dictionary<int, Sprite[]> Cache = new Dictionary<int, Sprite[]>();

        private SpriteRenderer sr;
        private Sprite[] frames;
        private float t;

        /// <summary>Crea la explosión en "punto" con el radio de su daño (unidades del mundo).</summary>
        public static void Crear(Vector2 punto, float radio)
        {
            int radioPx = Mathf.Clamp(Mathf.RoundToInt(radio * PixelArt.PPU), 8, 96);
            var go = new GameObject("Explosion");
            go.transform.position = new Vector3(punto.x, punto.y, 0f);
            var fx = go.AddComponent<FxExplosion>();
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.sr.sortingOrder = 30;
            fx.frames = Generar(radioPx);
            fx.sr.sprite = fx.frames[0];

            // Destello, metralla de chispas y humo que sube.
            CombatFx.Chispas(punto, Blanco, 10, radio * 5f, null, 360f, 0.35f);
            CombatFx.Chispas(punto, Naranja, 14, radio * 3.5f, Vector2.up, 220f, 0.5f);
            CombatFx.Subir(punto + Vector2.up * radio * 0.3f, Humo, 10, radio * 1.2f);
        }

        private void Update()
        {
            t += Time.deltaTime;
            int i = Mathf.FloorToInt(t / DuracionFotograma);
            if (i >= frames.Length) { Destroy(gameObject); return; }
            sr.sprite = frames[i];
        }

        // ------------------------------------------------------------------ generación de fotogramas

        /// <summary>Fotogramas para un radio en píxeles (vista previa del editor).</summary>
        public static Sprite[] FotogramasDe(int radioPx) => Generar(radioPx);

        private static Sprite[] Generar(int r)
        {
            if (Cache.TryGetValue(r, out var hechos) && hechos[0] != null) return hechos;
            int tam = r * 2 + 3;
            var lista = new Sprite[Fotogramas];
            for (int f = 0; f < Fotogramas; f++)
            {
                float k = f / (float)(Fotogramas - 1);             // 0 → 1 a lo largo de la explosión
                float radioF = r * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(k * 2.2f)); // crece rápido y se queda
                float quemado = Mathf.Clamp01((k - 0.25f) / 0.75f);   // cuánto se ha consumido el fuego
                float huecos = Mathf.Lerp(-0.1f, 0.75f, quemado * quemado); // agujeros que se abren al final

                var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                float c = tam / 2f - 0.5f;
                for (int y = 0; y < tam; y++)
                for (int x = 0; x < tam; x++)
                {
                    float dx = x - c, dy = y - c;
                    // El humo sube un poco en los últimos fotogramas.
                    dy -= quemado * r * 0.25f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / radioF;
                    float n = Ruido(x, y, 5f) * 0.65f + Ruido(x + 31, y + 17, 2.5f) * 0.35f;
                    float borde = d + (n - 0.5f) * 0.45f;
                    Color32 col = Nada;
                    if (borde <= 1f && n >= huecos)
                    {
                        // Calor: alto en el centro y al principio; baja hacia el borde y con el tiempo.
                        float calor = (1f - borde) * 1.4f + (n - 0.5f) * 0.4f - quemado * 1.1f + (1f - k) * 0.35f;
                        if (calor > 0.95f) col = Blanco;
                        else if (calor > 0.7f) col = Amarillo;
                        else if (calor > 0.42f) col = Naranja;
                        else if (calor > 0.18f) col = Rojo;
                        else if (calor > -0.05f) col = RojoOscuro;
                        else if (calor > -0.35f) col = Humo;
                        else col = HumoOscuro;
                    }
                    tex.SetPixel(x, y, col);
                }
                tex.Apply();
                lista[f] = Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), PixelArt.PPU);
            }
            return Cache[r] = lista;
        }

        /// <summary>Ruido de valor suave (0..1) con celdas de "escala" píxeles, siempre igual para la misma posición.</summary>
        private static float Ruido(float x, float y, float escala)
        {
            float fx = x / escala, fy = y / escala;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = Hash(x0, y0), b = Hash(x0 + 1, y0), c = Hash(x0, y0 + 1), d = Hash(x0 + 1, y0 + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
    }
}
