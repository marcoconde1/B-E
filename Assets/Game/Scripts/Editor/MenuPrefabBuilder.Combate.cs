using _Scripts.Player;
using Game.Combat;
using Game.Progress;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Menú "Blood and Essence > Combate > Montar vida, corrupción, pociones y habilidades".
    ///   - HudJugador (barras de vida y corrupción, pociones, habilidades, arma y armadura) → Assets/Game/Prefabs/UI
    ///   - En el jugador de Zona 1 (y del Hub si tiene PlayerHealth): PlayerCorruption, PlayerPotions y PlayerAbilities;
    ///     se ocultan los corazones antiguos y se pone HudJugador en la escena.
    ///   - Enemigos con la vida y el daño del High Concept (la vida del jugador pasa a 100).
    /// Se puede volver a ejecutar sin duplicar nada.
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        /// <summary>Vida y daño de los enemigos (tabla de Enemigos comunes del High Concept).</summary>
        private static readonly (string prefab, int health, int damage)[] EnemyCombatValues =
        {
            ("Enemy_Miron", 20, 10),
            ("Enemy_Oyente", 25, 12),
            ("Enemy_MagoExplosivo", 15, 20),
            ("Enemy_Centinela", 40, 15),
        };

        // Colores de reserva si no se encuentra el sprite de relleno (paleta, guía de UI).
        private static readonly Color HealthColor = new Color32(0xc3, 0x24, 0x3a, 0xff);     // sangre3
        private static readonly Color CorruptionColor = new Color32(0xa8, 0x5c, 0xc8, 0xff);
        private static readonly Color TrailColor = new Color32(0xec, 0xe0, 0xcc, 0xff);      // hueso1

        [MenuItem("Blood and Essence/Combate/Montar vida, corrupción, pociones y habilidades")]
        public static void SetupCombat()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar el combate.");
                return;
            }

            ConfigureSprites();
            _uiLayer = LayerMask.NameToLayer("UI");
            _font = BuildPixelFont("fuente_peque", "BE_Peque");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            EnsureFolder(PrefabsFolder);

            GameObject hud = BuildPlayerHud();
            int enemies = ApplyEnemyCombatValues();

            int players = 0;
            foreach (string scenePath in new[] { Zone1Scene, HubScene })
            {
                Scene scene = OpenScene(scenePath, out bool wasClosed);
                int found = SetupPlayers(scene);
                if (found > 0 && hud != null) AddOnce(scene, hud, "HudJugador", Vector3.zero);
                players += found;
                EditorSceneManager.SaveScene(scene);
                if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Combate montado: HudJugador en {PrefabsFolder}; {players} jugador(es) con corrupción, pociones y " +
                      $"habilidades; {enemies} enemigos con la vida y el daño del High Concept. " +
                      "Teclas: X atacar, Q cambiar poción, R tomar poción, Z habilidad I, V habilidad II.");
        }

        // ================================================================== jugador

        private static int SetupPlayers(Scene scene)
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (PlayerHealth health in root.GetComponentsInChildren<PlayerHealth>(true))
                {
                    GameObject player = health.gameObject;
                    if (player.GetComponent<PlayerCorruption>() == null) player.AddComponent<PlayerCorruption>();
                    if (player.GetComponent<PlayerPotions>() == null) player.AddComponent<PlayerPotions>();
                    if (player.GetComponent<PlayerAbilities>() == null) player.AddComponent<PlayerAbilities>();

                    // Vida del High Concept (100 + Vitalidad) y fuera los corazones antiguos.
                    var so = new SerializedObject(health);
                    SerializedProperty useProgress = so.FindProperty("useProgressHealth");
                    if (useProgress != null) useProgress.boolValue = true;
                    SerializedProperty icons = so.FindProperty("healthIcons");
                    if (icons != null)
                    {
                        for (int i = 0; i < icons.arraySize; i++)
                        {
                            Object icon = icons.GetArrayElementAtIndex(i).objectReferenceValue;
                            if (icon is Component c) c.gameObject.SetActive(false);
                        }
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();

                    EditorSceneManager.MarkSceneDirty(scene);
                    count++;
                }
            }
            return count;
        }

        // ================================================================== enemigos

        private static int ApplyEnemyCombatValues()
        {
            int done = 0;
            foreach ((string prefabName, int health, int damage) in EnemyCombatValues)
            {
                string path = FindPrefab(prefabName);
                if (path == null)
                {
                    Debug.LogWarning($"No se encontró el prefab {prefabName}: conserva su vida y daño.");
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    SetIntField<EnemyHealth>(root, "maxHealth", health);
                    SetIntField<EnemyMeleeAttack>(root, "damage", damage);
                    SetIntField<EnemyDamage>(root, "contactDamage", damage);
                    SetIntField<ExploderEnemy>(root, "explosionDamage", damage);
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

        private static void SetIntField<T>(GameObject root, string field, int value) where T : Component
        {
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                var so = new SerializedObject(component);
                SerializedProperty p = so.FindProperty(field);
                if (p == null || p.propertyType != SerializedPropertyType.Integer) continue;
                p.intValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ================================================================== HUD

        /// <summary>
        /// Posiciones en píxeles de la maqueta de 480 × 270 (provisionales hasta tener las maquetas de UI/Referencia):
        /// barras arriba a la izquierda; pociones, habilidades, arma y armadura abajo a la izquierda.
        /// </summary>
        private static GameObject BuildPlayerHud()
        {
            var root = new GameObject("HudJugador");
            root.layer = _uiLayer;

            Canvas canvas = NewCanvas("CanvasJugador", root.transform, 5);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;

            RectTransform screen = NewRect("Pantalla", canvas.transform);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.anchoredPosition = Vector2.zero;
            screen.sizeDelta = new Vector2(480, 270);

            PlayerHud.Bar health = BuildBar(screen, "Vida", "hud_icono_vida", 5, HealthColor, true,
                "hud_barra_relleno_vida", "hud_barra_relleno_sangre", "hud_barra_relleno_rojo", "hud_barra_relleno");
            PlayerHud.Bar corruption = BuildBar(screen, "Corrupcion", "hud_icono_corrupcion", 16, CorruptionColor, false,
                "hud_barra_relleno_corrupcion", "hud_barra_relleno_morado", "hud_barra_relleno_esencia");

            // Estados activos, debajo de las barras.
            GameObject shield = Img(screen, "Escudo", "icono_pocion_escudo", 6, 27, 16, 16).gameObject;
            GameObject oil = Img(screen, "AceiteFuego", "icono_pocion_aceite_fuego", 24, 27, 16, 16).gameObject;
            GameObject drain = Img(screen, "Drenar", "icono_habilidad_drenar", 42, 27, 16, 16).gameObject;
            shield.SetActive(false);
            oil.SetActive(false);
            drain.SetActive(false);

            const float slotY = 242;
            Sprite normal = FindUiSprite("hud_hueco");
            Sprite active = FindUiSprite("hud_hueco_activo");
            Sprite empty = FindUiSprite("hud_hueco_vacio");
            Sprite ability = FindUiSprite("hud_hueco_habilidad") ?? normal;

            Txt(screen, "Teclas_Pociones", "Q CAMBIA  R USA", 6, slotY - 9, 70);
            var potions = new PlayerHud.Slot[3];
            for (int i = 0; i < 3; i++) potions[i] = BuildSlot(screen, $"Pocion{i + 1}", normal, 6 + i * 22, slotY, false, false);

            var abilities = new PlayerHud.Slot[2];
            string[] keys = { "Z", "V" };
            for (int i = 0; i < 2; i++)
            {
                float x = 80 + i * 22;
                Txt(screen, $"Tecla_{keys[i]}", keys[i], x, slotY - 9, 20, TextAlignmentOptions.Top);
                abilities[i] = BuildSlot(screen, $"Habilidad{i + 1}", ability, x, slotY, true, false);
            }

            PlayerHud.Slot weapon = BuildSlot(screen, "Arma", normal, 132, slotY, false, true);
            PlayerHud.Slot armor = BuildSlot(screen, "Armadura", normal, 154, slotY, false, true);

            PlayerHud hud = root.AddComponent<PlayerHud>();
            Bind(hud,
                ("_shieldIcon", shield),
                ("_fireOilIcon", oil),
                ("_drainIcon", drain),
                ("_slotNormal", normal),
                ("_slotActive", active),
                ("_slotEmpty", empty),
                ("_merchantCatalog", EnsureMerchantCatalog()),
                ("_shopCatalog", EnsureCatalog()));

            // Los campos con clases ([Serializable]) se rellenan a mano: Bind solo maneja valores simples.
            var so = new SerializedObject(hud);
            WriteBar(so.FindProperty("_health"), health);
            WriteBar(so.FindProperty("_corruption"), corruption);
            WriteSlots(so.FindProperty("_potions"), potions);
            WriteSlots(so.FindProperty("_abilities"), abilities);
            WriteSlot(so.FindProperty("_weapon"), weapon);
            WriteSlot(so.FindProperty("_armor"), armor);
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, PrefabsFolder, "HudJugador");
        }

        /// <summary>Icono + marco 9-slice (máximo + 4 de ancho, 9 de alto) + relleno de 5 px de alto en (2, 2).</summary>
        private static PlayerHud.Bar BuildBar(RectTransform parent, string name, string icon, float y, Color fallback,
            bool withTrail, params string[] fillNames)
        {
            Img(parent, $"Icono{name}", icon, 6, y, 9, 9);

            var bar = new PlayerHud.Bar();
            Image frame = Img(parent, $"Marco{name}", "hud_barra_marco", 17, y, 104, 9);
            bar.frame = frame.rectTransform;

            if (withTrail)
            {
                Sprite trailSprite = FindUiSprite("hud_barra_relleno_estela");
                bar.trail = SolidImage(parent, $"Estela{name}", trailSprite, 19, y + 2, 100, 5, TrailColor).rectTransform;
            }

            Sprite fillSprite = null;
            foreach (string candidate in fillNames)
            {
                fillSprite = FindUiSprite(candidate);
                if (fillSprite != null) break;
            }
            bar.fill = SolidImage(parent, $"Relleno{name}", fillSprite, 19, y + 2, 100, 5, fallback).rectTransform;
            return bar;
        }

        /// <summary>Hueco de 20 × 20 con el icono de 16 × 16 en (2, 2); opcionalmente recarga o durabilidad.</summary>
        private static PlayerHud.Slot BuildSlot(RectTransform parent, string name, Sprite frameSprite, float x, float y,
            bool cooldown, bool durability)
        {
            RectTransform group = Box(parent, name, x, y, 20, 26);
            var slot = new PlayerHud.Slot
            {
                frame = SolidImage(group, "Hueco", frameSprite, 0, 0, 20, 20, Color.clear),
                icon = SolidImage(group, "Icono", null, 2, 2, 16, 16, Color.white),
            };
            slot.icon.enabled = false;

            if (cooldown)
            {
                Sprite recarga = FindUiSprite("hud_recarga");
                Image shade = SolidImage(group, "Recarga", recarga, 2, 2, 16, 16, Color.black);
                Color c = recarga != null ? Color.white : Color.black;
                c.a = 0.65f;
                shade.color = c;
                shade.type = Image.Type.Filled;
                shade.fillMethod = Image.FillMethod.Vertical;
                shade.fillOrigin = (int)Image.OriginVertical.Top;
                shade.fillAmount = 0f;
                shade.enabled = false;
                slot.cooldown = shade;
            }

            if (durability)
            {
                Img(group, "DurabilidadMarco", "hud_durabilidad_marco", 2, 21, 16, 4);
                Sprite fill = FindUiSprite("hud_durabilidad_relleno");
                slot.durabilityFill = SolidImage(group, "DurabilidadRelleno", fill, 3, 22, 14, 2, TrailColor).rectTransform;
                slot.durabilityWidth = 14f;
            }
            return slot;
        }

        /// <summary>Imagen con sprite; si no hay sprite, un rectángulo del color de reserva.</summary>
        private static Image SolidImage(RectTransform parent, string name, Sprite sprite, float x, float y, float w, float h,
            Color fallback)
        {
            RectTransform rect = Box(parent, name, x, y, w, h);
            Image image = AddImage(rect, sprite);
            if (sprite == null) image.color = fallback;
            return image;
        }

        /// <summary>Busca un sprite de UI por nombre exacto sin avisar si no existe (algunos nombres de la guía cambian).</summary>
        private static Sprite FindUiSprite(string fileName)
        {
            foreach (string guid in AssetDatabase.FindAssets(fileName + " t:Sprite", new[] { UiRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == fileName)
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return null;
        }

        private static void WriteBar(SerializedProperty p, PlayerHud.Bar bar)
        {
            if (p == null) return;
            p.FindPropertyRelative("frame").objectReferenceValue = bar.frame;
            p.FindPropertyRelative("fill").objectReferenceValue = bar.fill;
            p.FindPropertyRelative("trail").objectReferenceValue = bar.trail;
        }

        private static void WriteSlots(SerializedProperty p, PlayerHud.Slot[] slots)
        {
            if (p == null) return;
            p.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++) WriteSlot(p.GetArrayElementAtIndex(i), slots[i]);
        }

        private static void WriteSlot(SerializedProperty p, PlayerHud.Slot slot)
        {
            if (p == null) return;
            p.FindPropertyRelative("frame").objectReferenceValue = slot.frame;
            p.FindPropertyRelative("icon").objectReferenceValue = slot.icon;
            p.FindPropertyRelative("cooldown").objectReferenceValue = slot.cooldown;
            p.FindPropertyRelative("durabilityFill").objectReferenceValue = slot.durabilityFill;
            p.FindPropertyRelative("durabilityWidth").floatValue = slot.durabilityWidth;
        }
    }
}
