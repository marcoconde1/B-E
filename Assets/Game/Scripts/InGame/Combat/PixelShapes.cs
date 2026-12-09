using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Sprites sencillos dibujados por código para los efectos de las habilidades (no hay arte para ellos todavía).
    /// Usan colores de la paleta del juego y el tamaño de píxel del mundo (PixelArt.PPU), sin filtro.
    /// Si el equipo hace arte para los efectos, se puede asignar en PlayerAbilities y estos dejan de usarse.
    /// </summary>
    public static class PixelShapes
    {
        // Contorno #040203 y esencia4 #e0b0f0 son de la paleta (guía de UI); los dos morados intermedios son
        // aproximados: cámbialos por los de BloodAndEssence_paleta.gpl si no coinciden.
        private static readonly Color32 Outline = new Color32(0x04, 0x02, 0x03, 0xff);
        private static readonly Color32 Dark = new Color32(0x6b, 0x2f, 0x86, 0xff);
        private static readonly Color32 Mid = new Color32(0xa8, 0x5c, 0xc8, 0xff);
        private static readonly Color32 Light = new Color32(0xe0, 0xb0, 0xf0, 0xff);

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Cristal horizontal (Disparo de corrupción), 9 × 5 px, mirando a la derecha.</summary>
        public static Sprite Shard => Get("shard", new[]
        {
            "..OOOO...",
            ".ODMMLLO.",
            "ODMMLLLLO",
            ".ODDMMLO.",
            "..OOOO...",
        });

        /// <summary>Cristal vertical que cae (Lluvia de cristales), 5 × 9 px, punta abajo.</summary>
        public static Sprite FallingShard => Get("falling", new[]
        {
            "..O..",
            ".OLO.",
            "OLLMO",
            "OLMMO",
            "OMMDO",
            "OMDDO",
            ".ODO.",
            ".ODO.",
            "..O..",
        });

        /// <summary>Chispa de 2 × 2 px en blanco (se tiñe con SpriteRenderer.color): golpes e impactos.</summary>
        public static Sprite Spark => Get("spark", new[]
        {
            "WW",
            "WW",
        });

        /// <summary>Anillo (Estallido), 33 × 33 px. Se agranda por escala mientras dura el efecto.</summary>
        public static Sprite Ring
        {
            get
            {
                if (Cache.TryGetValue("ring", out Sprite cached) && cached != null) return cached;
                const int size = 33;
                var texture = NewTexture(size, size);
                var center = new Vector2(16f, 16f);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (d >= 14.5f && d < 15.5f) c = Light;
                    else if (d >= 13.5f && d < 14.5f) c = Mid;
                    else if (d >= 12.5f && d < 13.5f) c = Dark;
                    texture.SetPixel(x, y, c);
                }
                texture.Apply();
                return Cache["ring"] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelArt.PPU);
            }
        }

        private static Sprite Get(string key, string[] rows)
        {
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            int h = rows.Length, w = rows[0].Length;
            Texture2D texture = NewTexture(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Las filas van de arriba abajo; la textura, de abajo arriba.
                char ch = rows[h - 1 - y][x];
                Color32 c = ch switch
                {
                    'O' => Outline,
                    'D' => Dark,
                    'M' => Mid,
                    'L' => Light,
                    'W' => new Color32(0xff, 0xff, 0xff, 0xff),
                    _ => new Color32(0, 0, 0, 0),
                };
                texture.SetPixel(x, y, c);
            }
            texture.Apply();
            return Cache[key] = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelArt.PPU);
        }

        private static Texture2D NewTexture(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
    }
}
