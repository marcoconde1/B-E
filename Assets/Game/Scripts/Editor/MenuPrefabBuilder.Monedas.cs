using Game.Loot;
using Game.Progress;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Menú "Blood and Essence > Monedas > Montar Cristales, Esencias, cofres y HUD".
    ///   - Botin_CristalSangre y Botin_Esencia (objetos que se recogen) y Cofre       → Assets/Game/Prefabs/Botin
    ///   - HudMonedas (contador de Cristales y Esencias)                                → Assets/Game/Prefabs/UI
    ///   - EnemyLoot en los 4 enemigos (Mirón 5, Oyente 5, Mago 10, Centinela 15 Cristales)
    ///   - Botin_Esencia en los jefes (sueltan 3 y 6 Esencias)
    ///   - HudMonedas en Zona 1 y en el Hub (en el Hub solo se ven las Esencias)
    ///   - Mercader: añade la Poción de vida temporal y pone el Aceite de fuego a 30 s (High Concept)
    /// Se puede volver a ejecutar: reemplaza los prefabs y no duplica nada en las escenas.
    /// Si vuelves a importar los jefes (BossRigImporter rehace sus prefabs), ejecútalo otra vez.
    /// Los cofres y las salas de alto riesgo se colocan a mano (ver HighRiskRoom).
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        private const string LootPrefabsFolder = "Assets/Game/Prefabs/Botin";
        /// <summary>Copias de los sprites de UI/Objetos con la norma del mundo (80/3 px/u): el original es de UI (16 px/u).</summary>
        private const string LootSpritesFolder = "Assets/Game/Sprites/Botin";

        /// <summary>Cristales por enemigo (tabla de Enemigos del High Concept). Clave: nombre del prefab.</summary>
        private static readonly (string prefab, int crystals)[] EnemyCrystals =
        {
            ("Enemy_Miron", 5),
            ("Enemy_Oyente", 5),
            ("Enemy_MagoExplosivo", 10),
            ("Enemy_Centinela", 15),
        };

        [MenuItem("Blood and Essence/Monedas/Montar Cristales, Esencias, cofres y HUD")]
        public static void SetupCurrencies()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar las monedas.");
                return;
            }

            ConfigureSprites();
            _uiLayer = LayerMask.NameToLayer("UI");
            _font = BuildPixelFont("fuente_peque", "BE_Peque");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;

            EnsureFolder(LootPrefabsFolder);
            EnsureFolder(LootSpritesFolder);
            EnsureFolder(PrefabsFolder);

            CurrencyPickup crystal = BuildPickup("Botin_CristalSangre", Currency.Cristales, 5,
                new[] { WorldSprite("objeto_cristal_sangre_1"), WorldSprite("objeto_cristal_sangre_2") },
                falls: true, bob: false, requiresAction: true);
            CurrencyPickup essence = BuildPickup("Botin_Esencia", Currency.Esencias, 1,
                new[] { WorldSprite("objeto_esencia_1"), WorldSprite("objeto_esencia_2") },
                falls: false, bob: true, requiresAction: false);
            GameObject chest = BuildChest(crystal);
            GameObject hud = BuildCurrencyHud();

            int enemies = AddEnemyLoot(crystal);
            int bosses = AddBossEssences(essence);
            UpdateMerchantCatalog();

            Scene zone = OpenScene(Zone1Scene, out bool zoneWasClosed);
            AddHud(zone, hud, true);
            EditorSceneManager.SaveScene(zone);
            if (zoneWasClosed) EditorSceneManager.CloseScene(zone, true);

            Scene hub = OpenScene(HubScene, out bool hubWasClosed);
            AddHud(hub, hud, false);
            EditorSceneManager.SaveScene(hub);
            if (hubWasClosed) EditorSceneManager.CloseScene(hub, true);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(chest);
            Debug.Log($"Monedas montadas: Botin_CristalSangre, Botin_Esencia y Cofre en {LootPrefabsFolder}; HudMonedas en Zona 1 y Hub; " +
                      $"Cristales en {enemies} enemigos; Esencias en {bosses} jefes; Mercader actualizado. " +
                      "Coloca los cofres arrastrando el prefab Cofre a las salas.");
        }

        // ================================================================== sprites del mundo

        /// <summary>Copia el sprite de UI/Sprites/Objetos a Sprites/Botin y le aplica la norma pixel art del mundo.</summary>
        private static Sprite WorldSprite(string fileName)
        {
            string target = $"{LootSpritesFolder}/{fileName}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(target) == null)
            {
                Sprite source = LoadSprite(fileName);
                if (source == null) return null;
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), target);
            }

            if (AssetImporter.GetAtPath(target) is TextureImporter importer)
            {
                bool changed = importer.textureType != TextureImporterType.Sprite ||
                               importer.spriteImportMode != SpriteImportMode.Single ||
                               importer.spriteBorder != Vector4.zero;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = Vector4.zero;
                importer.alphaIsTransparency = true;
                if (SpriteRule.Apply(importer) || changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(target);
        }

        // ================================================================== prefabs

        private static CurrencyPickup BuildPickup(string name, Currency currency, int amount, Sprite[] frames,
            bool falls, bool bob, bool requiresAction)
        {
            var root = new GameObject(name);
            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingOrder = 5;

            // Distancia del pivote (centro) al borde de abajo: la mitad de la altura del sprite.
            float halfHeight = frames[0] != null ? frames[0].rect.height * 0.5f / frames[0].pixelsPerUnit : 0.15f;

            // Indicador "E" encima de la pieza, como en las tiendas y los cofres.
            GameObject indicator = requiresAction ? NewIndicator(root.transform, halfHeight + 0.45f) : null;

            CurrencyPickup pickup = root.AddComponent<CurrencyPickup>();
            Bind(pickup,
                ("_currency", (int)currency),
                ("_amount", amount),
                ("_frames", (Object[])frames),
                ("_frameTime", 0.3f),
                ("_bob", bob),
                ("_falls", falls),
                ("_groundOffset", halfHeight),
                ("_magnetRadius", currency == Currency.Esencias ? 2.5f : 1.5f),
                ("_requiresAction", requiresAction),
                ("_actionRadius", 0.9f),
                ("_indicator", indicator));

            GameObject prefab = SavePrefab(root, LootPrefabsFolder, name);
            return prefab != null ? prefab.GetComponent<CurrencyPickup>() : null;
        }

        private static GameObject BuildChest(CurrencyPickup crystal)
        {
            Sprite closed = WorldSprite("objeto_cofre_cerrado");
            Sprite open = WorldSprite("objeto_cofre_abierto");

            var root = new GameObject("Cofre");
            BoxCollider2D area = root.AddComponent<BoxCollider2D>();
            area.isTrigger = true;
            area.size = new Vector2(1.6f, 1.2f);
            area.offset = new Vector2(0f, 0.6f);

            // El sprite tiene el pivote en el centro: se sube media altura para que apoye en el suelo (y = 0).
            var visual = new GameObject("Sprite");
            visual.transform.SetParent(root.transform, false);
            float height = closed != null ? closed.rect.height / closed.pixelsPerUnit : 0.45f;
            visual.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = closed;
            sr.sortingOrder = 2;

            GameObject indicator = NewIndicator(root.transform, height + 0.6f);

            LootChest chest = root.AddComponent<LootChest>();
            Bind(chest,
                ("_crystals", 20),
                ("_crystalsPerPiece", 5),
                ("_crystalPrefab", crystal),
                ("_renderer", sr),
                ("_closed", closed),
                ("_open", open),
                ("_indicator", indicator));

            return SavePrefab(root, LootPrefabsFolder, "Cofre");
        }

        /// <summary>
        /// Contador arriba a la derecha (coordenadas de la maqueta de 480 × 270): un marco oscuro por moneda con su
        /// icono y la cantidad. Primero las Esencias (se ven siempre) y debajo los Cristales (solo durante la run).
        /// </summary>
        private static GameObject BuildCurrencyHud()
        {
            var root = new GameObject("HudMonedas");
            root.layer = _uiLayer;

            Canvas canvas = NewCanvas("CanvasMonedas", root.transform, 5);
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;

            RectTransform screen = NewRect("Pantalla", canvas.transform);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.anchoredPosition = Vector2.zero;
            screen.sizeDelta = new Vector2(480, 270);

            (RectTransform essenceGroup, TMP_Text essences) = CurrencyRow(screen, "Esencias", "hud_icono_esencia", 422, 6);
            (RectTransform crystalGroup, TMP_Text crystals) = CurrencyRow(screen, "Cristales", "hud_icono_cristal", 422, 23);

            CurrencyHud hud = root.AddComponent<CurrencyHud>();
            Bind(hud,
                ("_crystalsGroup", crystalGroup.gameObject),
                ("_crystalsText", crystals),
                ("_essencesGroup", essenceGroup.gameObject),
                ("_essencesText", essences),
                ("_showCrystals", true));

            GameObject prefab = SavePrefab(root, PrefabsFolder, "HudMonedas");
            return prefab;
        }

        private static (RectTransform group, TMP_Text amount) CurrencyRow(RectTransform parent, string name, string icon,
            float x, float y)
        {
            RectTransform group = Box(parent, name, x, y, 52, 15);
            Img(group, "Marco", "hud_marco_9slice_oscuro", 0, 0, 52, 15);
            Img(group, "Icono", icon, 4, 3, 9, 9); // los iconos del HUD miden 9 × 9
            TMP_Text amount = Txt(group, "Cantidad", "0", 16, 5, 32, TextAlignmentOptions.TopRight);
            return (group, amount);
        }

        // ================================================================== enemigos y jefes

        private static int AddEnemyLoot(CurrencyPickup crystal)
        {
            int done = 0;
            foreach ((string prefabName, int crystals) in EnemyCrystals)
            {
                string path = FindPrefab(prefabName);
                if (path == null)
                {
                    Debug.LogWarning($"No se encontró el prefab {prefabName}: no suelta Cristales.");
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<EnemyHealth>() == null)
                    {
                        Debug.LogWarning($"{prefabName} no tiene EnemyHealth: ejecuta antes \"Enemigos/Integrar código de combate\".");
                        continue;
                    }

                    EnemyLoot loot = root.GetComponent<EnemyLoot>() ?? root.AddComponent<EnemyLoot>();
                    Bind(loot, ("_crystals", crystals), ("_crystalsPerPiece", 5), ("_crystalPrefab", crystal));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    done++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return done;
        }

        private static int AddBossEssences(CurrencyPickup essence)
        {
            int done = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BossRigImporter.PrefabsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    BossBase boss = root.GetComponent<BossBase>();
                    if (boss == null) continue;
                    Bind(boss, ("esenciaPrefab", essence));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    done++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return done;
        }

        private static string FindPrefab(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return path;
            }
            return null;
        }

        // ================================================================== escenas y catálogo

        private static void AddHud(Scene scene, GameObject hudPrefab, bool showCrystals)
        {
            if (hudPrefab == null) return;
            AddOnce(scene, hudPrefab, "HudMonedas", Vector3.zero);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "HudMonedas") continue;
                CurrencyHud hud = root.GetComponent<CurrencyHud>();
                if (hud != null) Bind(hud, ("_showCrystals", showCrystals));
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        /// <summary>Ajusta el Mercader al High Concept sin tocar lo que ya se haya editado a mano en el Inspector.</summary>
        private static void UpdateMerchantCatalog()
        {
            MerchantCatalog catalog = EnsureMerchantCatalog();

            if (catalog.Find("pocion_vida_temporal") == null)
            {
                var item = new MerchantItem("pocion_vida_temporal", "Poción de vida temporal", MerchantItemKind.Pocion,
                    "+25 de vida máxima hasta el final de la zona.", 50);
                item.icon = IconFor("pocion_vida_temporal") ?? IconFor("pocion_vida");
                int afterLife = catalog.items.FindIndex(i => i != null && i.id == "pocion_corrupcion");
                catalog.items.Insert(afterLife >= 0 ? afterLife + 1 : 0, item);
            }

            MerchantItem oil = catalog.Find("aceite_fuego");
            if (oil != null && oil.description.Contains("20 s"))
                oil.description = "Tu arma quema durante 30 s: +5 de daño y quemadura de 2 por segundo durante 3 s.";

            EditorUtility.SetDirty(catalog);
        }
    }
}
