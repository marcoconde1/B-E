using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Importa los rigs v6 de los jefes (formato del Caballero Acorazado: piezas, huesos, orden_dibujo y
    /// animaciones con claves horneadas a 12 por segundo y ángulos absolutos) y crea:
    ///   - los sprites configurados según la norma de PixelArt (80/3 px/u, escala ×1, sin filtro, pivote del JSON),
    ///   - un clip por animación y un Animator con un estado por animación (mismo nombre),
    ///   - el prefab del jefe en Assets/Game/Prefabs/Jefes, con su IA (CarceleroBoss / CaballeroBoss).
    /// Se puede volver a ejecutar: reemplaza clips y prefabs.
    /// </summary>
    public static class BossRigImporter
    {
        private const string SpritesRoot = "Assets/Game/Sprites/Jefes/Zona1";
        private const string VfxFolder = "Assets/Game/Sprites/VFX";
        private const string AnimRoot = "Assets/Game/Animations/Jefes";
        public const string PrefabsFolder = "Assets/Game/Prefabs/Jefes";

        /// <summary>Norma pixel art: todo a escala ×1 y con el tamaño de píxel de PixelArt.</summary>
        public const float Scale = 1f;
        private const float Ppu = PixelArt.PPU;
        private const int EnemyLayer = 6;
        private const int PlayerLayer = 3;
        private static readonly Color Tint = new Color32(0x9e, 0x9e, 0x9e, 0xff);

        private class BossConfig
        {
            public string prefab, shortName, folder, json;
            public Type ai;
            public float footWidth;
            public (string field, object value)[] data;
        }

        [MenuItem("Blood and Essence/Jefes/Importar jefes de la Zona 1 (Carcelero y Caballero)")]
        public static void ImportZone1()
        {
            Sprite[] wave = ConfigureVfx();

            Import(new BossConfig
            {
                prefab = "Jefe_Carcelero", shortName = "Carcelero",
                folder = $"{SpritesRoot}/minijefe_carcelero", json = "carcelero_rig.json",
                ai = typeof(CarceleroBoss), footWidth = 1.1f,
                data = new (string, object)[]
                {
                    ("nombre", "El Carcelero"), ("vidaMaxima", 250f), ("dano", 15f), ("esencias", 3),
                    ("ondaChoque", wave),
                },
            }, (go, visual) =>
            {
                var ai = go.GetComponent<CarceleroBoss>();
                Transform hand = Find(visual, "antebrazo_d/mano");
                Bind(ai, ("mano", hand),
                    ("eslabon", LoadSprite($"{SpritesRoot}/minijefe_carcelero/carcelero_cadena_eslabon.png")),
                    ("grillete", LoadSprite($"{SpritesRoot}/minijefe_carcelero/carcelero_cadena_grillete.png")));
            });

            Import(new BossConfig
            {
                prefab = "Jefe_CaballeroAcorazado", shortName = "CaballeroAcorazado",
                folder = $"{SpritesRoot}/jefe_caballero_acorazado", json = "jefe_caballero_acorazado_rig.json",
                ai = typeof(CaballeroBoss), footWidth = 1.4f,
                data = new (string, object)[]
                {
                    ("nombre", "Caballero Acorazado"), ("vidaMaxima", 300f), ("dano", 20f), ("esencias", 6),
                    ("ondaChoque", wave),
                },
            }, null);

            AssetDatabase.SaveAssets();
            Debug.Log($"Jefes de la Zona 1 importados en {PrefabsFolder} (Jefe_Carcelero y Jefe_CaballeroAcorazado).");
        }

        private const string SpritesZona2 = "Assets/Game/Sprites/Jefes/Zona2";

        /// <summary>
        /// Jefes de la Zona 2 con su propio rig (mismo formato): El Inquisidor Ciego (mandoble; barrido y salto con
        /// onda) y El Rey Maldito (combo de espada; en fase 2, disparo de corrupción y lluvia de cristales).
        /// </summary>
        [MenuItem("Blood and Essence/Jefes/Importar jefes de la Zona 2 (Inquisidor y Rey)")]
        public static void ImportZone2Menu()
        {
            var (inq, rey) = ImportZone2();
            Debug.Log($"Jefes de la Zona 2 importados: {(inq != null ? inq.name : "falta el Inquisidor")}, {(rey != null ? rey.name : "falta el Rey")}.");
        }

        public static (GameObject inquisidor, GameObject rey) ImportZone2()
        {
            Sprite[] wave = ConfigureVfx();

            GameObject inq = Import(new BossConfig
            {
                prefab = "Jefe_InquisidorCiego", shortName = "InquisidorCiego",
                folder = $"{SpritesZona2}/minijefe_inquisidor_ciego", json = "inquisidor_rig.json",
                ai = typeof(InquisidorBoss), footWidth = 1.1f,
                data = new (string, object)[]
                {
                    ("nombre", "El Inquisidor Ciego"), ("vidaMaxima", 350f), ("dano", 20f), ("esencias", 3),
                    ("ondaChoque", wave),
                },
            }, null);

            GameObject rey = Import(new BossConfig
            {
                prefab = "Jefe_ReyMaldito", shortName = "ReyMaldito",
                folder = $"{SpritesZona2}/jefe_rey_maldito", json = "rey_rig.json",
                ai = typeof(ReyMalditoBoss), footWidth = 1.2f,
                data = new (string, object)[]
                {
                    ("nombre", "El Rey Maldito"), ("vidaMaxima", 800f), ("dano", 25f), ("esencias", 6),
                    ("ondaChoque", wave),
                },
            }, (go, visual) => Bind(go.GetComponent<ReyMalditoBoss>(), ("mano", Find(visual, "ai_d/mano"))));

            AssetDatabase.SaveAssets();
            return (inq, rey);
        }

        // ================================================================== importación

        private static GameObject Import(BossConfig cfg, Action<GameObject, Transform> extra)
        {
            string jsonPath = $"{cfg.folder}/{cfg.json}";
            if (!File.Exists(jsonPath))
            {
                Debug.LogError($"No se encontró {jsonPath}.");
                return null;
            }

            var rig = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(jsonPath));
            var pieces = (Dictionary<string, object>)rig["piezas"];
            var bones = new List<Dictionary<string, object>>();
            foreach (object b in (List<object>)rig["huesos"]) bones.Add((Dictionary<string, object>)b);
            var drawOrder = new List<string>();
            foreach (object n in (List<object>)rig["orden_dibujo"]) drawOrder.Add((string)n);
            var anims = (Dictionary<string, object>)rig["animaciones"];

            ConfigureSprites(cfg.folder, pieces);

            // ---- jerarquía
            var root = new GameObject(cfg.prefab) { layer = EnemyLayer };
            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            float height = Num(rig["alto_aprox_px"]) / Ppu * Scale;

            // Collider bajo (solo los pies): así pasa por debajo de las plataformas de las salas.
            var feet = root.AddComponent<BoxCollider2D>();
            feet.size = new Vector2(cfg.footWidth, 0.9f);
            feet.offset = new Vector2(0f, 0.45f);

            // Cuerpo completo como trigger (para los golpes del jugador cuando existan).
            var body = new GameObject("Cuerpo") { layer = EnemyLayer };
            body.transform.SetParent(root.transform, false);
            var bodyBox = body.AddComponent<BoxCollider2D>();
            bodyBox.isTrigger = true;
            bodyBox.size = new Vector2(cfg.footWidth, height);
            bodyBox.offset = new Vector2(0f, height * 0.5f);

            var visual = new GameObject("Visual") { layer = EnemyLayer };
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * Scale;
            var animator = visual.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var group = visual.AddComponent<SortingGroup>();
            group.sortingOrder = 2;

            var boneT = new Dictionary<string, Transform>();
            var boneData = new Dictionary<string, Dictionary<string, object>>();
            foreach (var b in bones)
            {
                string name = (string)b["nombre"];
                var go = new GameObject(name) { layer = EnemyLayer };
                boneT[name] = go.transform;
                boneData[name] = b;
            }

            var usedJoints = new HashSet<string>();
            foreach (var b in bones)
            {
                string name = (string)b["nombre"];
                Transform t = boneT[name];
                string parent = b["padre"] as string;
                if (string.IsNullOrEmpty(parent))
                {
                    t.SetParent(visual.transform, false);
                    t.localPosition = Vector3.zero;
                    continue;
                }

                t.SetParent(boneT[parent], false);
                var parentPiece = (Dictionary<string, object>)pieces[(string)boneData[parent]["pieza"]];
                string joint = (string)b["articulacion"];
                usedJoints.Add(parent + "/" + joint);
                t.localPosition = JointOffset(parentPiece, joint, (List<object>)b["desplazamiento"]);
            }

            foreach (var b in bones)
            {
                string name = (string)b["nombre"];
                string pieceName = (string)b["pieza"];
                var piece = (Dictionary<string, object>)pieces[pieceName];

                var sr = boneT[name].gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = LoadSprite($"{cfg.folder}/{pieceName}.png");
                sr.sortingOrder = Mathf.Max(0, drawOrder.IndexOf(name));
                if (b.TryGetValue("tinte_9e9e9e", out object tint) && tint is bool on && on) sr.color = Tint;

                // Puntos de las articulaciones libres (p. ej. antebrazo_d/mano, de donde sale la cadena).
                foreach (var j in (Dictionary<string, object>)piece["articulaciones"])
                {
                    if (usedJoints.Contains(name + "/" + j.Key)) continue;
                    var point = new GameObject(j.Key) { layer = EnemyLayer };
                    point.transform.SetParent(boneT[name], false);
                    point.transform.localPosition = JointOffset(piece, j.Key, null);
                }
            }

            // ---- animaciones (dos pasadas: la primera para medir dónde quedan los pies)
            string animFolder = $"{AnimRoot}/{cfg.shortName}";
            EnsureFolder(animFolder);
            string rootBone = null;
            foreach (var b in bones) if (string.IsNullOrEmpty(b["padre"] as string)) rootBone = (string)b["nombre"];

            var reposo = (Dictionary<string, object>)anims["reposo"];
            AnimationClip probe = BuildClip($"{cfg.shortName}_probe", reposo, bones, boneT, visual.transform, rootBone, 0f);
            probe.SampleAnimation(visual, 0f);
            float groundOffset = -LowestFoot(visual.transform, boneT);
            Object.DestroyImmediate(probe);

            var clips = new Dictionary<string, AnimationClip>();
            foreach (var a in anims)
            {
                AnimationClip clip = BuildClip($"{cfg.shortName}_{a.Key}", (Dictionary<string, object>)a.Value,
                    bones, boneT, visual.transform, rootBone, groundOffset);
                clips[a.Key] = SaveClip(clip, $"{animFolder}/{cfg.shortName}_{a.Key}.anim");
            }
            clips["reposo"].SampleAnimation(visual, 0f);

            animator.runtimeAnimatorController = BuildController($"{animFolder}/{cfg.shortName}.controller", clips);

            // ---- IA
            var ai = (BossBase)root.AddComponent(cfg.ai);
            Bind(ai, ("animator", animator), ("playerLayer", 1 << PlayerLayer));
            Bind(ai, cfg.data);
            extra?.Invoke(root, visual.transform);

            EnsureFolder(PrefabsFolder);
            string prefabPath = $"{PrefabsFolder}/{cfg.prefab}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"{cfg.prefab}: {clips.Count} animaciones, pies a {groundOffset * Ppu:0.#} px de la cadera en reposo.");
            return prefab;
        }

        /// <summary>Posición de una articulación de la pieza respecto a su pivote, en unidades (y hacia arriba).</summary>
        private static Vector3 JointOffset(Dictionary<string, object> piece, string joint, List<object> extra)
        {
            var pivot = (List<object>)piece["pivote_px"];
            var j = (List<object>)((Dictionary<string, object>)piece["articulaciones"])[joint];
            float ex = extra != null ? Num(extra[0]) : 0f;
            float ey = extra != null ? Num(extra[1]) : 0f;
            return new Vector3((Num(j[0]) - Num(pivot[0]) + ex) / Ppu, -(Num(j[1]) - Num(pivot[1]) + ey) / Ppu, 0f);
        }

        /// <summary>Punto más bajo de las piernas (en el espacio de Visual, sin escala).</summary>
        private static float LowestFoot(Transform visual, Dictionary<string, Transform> boneT)
        {
            float min = float.MaxValue;
            foreach (var kv in boneT)
            {
                if (!kv.Key.StartsWith("pierna") && !kv.Key.StartsWith("pi_")) continue; // pi_d / pi_t: huesos del Rey (como el jugador)
                var sr = kv.Value.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                Sprite s = sr.sprite;
                foreach (float x in new[] { 0f, s.rect.width })
                {
                    Vector3 local = new Vector3((x - s.pivot.x) / s.pixelsPerUnit, -s.pivot.y / s.pixelsPerUnit, 0f);
                    Vector3 p = visual.InverseTransformPoint(kv.Value.TransformPoint(local));
                    min = Mathf.Min(min, p.y);
                }
            }
            return min == float.MaxValue ? 0f : min;
        }

        private static AnimationClip BuildClip(string name, Dictionary<string, object> anim,
            List<Dictionary<string, object>> bones, Dictionary<string, Transform> boneT, Transform visual,
            string rootBone, float groundOffset)
        {
            var keys = new List<Dictionary<string, object>>();
            foreach (object k in (List<object>)anim["claves"]) keys.Add((Dictionary<string, object>)k);
            float fps = anim.TryGetValue("fps", out object f) ? Num(f) : 12f;
            bool loop = anim.TryGetValue("bucle", out object l) && l is bool lb && lb;
            int n = keys.Count;
            int total = loop ? n + 1 : n; // en bucle se cierra con la primera clave

            var clip = new AnimationClip { name = name, frameRate = 24f };

            foreach (var b in bones)
            {
                string bone = (string)b["nombre"];
                string parent = b["padre"] as string;
                string path = AnimationUtility.CalculateTransformPath(boneT[bone], visual);

                var values = new float[total];
                float prev = 0f;
                for (int i = 0; i < total; i++)
                {
                    var key = keys[i % n];
                    float v = Get(key, bone) - (string.IsNullOrEmpty(parent) ? 0f : Get(key, parent));
                    if (i > 0)
                    {
                        while (v - prev > 180f) v -= 360f;
                        while (v - prev < -180f) v += 360f;
                    }
                    values[i] = v;
                    prev = v;
                }

                SetCurve(clip, path, "localEulerAnglesRaw.x", Constant(0f, total, fps));
                SetCurve(clip, path, "localEulerAnglesRaw.y", Constant(0f, total, fps));
                SetCurve(clip, path, "localEulerAnglesRaw.z", Linear(values, fps));

                if (bone == rootBone)
                {
                    var xs = new float[total];
                    var ys = new float[total];
                    for (int i = 0; i < total; i++)
                    {
                        var key = keys[i % n];
                        xs[i] = Get(key, "dx") / Ppu;
                        ys[i] = -Get(key, "dy") / Ppu + groundOffset;
                    }
                    SetCurve(clip, path, "m_LocalPosition.x", Linear(xs, fps));
                    SetCurve(clip, path, "m_LocalPosition.y", Linear(ys, fps));
                    SetCurve(clip, path, "m_LocalPosition.z", Constant(0f, total, fps));
                }
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        private static float Get(Dictionary<string, object> key, string name) =>
            key.TryGetValue(name, out object v) ? Num(v) : 0f;

        private static AnimationCurve Linear(float[] values, float fps)
        {
            var curve = new AnimationCurve();
            for (int i = 0; i < values.Length; i++) curve.AddKey(new Keyframe(i / fps, values[i]));
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }

        private static AnimationCurve Constant(float value, int count, float fps) =>
            Linear(new[] { value, value }, (count - 1) > 0 ? fps / (count - 1) : 1f);

        private static void SetCurve(AnimationClip clip, string path, string property, AnimationCurve curve) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);

        private static AnimationClip SaveClip(AnimationClip clip, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }
            EditorUtility.CopySerialized(clip, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        private static AnimatorController BuildController(string path, Dictionary<string, AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);

            foreach (var kv in clips)
            {
                AnimatorState state = sm.AddState(kv.Key);
                state.motion = kv.Value;
                state.writeDefaultValues = true;
                if (kv.Key == "reposo") sm.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ================================================================== sprites

        private static void ConfigureSprites(string folder, Dictionary<string, object> pieces)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string stem = Path.GetFileNameWithoutExtension(path);
                Vector2 pivot = new Vector2(0.5f, 0f);
                if (pieces.TryGetValue(stem, out object p))
                {
                    var pu = (List<object>)((Dictionary<string, object>)p)["pivote_unity"];
                    pivot = new Vector2(Num(pu[0]), Num(pu[1]));
                }
                ConfigureSprite(path, pivot);
            }
        }

        private static Sprite[] ConfigureVfx()
        {
            var frames = new List<Sprite>();
            for (int i = 1; i <= 3; i++)
            {
                string path = $"{VfxFolder}/vfx_onda_choque_{i}.png";
                if (!File.Exists(path)) continue;
                ConfigureSprite(path, new Vector2(0.5f, 0f));
                frames.Add(LoadSprite(path));
            }
            return frames.ToArray();
        }

        private static void ConfigureSprite(string path, Vector2 pivot)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool ok = importer.textureType == TextureImporterType.Sprite &&
                      importer.spriteImportMode == SpriteImportMode.Single &&
                      Mathf.Approximately(importer.spritePixelsPerUnit, Ppu) &&
                      importer.filterMode == FilterMode.Point &&
                      settings.spriteAlignment == (int)SpriteAlignment.Custom &&
                      settings.spritePivot == pivot;
            if (ok) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = Ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        // ================================================================== utilidades

        public static Transform Find(Transform root, string bonePath)
        {
            // Busca "hueso/punto" en cualquier nivel (los huesos están anidados).
            string[] parts = bonePath.Split('/');
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != parts[parts.Length - 1]) continue;
                if (parts.Length == 1 || (t.parent != null && t.parent.name == parts[parts.Length - 2])) return t;
            }
            return null;
        }

        private static void Bind(Object target, params (string field, object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach ((string field, object value) in pairs)
            {
                SerializedProperty p = so.FindProperty(field);
                if (p == null)
                {
                    Debug.LogError($"{target.GetType().Name} no tiene el campo {field}.");
                    continue;
                }

                switch (value)
                {
                    case null: p.objectReferenceValue = null; break;
                    case Object[] array:
                        p.arraySize = array.Length;
                        for (int i = 0; i < array.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                        break;
                    case Object obj: p.objectReferenceValue = obj; break;
                    case string s: p.stringValue = s; break;
                    case bool b: p.boolValue = b; break;
                    case float fl: p.floatValue = fl; break;
                    case int i when p.propertyType == SerializedPropertyType.LayerMask: p.intValue = i; break;
                    case int i: p.intValue = i; break;
                    default: Debug.LogError($"Tipo no soportado para {field}."); break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Lee un JSON de rig (diccionarios, listas, números y texto) con el lector mínimo del importador.</summary>
        public static object ParseJson(string json) => MiniJson.Parse(json);

        private static float Num(object o) => Convert.ToSingle(o, CultureInfo.InvariantCulture);

        private static void EnsureFolder(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        // ================================================================== JSON mínimo (diccionarios, listas, números, texto)

        private static class MiniJson
        {
            public static object Parse(string json)
            {
                int i = 0;
                return Value(json, ref i);
            }

            private static void Skip(string s, ref int i)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            private static object Value(string s, ref int i)
            {
                Skip(s, ref i);
                char c = s[i];
                if (c == '{') return Obj(s, ref i);
                if (c == '[') return Arr(s, ref i);
                if (c == '"') return Str(s, ref i);
                if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
                if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
                if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
                int start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                return double.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
            }

            private static Dictionary<string, object> Obj(string s, ref int i)
            {
                var d = new Dictionary<string, object>();
                i++;
                Skip(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip(s, ref i);
                    string key = Str(s, ref i);
                    Skip(s, ref i);
                    i++; // :
                    d[key] = Value(s, ref i);
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; // }
                    return d;
                }
            }

            private static List<object> Arr(string s, ref int i)
            {
                var l = new List<object>();
                i++;
                Skip(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    i++; // ]
                    return l;
                }
            }

            private static string Str(string s, ref int i)
            {
                var sb = new StringBuilder();
                i++; // "
                while (s[i] != '"')
                {
                    if (s[i] == '\\')
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u')
                        {
                            sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16));
                            i += 4;
                        }
                        else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                    }
                    else sb.Append(s[i]);
                    i++;
                }
                i++; // "
                return sb.ToString();
            }
        }
    }
}
