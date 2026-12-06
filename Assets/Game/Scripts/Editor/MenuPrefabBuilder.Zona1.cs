using System.Collections.Generic;
using System.Linq;
using Game.Loot;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Deja la Zona 1 jugable de principio a fin (High Concept):
    ///   - Enemigos repartidos por las salas (los 4 tipos de la zona, el Centinela incluido).
    ///   - Cofres con Cristales: con los enemigos, la zona da unos 295 Cristales (el diseño pide 250-350).
    ///   - Sala 6 = sala de alto riesgo (HighRiskRoom): al vencer a todos sus enemigos sale 1 Esencia.
    ///   - Forja de Sangre en el yunque de la Sala 7 (Tienda_Forja + MenuForja).
    ///   - Pinchos de la Sala 5 (capa 3_peligros) que hacen daño.
    ///   - Salida al Hub en la Sala 9: aparece al vencer al Caballero y marca la Zona 1 como superada.
    ///   - Paredes invisibles en los extremos de la zona si no las hay.
    /// Todo lo que pone va dentro de un hijo "Contenido_Jugable" de cada sala: volver a ejecutarlo lo rehace sin duplicar.
    /// Las posiciones se dan en píxeles del arte desde el borde izquierdo de cada sala (norma pixel art).
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        private const string ContenidoJugable = "Contenido_Jugable";

        // Sala → (x del centro en unidades, ancho del arte en píxeles).
        private static readonly Dictionary<string, (float x, int ancho)> SalasZona1 = new Dictionary<string, (float, int)>
        {
            { "Sala1", (0f, 600) }, { "Sala2", (22.5f, 600) }, { "Sala3", (45f, 600) },
            { "Sala4", (63.7f, 400) }, { "Sala5", (82.45f, 600) }, { "Sala6", (104.95f, 600) },
            { "Sala7", (123.7f, 400) }, { "Sala8", (142.45f, 600) }, { "Sala9", (168.7f, 800) },
        };

        // (sala, prefab, x en píxeles del arte, cristales del cofre). Los enemigos ya colocados (Mirón en la Sala 1,
        // Mago en la Sala 3 y Oyente en la Sala 5) se quedan como están.
        private static readonly (string sala, string prefab, float xPx, int cristales)[] PiezasZona1 =
        {
            ("Sala2", "Enemy_Miron", 330f, 0),
            ("Sala2", "Enemy_Oyente", 470f, 0),
            ("Sala2", "Cofre", 565f, 50),

            ("Sala3", "Enemy_Miron", 140f, 0),
            ("Sala3", "Cofre", 545f, 50),

            ("Sala5", "Cofre", 45f, 50),
            ("Sala5", "Enemy_MagoExplosivo", 555f, 0),

            // Sala de alto riesgo.
            ("Sala6", "Enemy_Centinela", 200f, 0),
            ("Sala6", "Enemy_Centinela", 420f, 0),
            ("Sala6", "Enemy_MagoExplosivo", 520f, 0),
            ("Sala6", "Cofre", 565f, 60),
        };

        // Pinchos de Sala5_CriptaEspinas/3_peligros.png: columnas [desde, hasta] en píxeles, de y = 226 a 237.
        private static readonly (int desde, int hasta)[] PinchosSala5 = { (104, 183), (232, 327), (376, 503) };

        private const float YunqueSala7Px = 200f;
        private const float SalidaSala9Px = 760f;

        [MenuItem("Blood and Essence/Zona 1/Hacer jugable (enemigos, cofres, Forja, pinchos y salida)")]
        public static void SetupZone1Playable()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar la Zona 1.");
                return;
            }

            Scene zone = OpenScene(Zone1Scene, out bool wasClosed);
            Physics2D.SyncTransforms();

            var contenedores = new Dictionary<string, Transform>();
            foreach (var sala in SalasZona1.Keys)
            {
                GameObject salaGo = zone.GetRootGameObjects().FirstOrDefault(g => g.name == sala);
                if (salaGo == null) { Debug.LogError($"Zona 1: falta {sala}."); continue; }
                Transform viejo = salaGo.transform.Find(ContenidoJugable);
                if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
                var c = new GameObject(ContenidoJugable).transform;
                c.SetParent(salaGo.transform, false);
                contenedores[sala] = c;
            }
            Physics2D.SyncTransforms();

            // Enemigos y cofres.
            int cristalesCofres = 0;
            foreach (var p in PiezasZona1)
            {
                if (!contenedores.TryGetValue(p.sala, out Transform cont)) continue;
                string path = FindPrefab(p.prefab);
                if (path == null) { Debug.LogError($"Zona 1: no encuentro el prefab {p.prefab}."); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), zone);
                go.transform.SetParent(cont, true);
                go.name = p.prefab.Replace("Enemy_", "");
                float x = XSala(p.sala, p.xPx);
                go.transform.position = new Vector3(x, SueloY(x), 0f);
                if (p.cristales > 0)
                {
                    var chest = go.GetComponent<LootChest>();
                    if (chest != null) { Bind(chest, ("_crystals", p.cristales)); cristalesCofres += p.cristales; }
                }
            }

            // Sala de alto riesgo: los enemigos de la Sala 6 son hijos de su contenedor.
            if (contenedores.TryGetValue("Sala6", out Transform sala6))
            {
                var room = sala6.gameObject.AddComponent<HighRiskRoom>();
                var recompensa = new GameObject("Punto_Recompensa").transform;
                recompensa.SetParent(sala6, false);
                recompensa.position = new Vector3(XSala("Sala6", 300f), SueloY(XSala("Sala6", 300f)) + 1.2f, 0f);
                string esencia = FindPrefab("Botin_Esencia");
                Bind(room, ("_essences", 1),
                    ("_essencePrefab", esencia != null ? AssetDatabase.LoadAssetAtPath<CurrencyPickup>(esencia) : null),
                    ("_rewardPoint", recompensa));
            }

            // Forja de Sangre en el yunque de la Sala 7.
            var menuForja = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/MenuForja.prefab");
            string forjaPath = FindPrefab("Tienda_Forja");
            if (menuForja != null && forjaPath != null && contenedores.TryGetValue("Sala7", out Transform sala7))
            {
                AddOnce(zone, menuForja, "MenuForja", Vector3.zero);
                var forja = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(forjaPath), zone);
                forja.transform.SetParent(sala7, true);
                forja.name = "Tienda_Forja";
                float x = XSala("Sala7", YunqueSala7Px);
                forja.transform.position = new Vector3(x, SueloY(x), 0f);
            }
            else Debug.LogError("Zona 1: falta MenuForja o Tienda_Forja (ejecuta \"Crear menús de UI\").");

            // Pinchos de la Sala 5.
            if (contenedores.TryGetValue("Sala5", out Transform sala5))
            {
                foreach (var (desde, hasta) in PinchosSala5)
                {
                    var go = new GameObject($"Pinchos_{desde}_{hasta}");
                    go.transform.SetParent(sala5, false);
                    float cx = XSala("Sala5", (desde + hasta + 1) * 0.5f);
                    float cy = PixelArt.Px(135f - (226f + 238f) * 0.5f);
                    go.transform.position = new Vector3(cx, cy, 0f);
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    // Un píxel menos por cada lado: rozar la punta del primer pincho no cuenta.
                    box.size = new Vector2(PixelArt.Px(hasta - desde + 1 - 2), PixelArt.Px(238f - 226f));
                    go.AddComponent<Pinchos>();
                }
            }

            // Salida al Hub tras el Caballero.
            var caballero = zone.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CaballeroBoss>(true)).FirstOrDefault();
            string portalPath = $"{LevelPrefabsFolder}/Portal_Nivel.prefab";
            var portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(portalPath);
            if (caballero != null && portalPrefab != null && contenedores.TryGetValue("Sala9", out Transform sala9))
            {
                var salida = new GameObject("Salida_Zona");
                salida.transform.SetParent(sala9, false);
                var portal = (GameObject)PrefabUtility.InstantiatePrefab(portalPrefab, zone);
                portal.transform.SetParent(salida.transform, true);
                portal.name = "Portal_Hub";
                float x = XSala("Sala9", SalidaSala9Px);
                portal.transform.position = new Vector3(x, SueloY(x), 0f);
                Bind(portal.GetComponent<LevelPortal>(), ("_sceneName", "Hub"), ("_startsNewRun", false));
                portal.SetActive(false);
                var exit = salida.AddComponent<ZoneExit>();
                Bind(exit, ("jefe", (BossBase)caballero), ("portal", portal), ("zonaId", "zona1"));
            }
            else Debug.LogError("Zona 1: falta el Caballero o Portal_Nivel para la salida.");

            // Paredes en los extremos de la zona (si el arte no las tiene).
            if (contenedores.TryGetValue("Sala1", out Transform sala1))
                LimiteSiFalta(sala1, XSala("Sala1", 0f), -1);
            if (contenedores.TryGetValue("Sala9", out Transform sala9b))
                LimiteSiFalta(sala9b, XSala("Sala9", SalasZona1["Sala9"].ancho), 1);

            EditorSceneManager.MarkSceneDirty(zone);
            EditorSceneManager.SaveScene(zone);
            if (wasClosed) EditorSceneManager.CloseScene(zone, true);

            int enemigos = PiezasZona1.Count(p => p.prefab.StartsWith("Enemy_"));
            Debug.Log($"[Zona 1] jugable: {enemigos} enemigos nuevos, cofres con {cristalesCofres} Cristales, Sala 6 de alto riesgo, " +
                      "Forja en la Sala 7, pinchos en la Sala 5 y salida al Hub tras el Caballero.");
        }

        /// <summary>x en el mundo de un píxel del arte contado desde el borde izquierdo de la sala.</summary>
        private static float XSala(string sala, float xPx)
        {
            var (x, ancho) = SalasZona1[sala];
            return x + PixelArt.Px(xPx - ancho * 0.5f);
        }

        /// <summary>Altura del suelo principal (capa Ground) en x; si no lo encuentra, el suelo estándar de las salas.</summary>
        private static float SueloY(float x)
        {
            float suelo = PixelArt.Px(135f - 238f);
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, suelo + 0.6f), Vector2.down, 3f, LayerMask.GetMask("Ground"));
            return hit.collider != null ? hit.point.y : suelo;
        }

        /// <summary>Pared invisible en el borde exterior de la zona si a esa altura no hay ningún collider sólido.</summary>
        private static void LimiteSiFalta(Transform parent, float bordeX, int lado)
        {
            float suelo = PixelArt.Px(135f - 238f);
            var hit = Physics2D.Raycast(new Vector2(bordeX - lado * 1.5f, suelo + 1f), Vector2.right * lado, 2.5f, LayerMask.GetMask("Ground"));
            if (hit.collider != null && !hit.collider.isTrigger) return;

            var go = new GameObject(lado < 0 ? "Limite_Izquierdo" : "Limite_Derecho");
            go.layer = LayerMask.NameToLayer("Ground");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(bordeX + lado * 0.5f, 0f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(1f, 14f);
            Debug.Log($"[Zona 1] {go.name}: no había pared en el borde, se añade una invisible.");
        }
    }
}
