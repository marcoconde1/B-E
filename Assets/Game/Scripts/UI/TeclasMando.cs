using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Teclas dibujadas para el mando: la misma tecla de la UI (hud_tecla: borde oscuro, cara clara, sombra abajo)
    /// del ancho que haga falta, con el nombre del botón en letras de 3 × 5 píxeles (A, B, LB, RT, flechas...).
    /// También pone <see cref="TeclaSegunMando"/> en las teclas de los menús ("Tecla" + "Letra").
    /// </summary>
    public static class TeclasMando
    {
        private static readonly Color32 Borde = new Color32(4, 2, 3, 255);
        private static readonly Color32 Brillo = new Color32(243, 227, 211, 255);
        private static readonly Color32 Cara = new Color32(236, 224, 204, 255);
        private static readonly Color32 Sombra = new Color32(138, 127, 120, 255);
        private const int Alto = 10;

        private static readonly Dictionary<char, string[]> Letras = new Dictionary<char, string[]>
        {
            { 'A', new[] { ".#.", "#.#", "###", "#.#", "#.#" } },
            { 'B', new[] { "##.", "#.#", "##.", "#.#", "##." } },
            { 'X', new[] { "#.#", "#.#", ".#.", "#.#", "#.#" } },
            { 'Y', new[] { "#.#", "#.#", ".#.", ".#.", ".#." } },
            { 'L', new[] { "#..", "#..", "#..", "#..", "###" } },
            { 'R', new[] { "##.", "#.#", "##.", "#.#", "#.#" } },
            { 'T', new[] { "###", ".#.", ".#.", ".#.", ".#." } },
            { 'S', new[] { "###", "#..", "###", "..#", "###" } },
            { 'E', new[] { "###", "#..", "##.", "#..", "###" } },
            { '3', new[] { "###", "..#", ".##", "..#", "###" } },
            { '^', new[] { ".#.", "###", "###", ".#.", ".#." } },
            { 'v', new[] { ".#.", ".#.", "###", "###", ".#." } },
            { '<', new[] { "..#", ".##", "###", ".##", "..#" } },
            { '>', new[] { "#..", "##.", "###", "##.", "#.." } },
        };

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Ancho en píxeles de la tecla con este texto (como mínimo el de hud_tecla, 9).</summary>
        public static int Ancho(string texto)
        {
            int n = string.IsNullOrEmpty(texto) ? 0 : texto.Length;
            return Mathf.Max(9, n * 4 - 1 + 6);
        }

        /// <summary>La tecla con el texto dibujado, a <paramref name="ppu"/> píxeles por unidad y centrada.</summary>
        public static Sprite Sprite(string texto, float ppu = 16f)
        {
            texto = texto ?? "";
            string clave = texto + "|" + ppu;
            if (Cache.TryGetValue(clave, out Sprite s) && s != null) return s;

            int w = Ancho(texto);
            var px = new Color32[w * Alto];
            // Filas de arriba (0) a abajo (9); la textura va de abajo arriba.
            void P(int x, int y, Color32 c) => px[(Alto - 1 - y) * w + x] = c;
            for (int y = 0; y < Alto; y++)
                for (int x = 0; x < w; x++)
                {
                    bool esquina = (y == 0 || y == Alto - 1) && (x == 0 || x == w - 1);
                    if (esquina) { P(x, y, new Color32(0, 0, 0, 0)); continue; }
                    Color32 c;
                    if (y == 0 || y == Alto - 1 || x == 0 || x == w - 1) c = Borde;
                    else if (y == 8) c = (x == 1 || x == w - 2) ? Borde : Sombra;
                    else if (y == 7) c = Sombra;
                    else if (y == 1 && x == 1) c = Brillo;
                    else c = Cara;
                    P(x, y, c);
                }

            int ancho = texto.Length * 4 - 1;
            int x0 = (w - ancho) / 2;
            for (int i = 0; i < texto.Length; i++)
            {
                if (!Letras.TryGetValue(texto[i], out string[] g)) continue;
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 3; x++)
                        if (g[y][x] == '#') P(x0 + i * 4 + x, 1 + y, Borde);
            }

            var tex = new Texture2D(w, Alto, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "TeclaMando_" + texto,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, w, Alto), new Vector2(0.5f, 0.5f), ppu, 0,
                                          SpriteMeshType.FullRect);
            s.name = tex.name;
            Cache[clave] = s;
            return s;
        }

        /// <summary>El botón del mando que hace lo mismo que esta tecla de los menús (ver UiCommon).</summary>
        public static string BotonDeMenu(string tecla)
        {
            switch ((tecla ?? "").Trim().ToUpperInvariant())
            {
                case "E": case "ENTER": return "A";
                case "Q": case "ESC": return "B";
                case "A": return "LB";
                case "D": return "RB";
                case "R": case "C": case "N": return "Y";
                case "X": return "X";
            }
            return tecla;
        }

        // ------------------------------------------------------------------ teclas de los menús

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Iniciar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Controles.DispositivoCambiado += Buscar;
        }

        private static void AlCargar(Scene _, LoadSceneMode __) => Buscar();

        /// <summary>Pone TeclaSegunMando en las teclas de los menús que aún no lo tienen.</summary>
        public static void Buscar()
        {
            foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Letra") || t.transform.parent == null) continue;
                string tecla = "Tecla" + t.name.Substring("Letra".Length); // Letra → Tecla, Letra_A → Tecla_A
                Transform padre = t.transform.parent;
                Transform cara = padre.Find(tecla);
                if (cara == null || cara.GetComponent<UnityEngine.UI.Image>() == null) continue;
                GameObject dueno = t.name == "Letra" ? padre.gameObject : t.gameObject;
                if (dueno.GetComponent<TeclaSegunMando>() != null) continue;
                var c = dueno.AddComponent<TeclaSegunMando>();
                c.Preparar(t, cara.GetComponent<UnityEngine.UI.Image>(), aIzquierda: t.name != "Letra");
            }
        }
    }
}
