using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Loot;
using Game.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Monta la Zona 2 entera a partir del arte (Sprites/Scenary/Zona2):
    ///   - mapa_salas.json: dónde va cada sala; colisiones.json de cada sala: suelos y paredes (sólidos),
    ///     plataformas de un solo sentido, peligros (pinchos) y marcas (enemigos, cofres, Esencia, jefes, inicio).
    ///   - La escena parte de una copia de la Zona 1 (jugador, HUD, menús, cámara principal) y rehace las salas:
    ///     capas del arte, cámara de Cinemachine por sala limitada a la sala, colisiones y contenido.
    ///   - Enemigos de la Zona 2 (High Concept): variantes de los de la Zona 1 con más vida y daño, teñidas,
    ///     y un ataque nuevo cada una (Mirón de Élite el doble de rápido, Gran Oyente oye más lejos y salta,
    ///     Mago del Caos deja un charco, Centinela Corrupto suelta una onda de choque).
    ///   - Jefes: el Inquisidor Ciego (minijefe, Sala 8, abre la salida al morir) y el Rey Maldito (Sala 9, al morir
    ///     marca la Zona 2 superada y abre el portal al Hub). Sin arte propio todavía: reutilizan los cuerpos del
    ///     Carcelero y del Caballero teñidos, con su vida y daño del documento.
    ///   - Mercader en la Sala 4, Forja en la Sala 7, Sala 6 de alto riesgo (1 Esencia).
    ///   - En el Hub, un portal a la Zona 2 que solo aparece con la Zona 1 superada (ZoneGate).
    /// Volver a ejecutarlo rehace la escena desde cero (copia de nuevo la Zona 1).
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        private const string Zone2Scene = "Assets/Game/Scenes/Zona 2.unity";
        private const string ArteZona2 = "Assets/Game/Sprites/Scenary/Zona2";
        private const string EnemigosZona2 = "Assets/Game/Prefabs/Enemies/Zona2";
        private const string JefesFolder = "Assets/Game/Prefabs/Jefes";
        private const int CristalesCofreZona2 = 40;


        private static readonly Dictionary<string, string> PrefabPorNombre = new Dictionary<string, string>
        {
            { "Mirón de Élite", "Enemy_MironElite" },
            { "Gran Oyente", "Enemy_GranOyente" },
            { "Mago del Caos", "Enemy_MagoCaos" },
            { "Centinela Corrupto", "Enemy_CentinelaCorrupto" },
        };

        // ------------------------------------------------------------------ datos del arte (JSON)

        [Serializable] private class MapaSalas { public int ancho, alto; public SalaMapa[] salas; }
        [Serializable] private class SalaMapa { public string sala; public int x, y, ancho, alto, entrada_y_suelo, salida_y_suelo; }
        [Serializable] private class RectPx { public int x, y, w, h; }
        [Serializable] private class Paso { public string lado; public int y_suelo; public int[] hueco; }
        [Serializable] private class Marca { public string tipo, nombre, nota; public int x, y; }
        [Serializable] private class Colisiones
        {
            public string sala, tipo; public int ancho, alto;
            public RectPx[] solidos, plataformas_una_direccion, peligros;
            public Paso entrada, salida;
            public Marca[] marcas;
        }

        private static float Pz => PixelArt.Px(1f);

        [MenuItem("Blood and Essence/Zona 2/Montar la Zona 2 (escena completa)")]
        public static void MontarZona2()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de montar la Zona 2."); return; }

            var mapa = JsonUtility.FromJson<MapaSalas>(File.ReadAllText($"{ArteZona2}/Zona2_Completa/mapa_salas.json"));
            PrepararSpritesZona2();
            var enemigos = CrearEnemigosZona2();
            var (inquisidor, rey) = CrearJefesZona2();
            var (cartelZona, cartelInquisidor, cartelRey) = CrearCartelesZona2();

            // Escena: copia de la Zona 1 (jugador, HUD, menús, cámara) sin sus salas.
            if (SceneManager.GetSceneByPath(Zone2Scene).isLoaded) EditorSceneManager.CloseScene(SceneManager.GetSceneByPath(Zone2Scene), true);
            AssetDatabase.DeleteAsset(Zone2Scene);
            if (!AssetDatabase.CopyAsset(Zone1Scene, Zone2Scene)) { Debug.LogError("Zona 2: no se pudo copiar la Zona 1."); return; }
            Scene zona = EditorSceneManager.OpenScene(Zone2Scene, OpenSceneMode.Additive);

            GameObject[] raices = zona.GetRootGameObjects();
            GameObject jugador = raices.FirstOrDefault(g => g.GetComponent<_Scripts.Player.PlayerMovement>() != null && g.name.Contains("Main_Character"));
            var controlador = raices.Select(g => g.GetComponent<ControladorCamara>()).FirstOrDefault(c => c != null);
            GameObject sala1Z1 = raices.FirstOrDefault(g => g.name == "Sala1");
            GameObject sala4Z1 = raices.FirstOrDefault(g => g.name == "Sala4");
            GameObject tiendaZ1 = raices.FirstOrDefault(g => g.name.StartsWith("Tienda_Mercader"));
            if (jugador == null || controlador == null || sala1Z1 == null)
            {
                Debug.LogError("Zona 2: la Zona 1 no tiene jugador, ControladorCamara o Sala1.");
                EditorSceneManager.CloseScene(zona, true);
                return;
            }
            // Plantilla de cámara de sala y posición del Mercader respecto a su sala.
            var camPlantilla = Object.Instantiate(sala1Z1.GetComponentsInChildren<Transform>(true)
                .First(t => t.name.StartsWith("CinemachineCamera")).gameObject);
            SceneManager.MoveGameObjectToScene(camPlantilla, zona);
            Vector3 offsetTienda = tiendaZ1 != null && sala4Z1 != null ? tiendaZ1.transform.position - sala4Z1.transform.position : new Vector3(0f, -2.5f, 0f);

            // La espada del suelo (SwordPickup) se queda: se coloca al lado del inicio de la Sala 1.
            GameObject espada = raices.FirstOrDefault(g => g.GetComponent<SwordPickup>() != null);
            Vector2? inicio = null;

            foreach (GameObject g in raices)
            {
                bool borrar = g.name.StartsWith("Sala") || g.name.StartsWith("Arena_") || g.name == "Square"
                    || g.name.StartsWith("CartelZona") || g.name.StartsWith("CartelJefe") || g.name.StartsWith("Tienda_Mercader")
                    || g.GetComponent<BossBase>() != null || g.GetComponent<EnemyHealth>() != null;
                if (borrar) Object.DestroyImmediate(g);
            }

            var tarjetaZona = Instanciar(cartelZona, zona, null).GetComponent<TarjetaTitulo>();
            var tarjetaInq = Instanciar(cartelInquisidor, zona, null).GetComponent<TarjetaTitulo>();
            var tarjetaRey = Instanciar(cartelRey, zona, null).GetComponent<TarjetaTitulo>();

            int cristales = 0, nEnemigos = 0;
            GameObject camSala1 = null;
            BossBase jefeInq = null, jefeRey = null;
            Transform contSala8 = null, contSala9 = null;
            Vector2 origen8 = Vector2.zero, origen9 = Vector2.zero;
            SalaMapa datos8 = null, datos9 = null;

            for (int i = 0; i < mapa.salas.Length; i++)
            {
                SalaMapa sm = mapa.salas[i];
                string nombreSala = $"Sala{i + 1}";
                string carpeta = $"{ArteZona2}/{sm.sala}";
                Colisiones col = File.Exists($"{carpeta}/colisiones.json")
                    ? JsonUtility.FromJson<Colisiones>(File.ReadAllText($"{carpeta}/colisiones.json"))
                    : ColisionesConservada(sm);

                Vector2 origen = new Vector2(sm.x * Pz, -sm.y * Pz);                       // esquina superior izquierda
                Vector2 centro = origen + new Vector2(sm.ancho * 0.5f * Pz, -sm.alto * 0.5f * Pz);
                var sala = new GameObject(nombreSala);
                SceneManager.MoveGameObjectToScene(sala, zona);
                sala.transform.position = centro;

                // Capas del arte.
                BoxCollider2D limites = null;
                foreach (var (capa, orden) in new[] { ("1_fondo", 0), ("4_decoracion", 1), ("2_piso", 2), ("3_peligros", 2), ("5_primer_plano", 3) })
                {
                    Sprite sp = AssetDatabase.LoadAllAssetsAtPath($"{carpeta}/{capa}.png").OfType<Sprite>().FirstOrDefault();
                    if (sp == null) continue;
                    var go = new GameObject(capa);
                    go.transform.SetParent(sala.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sp; sr.sortingOrder = orden;
                    go.transform.position = (Vector3)centro - sp.bounds.center;
                    if (capa == "1_fondo")
                    {
                        limites = go.AddComponent<BoxCollider2D>();
                        limites.isTrigger = true;
                        limites.offset = sp.bounds.center;
                        limites.size = new Vector2(sm.ancho * Pz, sm.alto * Pz);
                    }
                }

                // Cámara de la sala (limitada al fondo) y su activador.
                var cam = Object.Instantiate(camPlantilla, sala.transform);
                cam.name = "CinemachineCamera";
                cam.transform.position = new Vector3(centro.x, centro.y, -10f);
                foreach (var mb in cam.GetComponents<MonoBehaviour>())
                {
                    var so = new SerializedObject(mb);
                    var forma = so.FindProperty("BoundingShape2D");
                    if (forma != null) { forma.objectReferenceValue = limites; so.ApplyModifiedPropertiesWithoutUndo(); }
                }
                cam.SetActive(i == 0);
                if (i == 0) camSala1 = cam;
                if (limites != null)
                {
                    var camara = limites.gameObject.AddComponent<Camara>();
                    Bind(camara, ("targetPlayer", jugador), ("cinemachineVirtualCamera", cam), ("controladorCamara", controlador));
                }

                // Colisiones.
                var solidos = new GameObject("Colisiones") { layer = LayerMask.NameToLayer("Ground") };
                solidos.transform.SetParent(sala.transform, false);
                solidos.transform.position = origen;
                var rb = solidos.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
                solidos.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
                foreach (RectPx r in col.solidos ?? new RectPx[0])
                {
                    var box = solidos.AddComponent<BoxCollider2D>();
                    PonerCaja(box, r);
                    box.compositeOperation = Collider2D.CompositeOperation.Merge;
                }

                if (col.plataformas_una_direccion != null && col.plataformas_una_direccion.Length > 0)
                {
                    var plat = new GameObject("Plataformas");
                    plat.transform.SetParent(sala.transform, false);
                    plat.transform.position = origen;
                    foreach (RectPx r in col.plataformas_una_direccion)
                    {
                        var p = new GameObject("Plataforma") { layer = LayerMask.NameToLayer("Ground") };
                        p.transform.SetParent(plat.transform, false);
                        var box = p.AddComponent<BoxCollider2D>();
                        PonerCaja(box, r);
                        box.usedByEffector = true;
                        var ef = p.AddComponent<PlatformEffector2D>();
                        ef.useOneWay = true; ef.surfaceArc = 160f; ef.useSideFriction = false;
                    }
                }

                var cont = new GameObject(ContenidoJugable).transform;
                cont.SetParent(sala.transform, false);

                foreach (RectPx r in col.peligros ?? new RectPx[0])
                {
                    var go = new GameObject("Pinchos");
                    go.transform.SetParent(cont, false);
                    go.transform.position = origen;
                    var box = go.AddComponent<BoxCollider2D>();
                    PonerCaja(box, r);
                    box.isTrigger = true;
                    go.AddComponent<Pinchos>();
                }

                // Paredes invisibles en los extremos de la zona (entrada de la Sala 1, salida de la Sala 9).
                if (i == 0 && col.entrada != null) Pared(cont, origen, -1, col.entrada.hueco, sm);
                if (i == mapa.salas.Length - 1 && col.salida != null) Pared(cont, origen, 1, col.salida.hueco, sm);

                // Marcas: enemigos, cofres, Esencia, jefes e inicio.
                Vector2 Punto(Marca m) => origen + new Vector2(m.x * Pz, -m.y * Pz + 0.02f);
                foreach (Marca m in col.marcas ?? new Marca[0])
                {
                    switch (m.tipo)
                    {
                        case "enemigo":
                            if (m.nombre == null || !PrefabPorNombre.TryGetValue(m.nombre, out string pref) || !enemigos.TryGetValue(pref, out GameObject ep))
                            { Debug.LogWarning($"Zona 2: enemigo desconocido \"{m.nombre}\" en {nombreSala}."); break; }
                            var e = Instanciar(ep, zona, cont);
                            e.name = pref.Replace("Enemy_", "");
                            e.transform.position = Punto(m);
                            nEnemigos++;
                            break;
                        case "cofre":
                            string cofre = FindPrefab("Cofre");
                            if (cofre == null) break;
                            var c = Instanciar(AssetDatabase.LoadAssetAtPath<GameObject>(cofre), zona, cont);
                            c.transform.position = Punto(m);
                            var chest = c.GetComponent<LootChest>();
                            if (chest != null) { Bind(chest, ("_crystals", CristalesCofreZona2)); cristales += CristalesCofreZona2; }
                            break;
                        case "esencia":
                            var room = cont.gameObject.AddComponent<HighRiskRoom>();
                            var punto = new GameObject("Punto_Recompensa").transform;
                            punto.SetParent(cont, false);
                            punto.position = Punto(m);
                            string es = FindPrefab("Botin_Esencia");
                            Bind(room, ("_essences", 1),
                                ("_essencePrefab", es != null ? AssetDatabase.LoadAssetAtPath<CurrencyPickup>(es) : null),
                                ("_rewardPoint", punto));
                            break;
                        case "respawn":
                            if (i == 0) { jugador.transform.position = Punto(m) + Vector2.up * 0.1f; inicio = Punto(m); }
                            break;
                        case "jefe":
                            bool esRey = m.nombre != null && m.nombre.Contains("Rey");
                            var j = Instanciar(esRey ? rey : inquisidor, zona, cont);
                            j.transform.position = Punto(m);
                            if (esRey) { jefeRey = j.GetComponent<BossBase>(); contSala9 = cont; origen9 = origen; datos9 = sm; }
                            else { jefeInq = j.GetComponent<BossBase>(); contSala8 = cont; origen8 = origen; datos8 = sm; }
                            break;
                    }
                }

                // Mercader (Sala 4) y Forja (Sala 7): salas conservadas de la Zona 1.
                if (sm.sala.Contains("Mercader"))
                {
                    string t = FindPrefab("Tienda_Mercader");
                    if (t != null) Instanciar(AssetDatabase.LoadAssetAtPath<GameObject>(t), zona, cont).transform.position = (Vector3)centro + offsetTienda;
                }
                if (sm.sala.Contains("Forja"))
                {
                    string f = FindPrefab("Tienda_Forja");
                    if (f != null) Instanciar(AssetDatabase.LoadAssetAtPath<GameObject>(f), zona, cont).transform.position =
                        origen + new Vector2(YunqueSala7Px * Pz, -238f * Pz + 0.02f);
                }

                // Cartel de la zona al empezar.
                if (i == 0 && limites != null && tarjetaZona != null)
                {
                    var act = limites.gameObject.AddComponent<ActivadorTarjeta>();
                    Bind(act, ("tarjeta", tarjetaZona), ("targetPlayer", jugador));
                }
            }
            Object.DestroyImmediate(camPlantilla);

            if (espada != null && inicio.HasValue)
            {
                // A unos pasos del jugador, apoyada en el suelo (mismo alto sobre el suelo que en la Zona 1).
                Physics2D.SyncTransforms();
                Vector2 p = inicio.Value + new Vector2(PixelArt.Px(56f), 0f);
                RaycastHit2D suelo = Physics2D.Raycast(p + Vector2.up * 0.3f, Vector2.down, 2f, LayerMask.GetMask("Ground"));
                float y = suelo.collider != null ? suelo.point.y : p.y;
                var cap = espada.GetComponent<CapsuleCollider2D>();
                float medio = cap != null ? cap.size.y * 0.5f - cap.offset.y : 0.45f;
                espada.transform.position = new Vector3(p.x, y + medio + PixelArt.Px(2f), 0f);
            }
            else Debug.LogWarning("Zona 2: no encontré la espada (SwordPickup) de la Zona 1 o el punto de inicio.");
            controlador.currentCamera = camSala1;

            // Arenas de jefe, puerta del Tribunal y salida al Hub.
            if (jefeInq != null) Arena(zona, "Arena_Inquisidor", jefeInq, tarjetaInq, origen8, datos8);
            if (jefeRey != null) Arena(zona, "Arena_ReyMaldito", jefeRey, tarjetaRey, origen9, datos9);
            if (jefeInq != null && contSala8 != null)
            {
                var c8 = JsonUtility.FromJson<Colisiones>(File.ReadAllText($"{ArteZona2}/{datos8.sala}/colisiones.json"));
                var puerta = new GameObject("Puerta_Salida") { layer = LayerMask.NameToLayer("Ground") };
                puerta.transform.SetParent(contSala8, false);
                puerta.transform.position = origen8;
                var box = puerta.AddComponent<BoxCollider2D>();
                PonerCaja(box, new RectPx { x = datos8.ancho - 32, y = c8.salida.hueco[0], w = 32, h = c8.salida.hueco[1] - c8.salida.hueco[0] });
                var pj = puerta.AddComponent<PuertaJefe>();
                Bind(pj, ("jefe", jefeInq));
                Rejas(puerta.transform, box);
            }
            var portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{LevelPrefabsFolder}/Portal_Nivel.prefab");
            if (jefeRey != null && contSala9 != null && portalPrefab != null)
            {
                var salida = new GameObject("Salida_Zona");
                salida.transform.SetParent(contSala9, false);
                var portal = Instanciar(portalPrefab, zona, salida.transform);
                portal.name = "Portal_Hub";
                portal.transform.position = origen9 + new Vector2((datos9.ancho - 70) * Pz, -datos9.salida_y_suelo * Pz);
                Bind(portal.GetComponent<LevelPortal>(), ("_sceneName", "Hub"), ("_startsNewRun", false));
                portal.SetActive(false);
                var exit = salida.AddComponent<ZoneExit>();
                Bind(exit, ("jefe", jefeRey), ("portal", portal), ("zonaId", "zona2"));
            }

            EditorSceneManager.MarkSceneDirty(zona);
            EditorSceneManager.SaveScene(zona);
            EditorSceneManager.CloseScene(zona, true);
            AñadirABuild(Zone2Scene);
            PortalEnHub();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Zona 2] montada: {mapa.salas.Length} salas, {nEnemigos} enemigos, cofres con {cristales} Cristales, " +
                      "Mercader (Sala 4), Forja (Sala 7), Sala 6 de alto riesgo, Inquisidor (Sala 8) y Rey Maldito (Sala 9). " +
                      "Portal en el Hub tras superar la Zona 1.");
        }

        // ------------------------------------------------------------------ salas

        /// <summary>Caja de un rectángulo en píxeles (origen arriba a la izquierda de la sala) en un objeto colocado en esa esquina.</summary>
        private static void PonerCaja(BoxCollider2D box, RectPx r)
        {
            box.size = new Vector2(r.w * Pz, r.h * Pz);
            box.offset = new Vector2((r.x + r.w * 0.5f) * Pz, -(r.y + r.h * 0.5f) * Pz);
        }

        /// <summary>Salas 4 y 7 (Mercader y Forja): sin colisiones.json, suelo a 238 px como en la Zona 1.</summary>
        private static Colisiones ColisionesConservada(SalaMapa sm) => new Colisiones
        {
            sala = sm.sala, ancho = sm.ancho, alto = sm.alto,
            solidos = new[] { new RectPx { x = 0, y = sm.entrada_y_suelo, w = sm.ancho, h = sm.alto - sm.entrada_y_suelo } },
        };

        private static void Pared(Transform cont, Vector2 origen, int lado, int[] hueco, SalaMapa sm)
        {
            var go = new GameObject(lado < 0 ? "Limite_Izquierdo" : "Limite_Derecho") { layer = LayerMask.NameToLayer("Ground") };
            go.transform.SetParent(cont, false);
            go.transform.position = origen;
            int x = lado < 0 ? -16 : sm.ancho;
            PonerCaja(go.AddComponent<BoxCollider2D>(), new RectPx { x = x, y = 0, w = 16, h = sm.alto });
        }

        /// <summary>Arena del jefe: el interior de su sala (menos las paredes de 32 px del arte).</summary>
        private static void Arena(Scene zona, string nombre, BossBase jefe, TarjetaTitulo tarjeta, Vector2 origen, SalaMapa sm)
        {
            var go = new GameObject(nombre);
            SceneManager.MoveGameObjectToScene(go, zona);
            go.transform.position = origen;
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            PonerCaja(box, new RectPx { x = 40, y = 0, w = sm.ancho - 80, h = sm.alto });
            var arena = go.AddComponent<BossArena>();
            Bind(arena, ("jefe", jefe), ("cartel", tarjeta));
        }

        /// <summary>Rejas dibujadas por código para la puerta del Tribunal (barrotes oscuros de pixel art).</summary>
        private static void Rejas(Transform puerta, BoxCollider2D box)
        {
            int w = Mathf.RoundToInt(box.size.x / Pz), h = Mathf.RoundToInt(box.size.y / Pz);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var hierro = new Color32(0x2a, 0x1c, 0x24, 0xff);
            var brillo = new Color32(0x5a, 0x40, 0x4c, 0xff);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool barra = x % 6 < 2, travesano = y % 20 < 2;
                tex.SetPixel(x, y, barra || travesano ? (x % 6 == 0 ? brillo : hierro) : new Color32(0, 0, 0, 0));
            }
            tex.Apply();
            string ruta = $"{EnemigosZona2}/rejas_tribunal.png";
            File.WriteAllBytes(ruta, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(ruta);
            var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            SpriteRule.Apply(imp);
            imp.SaveAndReimport();
            var go = new GameObject("Rejas");
            go.transform.SetParent(puerta, false);
            go.transform.localPosition = box.offset;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ruta);
            sr.sortingOrder = 2;
        }

        private static GameObject Instanciar(GameObject prefab, Scene escena, Transform padre)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, escena);
            if (padre != null) go.transform.SetParent(padre, true);
            return go;
        }

        // ------------------------------------------------------------------ assets

        private static void PrepararSpritesZona2()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArteZona2, "Assets/Game/Sprites/Scenary/UI" }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                if (ruta.Contains("Zona2_Completa")) continue;
                if (!(AssetImporter.GetAtPath(ruta) is TextureImporter imp)) continue;
                bool cambio = SpriteRule.Apply(imp);
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; cambio = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; cambio = true; }
                if (cambio) imp.SaveAndReimport();
            }
        }

        private static void Carpeta2(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            Carpeta2(Path.GetDirectoryName(ruta).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(ruta).Replace('\\', '/'), Path.GetFileName(ruta));
        }

        /// <summary>Variante de un prefab con cambios: se instancia, se ajusta y se guarda como variante.</summary>
        private static GameObject Variante(string basePath, string destino, Action<GameObject> ajustar)
        {
            var baseGo = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            if (baseGo == null) { Debug.LogError($"Zona 2: falta {basePath}"); return null; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(baseGo);
            try
            {
                ajustar(inst);
                inst.name = Path.GetFileNameWithoutExtension(destino);
                return PrefabUtility.SaveAsPrefabAsset(inst, destino);
            }
            finally { Object.DestroyImmediate(inst); }
        }

        private static void Ajustar(Component c, params (string campo, Func<SerializedProperty, object> valor)[] cambios)
        {
            if (c == null) return;
            var so = new SerializedObject(c);
            foreach (var (campo, valor) in cambios)
            {
                var p = so.FindProperty(campo);
                if (p == null) { Debug.LogError($"{c.GetType().Name} no tiene {campo}"); continue; }
                object v = valor(p);
                switch (v)
                {
                    case int n: p.intValue = n; break;
                    case float f: p.floatValue = f; break;
                    case Vector2 v2: p.vector2Value = v2; break;
                    case Object[] arr:
                        p.arraySize = arr.Length;
                        for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                        break;
                    case string s: p.stringValue = s; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ enemigos con su arte

        private const string SpritesEnemigos = "Assets/Game/Sprites/Enemies";
        private const string AnimEnemigosZona2 = "Assets/Game/Animations/Enemies/Zona2";

        /// <summary>Carpeta del arte de cada enemigo de la Zona 1 → la de su versión de la Zona 2 (mismos huesos y poses).</summary>
        private static readonly (string zona1, string zona2)[] ArteEnemigos =
        {
            ("miron", "miron_elite"), ("oyente", "gran_oyente"), ("mago_explosivo", "mago_del_caos"), ("centinela", "centinela_corrupto"),
        };

        /// <summary>
        /// Enemigos de la Zona 2: variantes de los de la Zona 1 con su arte (mismos huesos y animaciones; cambian las
        /// piezas), sus datos del documento y su ataque nuevo. El controlador de animación es una copia del de la Zona 1
        /// con los clips que cambian piezas (el parpadeo del Mago) apuntando al arte nuevo.
        /// </summary>
        private static Dictionary<string, GameObject> CrearEnemigosZona2()
        {
            Carpeta2(EnemigosZona2);
            Carpeta2(AnimEnemigosZona2);
            ImportarArteEnemigos();
            const string E = "Assets/Game/Prefabs/Enemies";
            Object[] framesOnda = Enumerable.Range(1, 3).Select(i => (Object)AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Game/Sprites/VFX/vfx_onda_choque_{i}.png"))
                .Where(o => o != null).ToArray();
            Object[] framesCharco = Enumerable.Range(1, 2).Select(i => (Object)ImportarSprite($"Assets/Game/Sprites/VFX/vfx_charco_caos_{i}.png", new Vector2(0.5f, 0f)))
                .Where(o => o != null).ToArray();

            var r = new Dictionary<string, GameObject>();
            r["Enemy_MironElite"] = Variante($"{E}/Enemy_Miron.prefab", $"{EnemigosZona2}/Enemy_MironElite.prefab", go =>
            {
                ConArte(go, "MironElite");
                Ajustar(go.GetComponent<EnemyHealth>(), ("maxHealth", _ => 35));
                Ajustar(go.GetComponent<EnemyMeleeAttack>(), ("damage", _ => 15),
                    ("windup", p => p.floatValue * 0.5f), ("cooldown", p => p.floatValue * 0.5f), ("duration", p => p.floatValue * 0.5f));
                Ajustar(go.GetComponent<PatrolEnemy>(), ("chaseSpeed", p => p.floatValue * 2f), ("patrolSpeed", p => p.floatValue * 1.3f),
                    ("multiplicadorAnimAlerta", _ => 2f));
                Ajustar(go.GetComponent<EnemyLoot>(), ("_crystals", _ => 10));
            });
            r["Enemy_GranOyente"] = Variante($"{E}/Enemy_Oyente.prefab", $"{EnemigosZona2}/Enemy_GranOyente.prefab", go =>
            {
                var ctrl = ConArte(go, "GranOyente");
                if (ctrl != null) AñadirSaltoGranOyente(ctrl);
                Ajustar(go.GetComponent<EnemyHealth>(), ("maxHealth", _ => 30));
                Ajustar(go.GetComponent<EnemyMeleeAttack>(), ("damage", _ => 15));
                Ajustar(go.GetComponent<HearingEnemy>(), ("suspicionRadius", p => p.floatValue * 1.6f), ("chaseRadius", p => p.floatValue * 1.6f),
                    ("distanciaEmbestida", _ => 3f));
                Ajustar(go.GetComponent<EnemyLoot>(), ("_crystals", _ => 10));
            });
            r["Enemy_MagoCaos"] = Variante($"{E}/Enemy_MagoExplosivo.prefab", $"{EnemigosZona2}/Enemy_MagoCaos.prefab", go =>
            {
                ConArte(go, "MagoCaos");
                Ajustar(go.GetComponent<EnemyHealth>(), ("maxHealth", _ => 25));
                Ajustar(go.GetComponent<ExploderEnemy>(), ("explosionDamage", _ => 25), ("charcoDuracion", _ => 2f), ("charcoDano", _ => 5),
                    ("charcoFotogramas", _ => framesCharco));
                Ajustar(go.GetComponent<EnemyLoot>(), ("_crystals", _ => 20));
            });
            r["Enemy_CentinelaCorrupto"] = Variante($"{E}/Enemy_Centinela.prefab", $"{EnemigosZona2}/Enemy_CentinelaCorrupto.prefab", go =>
            {
                ConArte(go, "CentinelaCorrupto");
                Ajustar(go.GetComponent<EnemyHealth>(), ("maxHealth", _ => 60));
                Ajustar(go.GetComponent<EnemyMeleeAttack>(), ("damage", _ => 20), ("ondaChoque", _ => framesOnda), ("danoOnda", _ => 10),
                    ("escalaOnda", _ => 1f));
                Ajustar(go.GetComponent<EnemyLoot>(), ("_crystals", _ => 25));
            });
            return r;
        }

        /// <summary>Importa las piezas de los enemigos de la Zona 2 con el pivote de su rig (norma de pixel art).</summary>
        private static void ImportarArteEnemigos()
        {
            foreach (var (_, b) in ArteEnemigos)
            {
                string carpeta = $"{SpritesEnemigos}/{b}";
                string json = $"{carpeta}/{b}_rig.json";
                if (!File.Exists(json)) { Debug.LogError($"Zona 2: falta {json}"); continue; }
                var rig = (Dictionary<string, object>)BossRigImporter.ParseJson(File.ReadAllText(json));
                foreach (var kv in (Dictionary<string, object>)rig["piezas"])
                {
                    var pu = (List<object>)((Dictionary<string, object>)kv.Value)["pivote_unity"];
                    ImportarSprite($"{carpeta}/{kv.Key}.png", new Vector2(Convert.ToSingle(pu[0]), Convert.ToSingle(pu[1])));
                }
            }
        }

        private static Sprite ImportarSprite(string ruta, Vector2 pivote)
        {
            if (!(AssetImporter.GetAtPath(ruta) is TextureImporter imp)) { Debug.LogError($"Zona 2: falta {ruta}"); return null; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            var ajustes = new TextureImporterSettings();
            imp.ReadTextureSettings(ajustes);
            ajustes.spriteAlignment = (int)SpriteAlignment.Custom;
            ajustes.spritePivot = pivote;
            ajustes.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(ajustes);
            SpriteRule.Apply(imp);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(ruta);
        }

        /// <summary>Pieza de la Zona 1 → la misma pieza de la Zona 2 (miron_torso → miron_elite_torso). Si no es de un enemigo, igual.</summary>
        private static Sprite PiezaZona2(Sprite s)
        {
            if (s == null) return null;
            string ruta = AssetDatabase.GetAssetPath(s);
            foreach (var (a, b) in ArteEnemigos)
            {
                if (!ruta.StartsWith($"{SpritesEnemigos}/{a}/")) continue;
                string stem = Path.GetFileNameWithoutExtension(ruta);
                if (!stem.StartsWith(a)) return s;
                return AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesEnemigos}/{b}/{b}{stem.Substring(a.Length)}.png") ?? s;
            }
            return s;
        }

        /// <summary>Cambia todas las piezas del enemigo por las de la Zona 2 y le pone su controlador de animación.</summary>
        private static AnimatorController ConArte(GameObject go, string nombre)
        {
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                bool cambio = false;
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || !(it.objectReferenceValue is Sprite sp)) continue;
                    Sprite n = PiezaZona2(sp);
                    if (n != sp) { it.objectReferenceValue = n; cambio = true; }
                }
                if (cambio) so.ApplyModifiedPropertiesWithoutUndo();
                if (c is SpriteRenderer sr) sr.color = Color.white;
            }

            var anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null) return null;
            string origen = AssetDatabase.GetAssetPath(anim.runtimeAnimatorController is AnimatorOverrideController o ? o.runtimeAnimatorController : anim.runtimeAnimatorController);
            string destino = $"{AnimEnemigosZona2}/Enemy_{nombre}.controller";
            AssetDatabase.DeleteAsset(destino);
            if (!AssetDatabase.CopyAsset(origen, destino)) { Debug.LogError($"Zona 2: no se pudo copiar {origen}"); return null; }
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(destino);
            foreach (var capa in ctrl.layers) ClipsConArte(capa.stateMachine, nombre);
            EditorUtility.SetDirty(ctrl);
            anim.runtimeAnimatorController = ctrl;
            return ctrl;
        }

        private static void ClipsConArte(AnimatorStateMachine sm, string nombre)
        {
            foreach (var cs in sm.states)
                if (cs.state.motion is AnimationClip clip) cs.state.motion = ClipConArte(clip, nombre);
            foreach (var sub in sm.stateMachines) ClipsConArte(sub.stateMachine, nombre);
        }

        /// <summary>Si el clip cambia piezas (curvas de sprite), copia con las piezas de la Zona 2; si no, el mismo clip.</summary>
        private static AnimationClip ClipConArte(AnimationClip clip, string nombre)
        {
            var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            bool cambia = bindings.Any(b => AnimationUtility.GetObjectReferenceCurve(clip, b).Any(k => k.value is Sprite sp && PiezaZona2(sp) != sp));
            if (!cambia) return clip;
            var copia = Object.Instantiate(clip);
            copia.name = $"{nombre}_{clip.name}";
            foreach (var b in bindings)
            {
                var claves = AnimationUtility.GetObjectReferenceCurve(copia, b);
                for (int i = 0; i < claves.Length; i++)
                    if (claves[i].value is Sprite sp) claves[i].value = PiezaZona2(sp);
                AnimationUtility.SetObjectReferenceCurve(copia, b, claves);
            }
            string ruta = $"{AnimEnemigosZona2}/{copia.name}.anim";
            AssetDatabase.DeleteAsset(ruta);
            AssetDatabase.CreateAsset(copia, ruta);
            return copia;
        }

        /// <summary>
        /// Animación nueva del Gran Oyente (salto_embestida, de las poses de su rig) en su controlador: estado
        /// "SaltoEmbestida" con el trigger "salto" (lo lanza HearingEnemy al saltar) y vuelta a Alerta al acabar.
        /// Conversión igual que las del Oyente: ángulo local = absoluto − el del padre; la raíz se desplaza dx/dy.
        /// </summary>
        private static void AñadirSaltoGranOyente(AnimatorController ctrl)
        {
            string json = $"{SpritesEnemigos}/gran_oyente/gran_oyente_rig.json";
            var rig = (Dictionary<string, object>)BossRigImporter.ParseJson(File.ReadAllText(json));
            var poses = (Dictionary<string, object>)rig["poses"];
            var anim = (Dictionary<string, object>)((Dictionary<string, object>)rig["animaciones"])["salto_embestida"];
            var secuencia = ((List<object>)anim["secuencia"]).Cast<string>().ToList();
            var fotogramas = ((List<object>)anim["fotogramas_entre_claves_a_24fps"]).Select(f => Convert.ToSingle(f)).ToList();
            var huesos = ((List<object>)rig["huesos"]).Cast<Dictionary<string, object>>().ToList();

            // Referencia: el ataque del Oyente empieza en la pose "alerta" (de ahí la altura de la raíz y las rutas).
            AnimationClip ataque = ctrl.animationClips.FirstOrDefault(c => c.name.EndsWith("Ataque"));
            if (ataque == null) { Debug.LogError("Zona 2: no encuentro el clip de ataque del Oyente."); return; }
            var rutas = AnimationUtility.GetCurveBindings(ataque).Select(b => b.path).Distinct().ToList();
            string Ruta(string hueso) => rutas.FirstOrDefault(r => r == hueso || r.EndsWith("/" + hueso));
            string raiz = (string)huesos.First(h => string.IsNullOrEmpty(h["padre"] as string))["nombre"];
            var yRef = AnimationUtility.GetEditorCurve(ataque, EditorCurveBinding.FloatCurve(Ruta(raiz), typeof(Transform), "m_LocalPosition.y"));
            float V(string pose, string clave) =>
                ((Dictionary<string, object>)poses[pose]).TryGetValue(clave, out object v) ? Convert.ToSingle(v) : 0f;
            float suelo = (yRef != null && yRef.length > 0 ? yRef.keys[0].value : 0.74f) + V("alerta", "dy") * Pz;

            var tiempos = new List<float> { 0f };
            for (int i = 0; i < secuencia.Count; i++) tiempos.Add(tiempos[i] + fotogramas[i] / 24f);
            var poseEn = secuencia.Concat(new[] { secuencia[secuencia.Count - 1] }).ToList(); // la última se mantiene

            var clip = new AnimationClip { name = "GranOyente_SaltoEmbestida", frameRate = 24f };
            AnimationCurve Curva(Func<string, float> valor)
            {
                var c = new AnimationCurve();
                for (int i = 0; i < tiempos.Count; i++) c.AddKey(new Keyframe(tiempos[i], valor(poseEn[i])));
                for (int i = 0; i < c.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear);
                }
                return c;
            }
            void Poner(string ruta, string prop, AnimationCurve c) =>
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(ruta, typeof(Transform), prop), c);

            foreach (var h in huesos)
            {
                string nombre = (string)h["nombre"], padre = h["padre"] as string;
                string ruta = Ruta(nombre);
                if (ruta == null) continue;
                Poner(ruta, "localEulerAnglesRaw.x", Curva(_ => 0f));
                Poner(ruta, "localEulerAnglesRaw.y", Curva(_ => 0f));
                Poner(ruta, "localEulerAnglesRaw.z", Curva(p => V(p, nombre) - (string.IsNullOrEmpty(padre) ? 0f : V(p, padre))));
                if (nombre == raiz)
                {
                    Poner(ruta, "m_LocalPosition.x", Curva(p => V(p, "dx") * Pz));
                    Poner(ruta, "m_LocalPosition.y", Curva(p => suelo - V(p, "dy") * Pz));
                    Poner(ruta, "m_LocalPosition.z", Curva(_ => 0f));
                }
            }
            string rutaClip = $"{AnimEnemigosZona2}/GranOyente_SaltoEmbestida.anim";
            AssetDatabase.DeleteAsset(rutaClip);
            AssetDatabase.CreateAsset(clip, rutaClip);

            if (!ctrl.parameters.Any(p => p.name == "salto")) ctrl.AddParameter("salto", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            var estado = sm.AddState("SaltoEmbestida");
            estado.motion = clip;
            var entrada = sm.AddAnyStateTransition(estado);
            entrada.AddCondition(AnimatorConditionMode.If, 0f, "salto");
            entrada.hasExitTime = false; entrada.duration = 0f; entrada.canTransitionToSelf = false;
            var alerta = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Alerta");
            if (alerta != null)
            {
                var salida = estado.AddTransition(alerta);
                salida.hasExitTime = true; salida.exitTime = 1f; salida.duration = 0f;
            }
            EditorUtility.SetDirty(ctrl);
        }

        // ------------------------------------------------------------------ jefes

        /// <summary>Jefes de la Zona 2 con su arte y su rig (BossRigImporter): Jefe_InquisidorCiego y Jefe_ReyMaldito.</summary>
        private static (GameObject inquisidor, GameObject rey) CrearJefesZona2() => BossRigImporter.ImportZone2();

        /// <summary>Carteles de la Zona 2 y de sus jefes: copias de los de la Zona 1 con su título y subtítulo.</summary>
        private static (GameObject zona, GameObject inquisidor, GameObject rey) CrearCartelesZona2()
        {
            const string UI = "Assets/Game/Sprites/Scenary/UI";
            GameObject Copia(string origen, string destino, string spriteViejo, string spriteNuevo, string texto)
            {
                AssetDatabase.CopyAsset($"{PrefabsFolder}/{origen}.prefab", $"{PrefabsFolder}/{destino}.prefab");
                string ruta = $"{PrefabsFolder}/{destino}.prefab";
                var raiz = PrefabUtility.LoadPrefabContents(ruta);
                try
                {
                    var viejo = AssetDatabase.LoadAllAssetsAtPath($"{UI}/{spriteViejo}.png").OfType<Sprite>().FirstOrDefault();
                    var nuevo = AssetDatabase.LoadAllAssetsAtPath($"{UI}/{spriteNuevo}.png").OfType<Sprite>().FirstOrDefault();
                    foreach (var img in raiz.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                        if (img.sprite == viejo && nuevo != null)
                        {
                            // Tamaño en píxeles del arte (SetNativeSize lo encogería: el sprite va a 80/3 px/u y la UI a 16) y centrado.
                            img.sprite = nuevo;
                            var rt = img.rectTransform;
                            rt.sizeDelta = nuevo.rect.size;
                            rt.anchoredPosition = new Vector2(Mathf.Round((480f - nuevo.rect.width) / 2f), rt.anchoredPosition.y);
                        }
                    foreach (var t in raiz.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.text = texto;
                    raiz.name = destino;
                    PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
                }
                finally { PrefabUtility.UnloadPrefabContents(raiz); }
                return AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            }
            return (Copia("CartelZona1", "CartelZona2", "cartel_zona1_titulo", "cartel_zona2_titulo", "Zona II"),
                Copia("CartelJefe_Carcelero", "CartelJefe_Inquisidor", "cartel_jefe_carcelero", "cartel_jefe_inquisidor_ciego", "Minijefe - Juez del Tribunal"),
                Copia("CartelJefe_Caballero", "CartelJefe_ReyMaldito", "cartel_jefe_caballero_acorazado", "cartel_jefe_rey_maldito", "Jefe final - Señor de la Maldición"));
        }

        private static void AñadirABuild(string ruta)
        {
            var escenas = EditorBuildSettings.scenes.ToList();
            if (escenas.Any(e => e.path == ruta)) return;
            escenas.Add(new EditorBuildSettingsScene(ruta, true));
            EditorBuildSettings.scenes = escenas.ToArray();
        }

        /// <summary>Portal del Hub a la Zona 2, visible solo con la Zona 1 superada.</summary>
        private static void PortalEnHub()
        {
            Scene hub = OpenScene(HubScene, out bool cerrada);
            var raices = hub.GetRootGameObjects();
            foreach (var g in raices.Where(g => g.name == "Salida_Zona2" || g.name == "Acceso_Zona2")) Object.DestroyImmediate(g);
            var z1 = raices.FirstOrDefault(g => g.name == "Salida_Zona1");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{LevelPrefabsFolder}/Portal_Nivel.prefab");
            if (prefab != null)
            {
                var portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hub);
                portal.name = "Salida_Zona2";
                float y = z1 != null ? z1.transform.position.y : -3.86f;
                portal.transform.position = new Vector3(5.6f, y, 0f);
                bool nueva = true;
                if (z1 != null && z1.GetComponent<LevelPortal>() != null)
                    nueva = new SerializedObject(z1.GetComponent<LevelPortal>()).FindProperty("_startsNewRun").boolValue;
                Bind(portal.GetComponent<LevelPortal>(), ("_sceneName", "Zona 2"), ("_startsNewRun", nueva));
                var acceso = new GameObject("Acceso_Zona2");
                SceneManager.MoveGameObjectToScene(acceso, hub);
                var gate = acceso.AddComponent<ZoneGate>();
                Bind(gate, ("zonaRequerida", "zona1"), ("abierto", new Object[] { portal }));
            }
            EditorSceneManager.MarkSceneDirty(hub);
            EditorSceneManager.SaveScene(hub);
            if (cerrada) EditorSceneManager.CloseScene(hub, true);
        }
    }
}
