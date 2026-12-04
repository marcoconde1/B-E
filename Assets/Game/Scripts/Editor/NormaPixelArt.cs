using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Aplica y comprueba la norma de <see cref="PixelArt"/>: un solo tamaño de píxel (80/3 px/u) y todo a escala ×1.
    ///
    /// "Normalizar" recorre los prefabs y las escenas del juego y, en cada jerarquía con sprites:
    ///   - Pone todas las escalas a 1 (conserva el signo de los volteos) y pasa las posiciones, colliders y
    ///     curvas de animación a las nuevas unidades, para que nada se descoloque.
    ///   - Cada jerarquía se ajusta a la norma: el escenario (16 px/u a 0,6) no cambia de tamaño; los personajes
    ///     (100 px/u a 5,187) encogen a ×0,723 para que sus píxeles midan lo mismo que los del escenario.
    ///   - En los personajes también encoge lo que va ligado al cuerpo (alcance y radio de golpe, radio de suelo,
    ///     velocidad natural de las animaciones). Lo que va ligado al nivel (velocidades, salto, visión, oído) no cambia.
    ///   - Por último cambia los sprites del mundo a 80/3 px/u y vuelve a importar los jefes con la norma.
    /// </summary>
    public static class NormaPixelArt
    {
        /// <summary>
        /// Carpetas con sprites del mundo. Fuera de la norma: la UI (lienzo de 480 × 270) y el menú principal, que es
        /// una ilustración a pantalla completa con Pixel Perfect Camera (necesita 16 px/u, un número entero).
        /// </summary>
        public static readonly string[] WorldSpriteFolders =
        {
            "Assets/Game/Sprites/Scenary/Zona1", "Assets/Game/Sprites/Scenary/Zona2",
            "Assets/Game/Sprites/Scenary/Hub_SantuarioResurreccion",
            "Assets/Game/Sprites/Player", "Assets/Game/Sprites/Enemies", "Assets/Game/Sprites/NPC",
            "Assets/Game/Sprites/Jefes", "Assets/Game/Sprites/VFX",
        };

        private static readonly string[] Scenes =
        {
            "Assets/Game/Scenes/Zona 1.unity", "Assets/Game/Scenes/Hub.unity",
        };

        private const string PrefabsRoot = "Assets/Game/Prefabs";
        private const string BossPrefabs = "Assets/Game/Prefabs/Jefes"; // los rehace BossRigImporter
        private const string UiPrefabs = "Assets/Game/Prefabs/UI";

        /// <summary>Campos ligados al tamaño del cuerpo, que encogen con el personaje.</summary>
        private static readonly Dictionary<string, string[]> BodyFields = new Dictionary<string, string[]>
        {
            { "PlayerMovement", new[] { "_groundCheckRadius" } },
            { "EnemyMeleeAttack", new[] { "attackRange", "maxHeightDifference", "hitRadius" } },
            { "ExploderEnemy", new[] { "fuseDistance", "explosionRadius", "animNaturalSpeed" } },
            { "HearingEnemy", new[] { "animNaturalSpeed" } },
            { "PatrolEnemy", new[] { "animNaturalSpeed" } },
            { "SentinelEnemy", new[] { "animNaturalSpeed" } },
        };

        public static bool IsWorldSprite(string path) =>
            WorldSpriteFolders.Any(f => path.StartsWith(f + "/"));

        // ================================================================== normalizar

        [MenuItem("Blood and Essence/Norma pixel art/Normalizar todo a ×1 (un solo tamaño de píxel)")]
        public static void Normalize()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de normalizar.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var log = new List<string>();
            var clipsDone = new HashSet<AnimationClip>();

            // 1. Prefabs (menos los jefes, que se vuelven a importar, y la UI).
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(BossPrefabs + "/") || path.StartsWith(UiPrefabs + "/")) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                float g = NormalizeHierarchy(root.transform, false, clipsDone, out bool changed);
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    log.Add($"{Path.GetFileNameWithoutExtension(path)} (×{g:0.###})");
                }
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2. Escenas.
            foreach (string scenePath in Scenes)
            {
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                bool wasClosed = !scene.isLoaded;
                if (wasClosed) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

                float sceneG = 1f;
                bool sceneChanged = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.transform is RectTransform) continue;
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(root))
                    {
                        sceneChanged |= SetSignScale(root.transform);
                        continue;
                    }
                    float g = NormalizeHierarchy(root.transform, true, clipsDone, out bool changed);
                    if (!Mathf.Approximately(g, 1f)) sceneG = g;
                    sceneChanged |= changed;
                }

                // El menú principal estaba a 16 px/u sin escalar: encoge entero y su cámara con él (se ve igual).
                if (!Mathf.Approximately(sceneG, 1f))
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                        {
                            cam.orthographicSize *= sceneG;
                            Vector3 p = cam.transform.position;
                            cam.transform.position = new Vector3(p.x * sceneG, p.y * sceneG, p.z);
                        }

                if (sceneChanged)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    log.Add($"{scene.name} (×{sceneG:0.###})");
                }
                if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            }

            // 3. Sprites del mundo a 80/3 px/u.
            int sprites = ApplySpriteImportRule();

            // 4. Jefes con la norma.
            BossRigImporter.ImportZone1();

            AssetDatabase.SaveAssets();
            Debug.Log($"Norma pixel art aplicada: {sprites} sprites a {PixelArt.PPU:0.###} px/u, {clipsDone.Count} animaciones " +
                      $"convertidas. Normalizado: {string.Join(", ", log)}.");
        }

        /// <summary>Pone los sprites del mundo a la norma (80/3 px/u, sin filtro, sin compresión).</summary>
        public static int ApplySpriteImportRule()
        {
            int count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", WorldSpriteFolders))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    if (importer.textureType != TextureImporterType.Sprite) continue;
                    if (!SpriteRule.Apply(importer)) continue;
                    importer.SaveAndReimport();
                    count++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return count;
        }

        /// <summary>
        /// Normaliza una jerarquía y devuelve el factor que se le aplicó (1 = no cambia de tamaño).
        /// Las instancias de prefab anidadas no se tocan por dentro (se normaliza su prefab).
        /// </summary>
        private static float NormalizeHierarchy(Transform root, bool inScene, HashSet<AnimationClip> clipsDone, out bool changed)
        {
            changed = false;
            var nodes = new List<Transform>();
            Collect(root, root, nodes);

            // Escala relativa de cada nodo (sin contar el padre de la raíz).
            var rel = new Dictionary<Transform, Vector3>();
            foreach (Transform t in nodes)
            {
                Vector3 parent = t == root || !rel.ContainsKey(t.parent) ? Vector3.one : rel[t.parent];
                rel[t] = Vector3.Scale(parent, t.localScale);
            }

            float g = Factor(nodes, rel);
            bool anyScale = nodes.Any(t => !IsSignScale(t.localScale));
            if (!anyScale && Mathf.Approximately(g, 1f)) return g;
            changed = true;

            // Hueco entre los pies y el collider del personaje, para mantenerlo tras quitar escalas no uniformes.
            Collider2D body = root.GetComponent<Collider2D>();
            bool fixFeet = body != null && !body.isTrigger && !Mathf.Approximately(g, 1f);
            float gapBefore = fixFeet ? SpriteBottom(nodes, root, false) - ColliderBottom(body, root) : 0f;

            // Animaciones (antes de tocar las escalas: se convierten con las de ahora).
            foreach (Transform t in nodes)
            {
                var animator = t.GetComponent<Animator>();
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                    if (clip != null && clipsDone.Add(clip)) ConvertClip(clip, animator.transform, rel, g);
            }

            foreach (Transform t in nodes)
            {
                Vector3 r = Abs(rel[t]);
                Vector3 pr = t == root ? Vector3.one : Abs(rel[t.parent]);

                foreach (Collider2D c in t.GetComponents<Collider2D>()) ConvertCollider(c, r * g);
                foreach (SpriteRenderer sr in t.GetComponents<SpriteRenderer>())
                    if (sr.drawMode != SpriteDrawMode.Simple) sr.size = Vector2.Scale(sr.size, r * g);
                if (!Mathf.Approximately(g, 1f)) ScaleBodyFields(t, g, inScene);

                if (t == root)
                {
                    if (inScene && !Mathf.Approximately(g, 1f))
                        t.localPosition = new Vector3(t.localPosition.x * g, t.localPosition.y * g, t.localPosition.z);
                }
                else
                {
                    Vector3 p = t.localPosition;
                    t.localPosition = new Vector3(p.x * pr.x * g, p.y * pr.y * g, p.z);
                }
            }
            foreach (Transform t in nodes) SetSignScale(t);

            // Las instancias de prefab anidadas: solo su posición y su escala.
            foreach (Transform t in nodes)
                foreach (Transform child in t)
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject) || nodes.Contains(child)) continue;
                    Vector3 pr = Abs(rel[t]);
                    Vector3 p = child.localPosition;
                    child.localPosition = new Vector3(p.x * pr.x * g, p.y * pr.y * g, p.z);
                    SetSignScale(child);
                }

            if (fixFeet)
            {
                float gapAfter = SpriteBottom(nodes, root, true) - ColliderBottom(body, root);
                float delta = gapBefore * g - gapAfter;
                Transform container = root.Cast<Transform>()
                    .OrderByDescending(c => c.GetComponentsInChildren<SpriteRenderer>(true).Length).FirstOrDefault();
                if (container != null && Mathf.Abs(delta) > 0.005f)
                    container.localPosition += new Vector3(0f, delta, 0f);
            }

            return g;
        }

        private static void Collect(Transform t, Transform root, List<Transform> nodes)
        {
            if (t is RectTransform) return;
            if (t != root && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return;
            nodes.Add(t);
            foreach (Transform child in t) Collect(child, root, nodes);
        }

        /// <summary>Factor para que el sprite principal (el más grande) quede con píxeles de la norma.</summary>
        private static float Factor(List<Transform> nodes, Dictionary<Transform, Vector3> rel)
        {
            SpriteRenderer main = null;
            float area = 0f;
            foreach (Transform t in nodes)
                foreach (SpriteRenderer sr in t.GetComponents<SpriteRenderer>())
                {
                    // Solo cuentan los sprites del mundo (el indicador de interactuar es de la UI).
                    if (sr.sprite == null || !IsWorldSprite(AssetDatabase.GetAssetPath(sr.sprite))) continue;
                    float a = sr.sprite.rect.width * sr.sprite.rect.height;
                    if (a > area) { area = a; main = sr; }
                }
            if (main == null) return 1f;

            float pixel = Mathf.Abs(rel[main.transform].y) / main.sprite.pixelsPerUnit;
            float g = PixelArt.Unidad / pixel;
            return Mathf.Abs(g - 1f) < 0.01f ? 1f : g;
        }

        /// <summary>Parte más baja de los sprites, respecto a la raíz y en unidades del mundo.</summary>
        private static float SpriteBottom(List<Transform> nodes, Transform root, bool newPixels)
        {
            float min = float.MaxValue;
            foreach (Transform t in nodes)
                foreach (SpriteRenderer sr in t.GetComponents<SpriteRenderer>())
                {
                    if (sr.sprite == null || !sr.enabled) continue;
                    Sprite s = sr.sprite;
                    float ppu = newPixels && IsWorldSprite(AssetDatabase.GetAssetPath(s)) ? PixelArt.PPU : s.pixelsPerUnit;
                    foreach (float x in new[] { 0f, s.rect.width })
                    foreach (float y in new[] { 0f, s.rect.height })
                    {
                        Vector3 local = new Vector3((x - s.pivot.x) / ppu, (y - s.pivot.y) / ppu, 0f);
                        min = Mathf.Min(min, t.TransformPoint(local).y - root.position.y);
                    }
                }
            return min == float.MaxValue ? 0f : min;
        }

        private static float ColliderBottom(Collider2D c, Transform root)
        {
            float localY = c is BoxCollider2D b ? b.offset.y - b.size.y * 0.5f
                : c is CapsuleCollider2D cap ? cap.offset.y - cap.size.y * 0.5f
                : c is CircleCollider2D circ ? circ.offset.y - circ.radius : c.offset.y;
            return c.transform.TransformPoint(new Vector3(c.offset.x, localY, 0f)).y - root.position.y;
        }

        private static void ConvertCollider(Collider2D c, Vector3 k)
        {
            c.offset = new Vector2(c.offset.x * k.x, c.offset.y * k.y);
            switch (c)
            {
                case BoxCollider2D b: b.size = new Vector2(b.size.x * k.x, b.size.y * k.y); break;
                case CapsuleCollider2D cap: cap.size = new Vector2(cap.size.x * k.x, cap.size.y * k.y); break;
                case CircleCollider2D circ: circ.radius *= Mathf.Max(k.x, k.y); break;
                case PolygonCollider2D poly:
                    for (int p = 0; p < poly.pathCount; p++)
                        poly.SetPath(p, poly.GetPath(p).Select(v => new Vector2(v.x * k.x, v.y * k.y)).ToArray());
                    break;
                case EdgeCollider2D edge:
                    edge.points = edge.points.Select(v => new Vector2(v.x * k.x, v.y * k.y)).ToArray();
                    break;
            }
        }

        private static void ConvertClip(AnimationClip clip, Transform animatorRoot, Dictionary<Transform, Vector3> rel, float g)
        {
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.type != typeof(Transform)) continue;
                Transform t = string.IsNullOrEmpty(b.path) ? animatorRoot : animatorRoot.Find(b.path);
                if (t == null || !rel.ContainsKey(t)) continue;

                int axis = b.propertyName.EndsWith(".x") ? 0 : b.propertyName.EndsWith(".y") ? 1 : 2;
                float factor;
                if (b.propertyName.StartsWith("m_LocalPosition"))
                {
                    if (axis == 2) continue;
                    Vector3 pr = t.parent != null && rel.ContainsKey(t.parent) ? Abs(rel[t.parent]) : Vector3.one;
                    factor = pr[axis] * g;
                }
                else if (b.propertyName.StartsWith("m_LocalScale"))
                {
                    float s = Mathf.Abs(t.localScale[axis]);
                    if (s < 1e-5f) continue;
                    factor = 1f / s;
                }
                else continue;

                if (Mathf.Approximately(factor, 1f)) continue;
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
                Keyframe[] keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value *= factor;
                    keys[i].inTangent *= factor;
                    keys[i].outTangent *= factor;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
            EditorUtility.SetDirty(clip);
        }

        private static void ScaleBodyFields(Transform t, float g, bool onlyOverrides)
        {
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
            {
                if (mb == null || !BodyFields.TryGetValue(mb.GetType().Name, out string[] fields)) continue;
                var so = new SerializedObject(mb);
                foreach (string f in fields)
                {
                    SerializedProperty p = so.FindProperty(f);
                    if (p == null || p.propertyType != SerializedPropertyType.Float) continue;
                    if (onlyOverrides && PrefabUtility.IsPartOfPrefabInstance(mb) && !p.prefabOverride) continue;
                    p.floatValue *= g;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static bool IsSignScale(Vector3 s) =>
            Mathf.Approximately(Mathf.Abs(s.x), 1f) && Mathf.Approximately(Mathf.Abs(s.y), 1f) && Mathf.Approximately(Mathf.Abs(s.z), 1f);

        private static bool SetSignScale(Transform t)
        {
            if (IsSignScale(t.localScale)) return false;
            Vector3 s = t.localScale;
            t.localScale = new Vector3(s.x < 0 ? -1f : 1f, s.y < 0 ? -1f : 1f, s.z < 0 ? -1f : 1f);
            return true;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ================================================================== comprobar

        [MenuItem("Blood and Essence/Norma pixel art/Comprobar norma")]
        public static void Check()
        {
            var problems = new List<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", WorldSpriteFolders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.textureType == TextureImporterType.Sprite &&
                    Mathf.Abs(imp.spritePixelsPerUnit - PixelArt.PPU) > 0.001f)
                    problems.Add($"{path}: {imp.spritePixelsPerUnit:0.###} px/u");
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(UiPrefabs + "/")) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                CheckSprites(prefab.transform, Path.GetFileName(path), problems);
            }

            foreach (string scenePath in Scenes)
            {
                Scene scene = SceneManager.GetSceneByPath(scenePath);
                bool wasClosed = !scene.isLoaded;
                if (wasClosed) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                foreach (GameObject root in scene.GetRootGameObjects())
                    CheckSprites(root.transform, scene.name, problems);
                if (wasClosed) EditorSceneManager.CloseScene(scene, true);
            }

            if (problems.Count == 0) Debug.Log("Norma pixel art: todo correcto (un solo tamaño de píxel y todo a ×1).");
            else Debug.LogWarning($"Norma pixel art: {problems.Count} fuera de la norma:\n" + string.Join("\n", problems.Take(200)));
        }

        private static void CheckSprites(Transform root, string where, List<string> problems)
        {
            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.GetComponentInParent<Canvas>(true) != null) continue;
                for (Transform t = sr.transform; t != null; t = t.parent)
                    if (!IsSignScale(t.localScale))
                    {
                        problems.Add($"{where}: {PathOf(t)} tiene escala {t.localScale}");
                        break;
                    }
            }
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }

    /// <summary>Regla de importación de los sprites del mundo (la usa NormaPixelArt y el importador).</summary>
    public static class SpriteRule
    {
        /// <summary>Ajusta el importador a la norma. Devuelve true si cambió algo.</summary>
        public static bool Apply(TextureImporter importer)
        {
            bool changed = false;
            if (Mathf.Abs(importer.spritePixelsPerUnit - PixelArt.PPU) > 0.0001f)
            {
                importer.spritePixelsPerUnit = PixelArt.PPU;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                changed = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            return changed;
        }
    }
}
