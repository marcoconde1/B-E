using System.Collections.Generic;
using Game.Audio;
using Game.Combat;
using Game.Progress;
using UnityEngine;

namespace _Scripts.Player
{
    /// <summary>
    /// Lo que se ve del equipo del jugador (no hay arte propio para ello: se dibuja por código con la paleta del juego).
    ///
    /// - Armaduras: cada una cambia la paleta del jugador (los grises del metal y los rojos de la tela), con los colores
    ///   de su icono. Rota (0 hits) se ve apagada y desgastada; al romperse salta en pedazos.
    /// - Poción de escudo: una burbuja que brilla alrededor del jugador mientras dura; estalla al parar un golpe.
    /// - Aceite de fuego: el arma echa brasas mientras dura.
    ///
    /// PlayerHealth lo añade solo al jugador: no hay que montarlo en las escenas.
    /// </summary>
    public class EfectosEquipo : MonoBehaviour
    {
        // ------------------------------------------------------------------ paletas

        // Rampa del metal (de oscuro a claro) y de la tela roja del arte del jugador.
        private static readonly Color32[] Metal =
            { C(46, 42, 48), C(75, 66, 72), C(138, 127, 120), C(200, 184, 166), C(236, 224, 204) };
        private static readonly Color32[] Tela = { C(125, 16, 34), C(163, 24, 45), C(195, 36, 58), C(226, 65, 79) };

        private struct Paleta
        {
            public Color32[] metal, tela; // null = se queda como está
        }

        private static readonly Dictionary<string, Paleta> Paletas = new Dictionary<string, Paleta>
        {
            { "armadura_sangre", new Paleta() },
            {
                "cota_hueso", new Paleta
                {
                    metal = new[] { C(75, 66, 72), C(138, 127, 120), C(200, 184, 166), C(236, 224, 204), C(243, 227, 211) },
                    tela = new[] { C(58, 30, 20), C(92, 42, 23), C(138, 68, 32), C(138, 90, 42) },
                }
            },
            {
                "manto_penitente", new Paleta
                {
                    metal = new[] { C(29, 13, 19), C(42, 17, 25), C(69, 27, 40), C(106, 40, 54), C(163, 24, 45) },
                    tela = new[] { C(42, 17, 25), C(69, 27, 40), C(106, 40, 54), C(163, 24, 45) },
                }
            },
            {
                "coraza_caido", new Paleta
                {
                    metal = new[] { C(29, 13, 19), C(46, 42, 48), C(75, 66, 72), C(138, 127, 120), C(200, 184, 166) },
                    tela = new[] { C(138, 90, 42), C(196, 140, 60), C(236, 190, 90), C(255, 210, 122) }, // ribetes dorados
                }
            },
            {
                "vestidura_corrupta", new Paleta
                {
                    metal = new[] { C(42, 26, 74), C(74, 37, 96), C(122, 58, 154), C(176, 106, 208), C(224, 176, 240) },
                    tela = new[] { C(42, 26, 74), C(74, 37, 96), C(122, 58, 154), C(176, 106, 208) },
                }
            },
        };

        // Colores de los efectos (iconos de las pociones).
        private static readonly Color EscudoClaro = C(243, 227, 211);
        private static readonly Color EscudoMedio = C(200, 184, 166);
        private static readonly Color[] Fuego = { C(255, 210, 122), C(255, 154, 60), C(226, 65, 79), C(138, 68, 32) };
        private static readonly Color Contorno = C(4, 2, 3);

        // ------------------------------------------------------------------ estado

        private PlayerHealth _salud;
        private Collider2D _cuerpo;
        private SpriteRenderer[] _partes = new SpriteRenderer[0];
        private readonly Dictionary<SpriteRenderer, Sprite> _originales = new Dictionary<SpriteRenderer, Sprite>();

        private SpriteRenderer _burbuja;
        private Sprite[] _burbujaFrames;
        private float _tBurbuja;
        private bool _teniaEscudo;

        private bool _teniaFuego;
        private float _siguienteBrasa;
        private int _hitsArmadura;

