using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Rehace DemoScene como escena de prueba de enemigos: el arte de la Sala 1 de la Zona 1 (a ×1, norma pixel art),
    /// su suelo con los dos escalones, paredes en los extremos, el jugador, un enemigo de cada tipo (prefabs actuales),
    /// la cámara siguiendo al jugador (Cinemachine, como en la Zona 1) y el HUD de vida.
    /// Sobrescribe DemoScene.unity (se conserva su GUID).
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        private const string DemoScene = "Assets/Game/Scenes/DemoScene.unity";
        private const string DemoArte = "Assets/Game/Sprites/Scenary/Zona1/Sala1_PuertasCiudadela";
        private const int DemoAncho = 600;   // px del arte de la sala
        private const int DemoAlto = 270;

        // (prefab, x en píxeles del arte desde el borde izquierdo)
        private static readonly (string prefab, float xPx)[] DemoPiezas =
        {
            ("Main_Character", 60f),
            ("Enemy_Miron", 170f),
            ("Enemy_MagoExplosivo", 352f),
            ("Enemy_Oyente", 480f),
            ("Enemy_Centinela", 555f),
        };

        [MenuItem("Blood and Essence/Demo/Rehacer DemoScene (prueba de enemigos)")]
        public static void RehacerDemoScene()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de rehacer la DemoScene."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Arte de la sala.
            var sala = new GameObject("Sala_Demo").transform;
            string[] capas = { "1_fondo", "2_piso", "4_decoracion" };
            int[] orden = { -20, -10, -15 };   // decoración detrás del piso
            for (int i = 0; i < capas.Length; i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DemoArte}/{capas[i]}.png");
                if (sprite == null) { Debug.LogError($"DemoScene: falta {DemoArte}/{capas[i]}.png"); continue; }
                var sr = new GameObject(capas[i]).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(sala, false);
                sr.sprite = sprite;
                sr.sortingOrder = orden[i];
            }

            // Suelo: colliders generados del arte de 2_piso con la herramienta del equipo
            // (Tools > Colliders de Piso) y paredes invisibles en los bordes.
            SueloYParedesDemo(sala);

            // Jugador y enemigos.
            GameObject jugador = null;
            foreach (var (prefab, xPx) in DemoPiezas)
            {
                string path = FindPrefab(prefab);
                if (path == null) { Debug.LogError($"DemoScene: no encuentro el prefab {prefab}."); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                go.name = prefab.Replace("Enemy_", "");
                go.transform.position = new Vector3(PixelArt.Px(xPx - DemoAncho * 0.5f), PixelArt.Px(135f - 238f), 0f);
                if (prefab == "Main_Character") jugador = go;
            }

            // Espada equipada desde el principio (en la Zona 1 se recoge con SwordPickup): la espada visible,
            // su SwordHitbox contra la capa Enemy (como en la Zona 1) y PlayerAttack con hasSword.
            if (jugador != null) EquiparEspadaDemo(jugador);

            ArmasEnSuelo(scene);

            // Cámara: Brain en la Main Camera + CinemachineCamera siguiendo al jugador, limitada a la sala.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 4.8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.04f, 0.06f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            var limites = new GameObject("Limites_Camara") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            var poly = limites.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            float w = PixelArt.Px(DemoAncho) * 0.5f, h = PixelArt.Px(DemoAlto) * 0.5f;
            poly.points = new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) };

            var vcamGo = new GameObject("Camara_Jugador");
            vcamGo.transform.position = new Vector3(0f, 0f, -10f);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.OrthographicSize = 4.8f;
            vcam.Lens = lens;
            if (jugador != null) vcam.Follow = jugador.transform;
            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            var confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = poly;

            // HUD de vida.
            string hud = FindPrefab("HudJugador");
            if (hud != null) PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(hud), scene);

            EditorSceneManager.SaveScene(scene, DemoScene);
            Debug.Log("[Demo] DemoScene rehecha: Sala 1, jugador y Mirón, Mago, Oyente y Centinela.");
        }

        /// <summary>Arregla la DemoScene abierta sin rehacerla: colliders del piso en la capa Ground y paredes.</summary>
        [MenuItem("Blood and Essence/Demo/Arreglar suelo y paredes de la DemoScene")]
        public static void ArreglarSueloDemoAbierta()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de arreglar la DemoScene."); return; }
            Scene scene = OpenScene(DemoScene, out bool wasClosed);
            Transform sala = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.transform.Find("2_piso") != null) { sala = root.transform; break; }
            if (sala == null) { Debug.LogError("DemoScene: no encuentro la sala con 2_piso."); return; }
            SueloYParedesDemo(sala);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("[Demo] suelo de la DemoScene en la capa Ground y paredes en los bordes.");
        }

        private static void SueloYParedesDemo(Transform sala)
        {
            int ground = LayerMask.NameToLayer("Ground");
            var piso = sala.Find("2_piso");
            if (piso == null) { Debug.LogError("DemoScene: falta 2_piso."); return; }
            // Mis cajas antiguas (si quedan) sobran: el suelo lo genera la herramienta del arte.
            var viejo = sala.Find("Colisiones_Piso");
            if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
            GeneradorCollidersPixel.GenerarPara(piso.GetComponent<SpriteRenderer>());
            var generado = piso.Find("Colisiones_Piso");
            if (generado != null) generado.gameObject.layer = ground;

            var paredesViejas = sala.Find("Paredes");
            if (paredesViejas != null) Object.DestroyImmediate(paredesViejas.gameObject);
            var paredes = new GameObject("Paredes") { layer = ground }.transform;
            paredes.SetParent(sala, false);
            CajaDemo(paredes, "Pared_Izquierda", -20, 0, 0, DemoAlto);
            CajaDemo(paredes, "Pared_Derecha", DemoAncho, DemoAncho + 20, 0, DemoAlto);
        }

        /// <summary>Equipa la espada (y vida, ataque...) al jugador de la DemoScene abierta, sin rehacerla.</summary>
        [MenuItem("Blood and Essence/Demo/Equipar espada al jugador de la DemoScene")]
        public static void EquiparEspadaEnDemoAbierta()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de equipar la espada."); return; }
            Scene scene = OpenScene(DemoScene, out bool wasClosed);
            GameObject jugador = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponent<_Scripts.Player.PlayerMovement>() != null) { jugador = root; break; }
            if (jugador == null) { Debug.LogError("DemoScene: no hay jugador (PlayerMovement)."); return; }
            EquiparEspadaDemo(jugador);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("[Demo] espada equipada al jugador de la DemoScene (vida, ataque, corrupción, pociones y habilidades).");
        }

        private static void EquiparEspadaDemo(GameObject jugador)
        {
            Transform espada = null;
            foreach (var t in jugador.GetComponentsInChildren<Transform>(true))
                if (t.name == "Sword") { espada = t; break; }
            if (espada == null) { Debug.LogError("DemoScene: el jugador no tiene el hijo Sword."); return; }

            espada.gameObject.SetActive(true);
            var hitbox = espada.GetComponent<SwordHitbox>();
            if (hitbox == null) hitbox = espada.gameObject.AddComponent<SwordHitbox>();
            var soHit = new SerializedObject(hitbox);
            soHit.FindProperty("enemyLayer").intValue = LayerMask.GetMask("Enemy");
            soHit.ApplyModifiedPropertiesWithoutUndo();

            // Los mismos componentes que la Zona 1 añade al jugador en la escena (el prefab no los trae):
            // vida (para que los enemigos le hagan daño), ataque, corrupción, pociones y habilidades.
            Asegurar<_Scripts.Player.PlayerHealth>(jugador);
            Asegurar<Game.Combat.PlayerCorruption>(jugador);
            Asegurar<Game.Combat.PlayerPotions>(jugador);
            Asegurar<Game.Combat.PlayerAbilities>(jugador);
            var ataque = Asegurar<_Scripts.Player.PlayerAttack>(jugador);
            var soAtk = new SerializedObject(ataque);
            soAtk.FindProperty("hasSword").boolValue = true;
            soAtk.FindProperty("swordHitbox").objectReferenceValue = hitbox;
            soAtk.FindProperty("animator").objectReferenceValue = jugador.GetComponent<Animator>();
            soAtk.FindProperty("heavyCooldown").floatValue = 0.9f;   // valores de la Zona 1
            soAtk.FindProperty("heavyKnockback").floatValue = 9f;
            soAtk.ApplyModifiedPropertiesWithoutUndo();

            // Catálogo de armas (inventario de 2 huecos, recoger con E y cambiar con F).
            ArmasInventario.AsignarCatalogo(ataque, ArmasInventario.CrearCatalogo());
        }

        // Armas en el suelo para probar el inventario (x en píxeles del arte, antes del primer enemigo).
        private static readonly (_Scripts.Player.Attack.WeaponType tipo, string sprite, float xPx)[] DemoArmas =
        {
            (_Scripts.Player.Attack.WeaponType.TwinDaggers, "dagas_gemelas", 85f),
            (_Scripts.Player.Attack.WeaponType.Axe, "hacha_del_verdugo", 105f),
            (_Scripts.Player.Attack.WeaponType.Spear, "lanza_de_hueso", 125f),
            (_Scripts.Player.Attack.WeaponType.Scythe, "guadana_maldita", 145f),
        };

        /// <summary>Pone (o rehace) las armas del suelo en la DemoScene abierta, sin tocar lo demás.</summary>
        [MenuItem("Blood and Essence/Demo/Poner armas en el suelo de la DemoScene")]
        public static void PonerArmasEnDemoAbierta()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Sal de Play Mode antes de poner las armas."); return; }
            Scene scene = OpenScene(DemoScene, out bool wasClosed);
            ArmasEnSuelo(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("[Demo] armas en el suelo: dagas, hacha, lanza y guadaña (recoger con E, cambiar con F).");
        }

        private static void ArmasEnSuelo(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Armas_Suelo") Object.DestroyImmediate(root);

            var padre = new GameObject("Armas_Suelo");
            SceneManager.MoveGameObjectToScene(padre, scene);
            int ground = LayerMask.GetMask("Ground");
            foreach (var (tipo, spriteName, xPx) in DemoArmas)
            {
                Sprite sprite = null;
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath($"Assets/Game/Sprites/Player/Weapons/arma_{spriteName}.png"))
                    if (a is Sprite s) { sprite = s; break; }
                if (sprite == null) { Debug.LogError($"DemoScene: falta el sprite arma_{spriteName}."); continue; }

                // Apoyada en el suelo: rayo hacia abajo desde lo alto de la sala hasta los colliders del piso.
                float x = PixelArt.Px(xPx - DemoAncho * 0.5f);
                Physics2D.SyncTransforms();
                RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, PixelArt.Px(DemoAlto * 0.5f)), Vector2.down, PixelArt.Px(DemoAlto), ground);
                float suelo = hit.collider != null ? hit.point.y : PixelArt.Px(135f - 238f);

                var go = new GameObject($"Arma_{tipo}");
                go.transform.SetParent(padre.transform, false);
                go.transform.position = new Vector3(x, suelo + sprite.bounds.extents.y - sprite.bounds.center.y + PixelArt.Px(2f), 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 5;
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(Mathf.Max(sprite.bounds.size.x, PixelArt.Px(16f)), Mathf.Max(sprite.bounds.size.y, PixelArt.Px(24f)));
                col.offset = sprite.bounds.center;
                var pickup = go.AddComponent<WeaponPickup>();
                var so = new SerializedObject(pickup);
                so.FindProperty("weaponToEquip").enumValueIndex = (int)tipo;
                so.FindProperty("pickupSpriteRenderer").objectReferenceValue = sr;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static T Asegurar<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>Caja de colisión entre dos columnas y dos filas de píxeles del arte (y hacia abajo, como en la imagen).</summary>
        private static void CajaDemo(Transform parent, string nombre, int x0, int x1, int y0, int y1)
        {
            var go = new GameObject(nombre) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(PixelArt.Px((x0 + x1) * 0.5f - DemoAncho * 0.5f),
                                                     PixelArt.Px(135f - (y0 + y1) * 0.5f), 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(PixelArt.Px(x1 - x0), PixelArt.Px(y1 - y0));
        }
    }
}
