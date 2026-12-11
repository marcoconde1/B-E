using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sprites de pixel art dibujados por código para los ataques de los jefes de la Zona 2 que no tienen arte:
/// el aviso en el suelo de la lluvia de cristales. También la paleta de la corrupción para chispas y tintes.
/// Todos a la norma (PixelArt.PPU, filtro Point). Se crean una vez y se reutilizan.
/// </summary>
public static class ArteJefes
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // Paleta de la corrupción.
    public static readonly Color32 MoradoOscuro = new Color32(0x2b, 0x0f, 0x33, 0xff);
    public static readonly Color32 Morado = new Color32(0x6e, 0x2a, 0x8c, 0xff);
    public static readonly Color32 Magenta = new Color32(0xb8, 0x3c, 0xc8, 0xff);
    public static readonly Color32 Brillo = new Color32(0xf0, 0xb4, 0xff, 0xff);
    public static readonly Color32 Blanco = new Color32(0xff, 0xf4, 0xff, 0xff);
    private static readonly Color32 Nada = new Color32(0, 0, 0, 0);

    private static Sprite Crear(string clave, int w, int h, Vector2 pivote, System.Func<int, int, Color32> pixel)
    {
        if (cache.TryGetValue(clave, out Sprite s) && s != null) return s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            tex.SetPixel(x, y, pixel(x, y));
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, w, h), pivote, PixelArt.PPU);
        s.name = clave;
        cache[clave] = s;
        return s;
    }

    /// <summary>Aviso en el suelo donde va a caer un cristal (15 × 3 px).</summary>
    public static Sprite Aviso() => Crear("aviso", 15, 3, new Vector2(0.5f, 0f), (x, y) =>
    {
        int borde = Mathf.Min(x, 14 - x);
        if (y == 2 && borde < 3) return Nada;
        if (y == 1 && borde < 1) return Nada;
        return y == 0 ? Magenta : Brillo;
    });
}