        private void Awake()
        {
            _salud = GetComponent<PlayerHealth>();
            _cuerpo = GetComponent<Collider2D>();
            _hitsArmadura = RunState.ArmorHits;
        }

        private void Start()
        {
            // Partes del cuerpo: los sprites del rig del jugador (jugador_*), no las armas ni los efectos.
            var lista = new List<SpriteRenderer>();
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sprite != null && sr.sprite.texture != null && sr.sprite.texture.name.StartsWith("jugador_"))
                    lista.Add(sr);
            _partes = lista.ToArray();
            CrearBurbuja();
        }

        private void Update()
        {
            Escudo();
            AceiteDeFuego();
            RoturaDeArmadura();
        }

        // La paleta se aplica después del Animator, por si alguna animación cambia el sprite de una parte.
        private void LateUpdate() => AplicarPaleta();

        // ------------------------------------------------------------------ armadura

        private void AplicarPaleta()
        {
            bool rota = RunState.ArmorHits <= 0;
            string clave = (Paletas.ContainsKey(RunState.ArmorId) ? RunState.ArmorId : "armadura_sangre") + (rota ? "_rota" : "");

            foreach (SpriteRenderer sr in _partes)
            {
                if (sr == null || sr.sprite == null) continue;
                // El sprite original de la parte (si ahora lleva uno recoloreado, el suyo de antes).
                Sprite actual = sr.sprite;
                Sprite original = OriginalDe(actual);
                Sprite quiero = clave == "armadura_sangre" ? original : Recolorear(original, clave);
                if (actual != quiero) sr.sprite = quiero;
            }
        }

        private void RoturaDeArmadura()
        {
            int hits = RunState.ArmorHits;
            if (_hitsArmadura > 0 && hits <= 0) Romper();
            _hitsArmadura = hits;
        }

        private void Romper()
        {
            Vector2 centro = Centro();
            Paleta p = Paletas.TryGetValue(RunState.ArmorId, out Paleta pp) ? pp : default;
            Color32[] metal = p.metal ?? Metal;
            // Pedazos que saltan y caen, del color de la armadura.
            CombatFx.Chispas(centro, metal[2], 10, 4.5f, Vector2.up, 200f, 0.6f);
            CombatFx.Chispas(centro, metal[3], 8, 3.5f, Vector2.up, 240f, 0.5f);
            CombatFx.Chispas(centro, Contorno, 6, 3f, Vector2.up, 200f, 0.45f);
            Sonido.Efecto(Sonido.Sfx.ArmaduraRota);
        }

        // ------------------------------------------------------------------ escudo

        private void CrearBurbuja()
        {
            Bounds b = Cuerpo();
            // Holgada: deja espacio alrededor del cuerpo y del arma.
            int ancho = Mathf.RoundToInt(b.size.x * PixelArt.PPU) + 30;
            int alto = Mathf.RoundToInt(b.size.y * PixelArt.PPU) + 22;
            _burbujaFrames = new[] { Burbuja(ancho, alto, 0), Burbuja(ancho, alto, 1) };

            var go = new GameObject("Escudo");
            go.transform.SetParent(transform, false);
            _burbuja = go.AddComponent<SpriteRenderer>();
            _burbuja.sprite = _burbujaFrames[0];
            _burbuja.sortingOrder = 20;
            go.SetActive(false);
        }

        private void Escudo()
        {
            bool tiene = _salud != null && _salud.HasShield;
            if (tiene && !_teniaEscudo)
                CombatFx.Subir(Centro() + Vector2.down * PixelArt.Px(12), EscudoClaro, 12, PixelArt.Px(10));
            if (!tiene && _teniaEscudo)
            {
                // Paró un golpe: la burbuja estalla.
                CombatFx.Chispas(Centro(), EscudoClaro, 14, 4f);
                CombatFx.Chispas(Centro(), EscudoMedio, 8, 2.5f);
                Sonido.Efecto(Sonido.Sfx.Bloqueo);
            }
            _teniaEscudo = tiene;

            if (_burbuja == null) return;
            _burbuja.gameObject.SetActive(tiene);
            if (!tiene) return;

            _tBurbuja += Time.deltaTime;
            _burbuja.sprite = _burbujaFrames[(int)(_tBurbuja / 0.15f) % 2];
            // Late despacio (alfa) y se queda centrado en el cuerpo.
            _burbuja.color = new Color(1f, 1f, 1f, 0.6f + 0.35f * (0.5f + 0.5f * Mathf.Sin(_tBurbuja * 4f)));
            // Centro del cuerpo en la rejilla de píxeles (sin temblar entre píxeles).
            Vector3 c = Cuerpo().center;
            _burbuja.transform.position = new Vector3(Mathf.Round(c.x * PixelArt.PPU) / PixelArt.PPU,
                Mathf.Round(c.y * PixelArt.PPU) / PixelArt.PPU, transform.position.z);
        }

        /// <summary>Óvalo de píxeles: borde claro tramado y un brillo arriba a la izquierda. "fase" mueve la trama.</summary>
        private static Sprite Burbuja(int w, int h, int fase)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float rx = (w - 1) / 2f, ry = (h - 1) / 2f;
            Color32 claro = EscudoClaro, medio = EscudoMedio, vacio = new Color32(0, 0, 0, 0);
            Color32 relleno = new Color32(243, 227, 211, 18);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x - rx) / rx, dy = (y - ry) / ry;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float borde = 1f / Mathf.Min(rx, ry);
                Color32 c = vacio;
                if (d <= 1f && d > 1f - borde * 1.2f)
                    c = ((x + y) / 3 + fase) % 4 == 0 ? medio : claro;                          // contorno que brilla
                else if (d <= 1f - borde * 1.2f && d > 1f - borde * 2.2f && (x + y + fase) % 4 == 0)
                    c = new Color32(243, 227, 211, 110);                                        // trama suave
                else if (d <= 1f - borde * 1.2f) c = relleno;
                // Brillo arriba a la izquierda.
                if (d < 0.8f && d > 0.62f && dx < -0.2f && dy > 0.25f && ((x + fase) % 2 == 0)) c = claro;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PixelArt.PPU);
        }

        // ------------------------------------------------------------------ aceite de fuego

        private void AceiteDeFuego()
        {
            bool activo = PlayerPotions.FireOilActive;
            if (activo && !_teniaFuego)
            {
                CombatFx.Subir(Centro() + Vector2.down * PixelArt.Px(12), Fuego[1], 14, PixelArt.Px(10));
                CombatFx.Subir(Centro() + Vector2.down * PixelArt.Px(12), Fuego[0], 8, PixelArt.Px(8));
            }
            _teniaFuego = activo;
            if (!activo || Time.time < _siguienteBrasa) return;

            // En los últimos 5 s echa menos brasas: se está apagando.
            float ritmo = PlayerPotions.FireOilTimeLeft < 5f ? 0.14f : 0.05f;
            _siguienteBrasa = Time.time + ritmo;

            foreach (SwordHitbox arma in GetComponentsInChildren<SwordHitbox>())
            {
                SpriteRenderer sr = arma.GetComponentInChildren<SpriteRenderer>();
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                Bounds b = sr.bounds;
                Vector2 punto = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
                Brasa(punto);
            }
        }

        private static void Brasa(Vector2 punto)
        {
            var go = new GameObject("Brasa");
            // En la rejilla de píxeles, como el resto del arte.
            go.transform.position = new Vector3(Mathf.Round(punto.x * PixelArt.PPU) / PixelArt.PPU,
                Mathf.Round(punto.y * PixelArt.PPU) / PixelArt.PPU, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelShapes.Spark;
            sr.color = Fuego[Random.Range(0, 3)];
            sr.sortingOrder = 25;
            go.transform.localScale = Vector3.one * (Random.value < 0.6f ? 0.5f : 1f);
            go.AddComponent<FxDesvanecer>().Iniciar(Random.Range(0.25f, 0.45f),
                new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.8f, 1.6f)), -1f);
        }

        // ------------------------------------------------------------------ utilidades

        /// <summary>Caja de las partes del cuerpo (cabeza incluida), sin armas ni efectos.</summary>
        private Bounds Cuerpo()
        {
            bool hay = false;
            Bounds b = default;
            foreach (SpriteRenderer sr in _partes)
            {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                if (!hay) { b = sr.bounds; hay = true; }
                else b.Encapsulate(sr.bounds);
            }
            if (hay) return b;
            return _cuerpo != null ? _cuerpo.bounds : new Bounds(transform.position, new Vector3(PixelArt.Px(20), PixelArt.Px(40)));
        }

        private Vector2 Centro() => _cuerpo != null ? (Vector2)_cuerpo.bounds.center : (Vector2)transform.position;

        private static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        // Sprites recoloreados: (sprite original, clave de paleta) -> sprite. Y al revés, para saber el original.
        private static readonly Dictionary<(Sprite, string), Sprite> Recoloreados = new Dictionary<(Sprite, string), Sprite>();
        private static readonly Dictionary<Sprite, Sprite> OriginalDeRecoloreado = new Dictionary<Sprite, Sprite>();

        private static Sprite OriginalDe(Sprite s) => s != null && OriginalDeRecoloreado.TryGetValue(s, out Sprite o) ? o : s;

        private static Sprite Recolorear(Sprite original, string clave)
        {
            if (original == null) return null;
            if (Recoloreados.TryGetValue((original, clave), out Sprite hecho) && hecho != null) return hecho;

            bool rota = clave.EndsWith("_rota");
            string id = rota ? clave.Substring(0, clave.Length - 5) : clave;
            Paleta p = Paletas.TryGetValue(id, out Paleta pp) ? pp : default;

            Rect r = original.textureRect;
            Color32[] px = Leer(original.texture, r);
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                if (c.a == 0) continue;
                c = Cambiar(c, Metal, p.metal);
                c = Cambiar(c, Tela, p.tela);
                if (rota && !Igual(c, Contorno)) c = Desgastado(c);
                px[i] = c;
            }

            var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = original.texture.name + "_" + clave };
            tex.SetPixels32(px);
            tex.Apply();
            Vector2 pivote = new Vector2(original.pivot.x / original.rect.width, original.pivot.y / original.rect.height);
            Sprite nuevo = Sprite.Create(tex, new Rect(0, 0, r.width, r.height), pivote, original.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            nuevo.name = original.name + "_" + clave;
            Recoloreados[(original, clave)] = nuevo;
            OriginalDeRecoloreado[nuevo] = original;
            return nuevo;
        }

        private static Color32 Cambiar(Color32 c, Color32[] de, Color32[] a)
        {
            if (a == null) return c;
            for (int i = 0; i < de.Length; i++)
                if (Igual(c, de[i])) return new Color32(a[i].r, a[i].g, a[i].b, c.a);
            return c;
        }

        // Rota: apagada (menos color) y más oscura.
        private static Color32 Desgastado(Color32 c)
        {
            float gris = (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f);
            byte M(byte v) => (byte)Mathf.Clamp(Mathf.Lerp(v, gris, 0.6f) * 0.7f, 0, 255);
            return new Color32(M(c.r), M(c.g), M(c.b), c.a);
        }

        // Tolerancia pequeña: al leer la textura por la GPU un canal puede variar en 1.
        private static bool Igual(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) <= 3 && Mathf.Abs(a.g - b.g) <= 3 && Mathf.Abs(a.b - b.b) <= 3;

        /// <summary>Píxeles de un trozo de textura aunque no sea legible (se copia por la GPU).</summary>
        private static Color32[] Leer(Texture2D tex, Rect r)
        {
            int x = (int)r.x, y = (int)r.y, w = (int)r.width, h = (int)r.height;
            if (tex.isReadable)
            {
                Color[] c = tex.GetPixels(x, y, w, h);
                var res = new Color32[c.Length];
                for (int i = 0; i < c.Length; i++) res[i] = c[i];
                return res;
            }
            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previa = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copia = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copia.ReadPixels(new Rect(x, y, w, h), 0, 0);
            copia.Apply();
            RenderTexture.active = previa;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copia.GetPixels32();
            Destroy(copia);
            return px;
        }
    }
}
