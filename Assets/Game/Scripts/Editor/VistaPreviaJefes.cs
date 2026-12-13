using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Hoja PNG en Logs/ con varias fases de las animaciones de un jefe (para revisar poses sin entrar en Play).</summary>
    public static class VistaPreviaJefes
    {
        [MenuItem("Blood and Essence/Jefes/Vista previa del Caballero (Logs)")]
        public static void Caballero() => Hoja("Assets/Game/Prefabs/Jefes/Jefe_CaballeroAcorazado.prefab",
            "Assets/Game/Animations/Jefes/CaballeroAcorazado/CaballeroAcorazado_", new[] { "reposo", "dano", "aturdido", "muerte" }, "caballero");

        [MenuItem("Blood and Essence/Jefes/Vista previa de los jefes de la Zona 2 (Logs)")]
        public static void JefesZona2()
        {
            Hoja("Assets/Game/Prefabs/Jefes/Jefe_InquisidorCiego.prefab", "Assets/Game/Animations/Jefes/InquisidorCiego/InquisidorCiego_",
                new[] { "reposo", "caminar", "barrido", "salto_onda", "muerte" }, "inquisidor");
            Hoja("Assets/Game/Prefabs/Jefes/Jefe_ReyMaldito.prefab", "Assets/Game/Animations/Jefes/ReyMaldito/ReyMaldito_",
                new[] { "reposo", "combo_espada", "disparo_corrupcion", "lluvia_cristales", "transicion_fase2", "muerte" }, "rey");
        }

        [MenuItem("Blood and Essence/Jefes/Vista previa de los enemigos de la Zona 2 (Logs)")]
        public static void EnemigosZona2()
        {
            foreach (string n in new[] { "MironElite", "GranOyente", "MagoCaos", "CentinelaCorrupto" })
                HojaPrefab($"Assets/Game/Prefabs/Enemies/Zona2/Enemy_{n}.prefab", "enemigo_" + n);
        }

        /// <summary>Hoja con todos los clips del controlador del prefab (una fila por clip).</summary>
        private static void HojaPrefab(string prefab, string nombre)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            var anim = go != null ? go.GetComponentInChildren<Animator>(true) : null;
            if (anim == null || anim.runtimeAnimatorController == null) { Debug.LogError($"Sin animator: {prefab}"); return; }
            var clips = anim.runtimeAnimatorController.animationClips;
            HojaClips(prefab, clips, null, nombre, 1.2f, 0.6f);
        }

        /// <summary>
        /// La muerte del Caballero acababa retorcido y flotando con la espada suelta: se corta en la pose de
        /// rodillas apoyado en la espada (1,6 s), que es la que se queda al terminar.
        /// </summary>
        [MenuItem("Blood and Essence/Jefes/Recortar muerte del Caballero")]
        public static void RecortarMuerteCaballero()
        {
            const string ruta = "Assets/Game/Animations/Jefes/CaballeroAcorazado/CaballeroAcorazado_muerte.anim";
            Recortar(AssetDatabase.LoadAssetAtPath<AnimationClip>(ruta), 1.6f);
            Caballero();
        }

        private static void Recortar(AnimationClip clip, float fin)
        {
            if (clip == null || clip.length <= fin + 0.001f) return;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                float valor = c.Evaluate(fin);
                var keys = new System.Collections.Generic.List<Keyframe>();
                foreach (var k in c.keys) if (k.time < fin - 0.0001f) keys.Add(k);
                keys.Add(new Keyframe(fin, valor));
                AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(keys.ToArray()));
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                var keys = new System.Collections.Generic.List<ObjectReferenceKeyframe>();
                Object ultimo = null;
                foreach (var k in AnimationUtility.GetObjectReferenceCurve(clip, b))
                    if (k.time <= fin) { keys.Add(k); ultimo = k.value; }
                keys.Add(new ObjectReferenceKeyframe { time = fin, value = ultimo });
                AnimationUtility.SetObjectReferenceCurve(clip, b, keys.ToArray());
            }
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Jefes] {clip.name} recortada a {clip.length:0.00} s");
        }

        [MenuItem("Blood and Essence/Efectos/Vista previa de la explosión del Mago (Logs)")]
        public static void Explosion()
        {
            Sprite[] f = Game.Combat.FxExplosion.FotogramasDe(48);
            int t = (int)f[0].rect.width, esc = 2;
            var hoja = new Texture2D(t * esc * f.Length, t * esc, TextureFormat.RGB24, false);
            var fondo = new Color(0.19f, 0.07f, 0.1f);
            for (int i = 0; i < f.Length; i++)
                for (int y = 0; y < t * esc; y++)
                for (int x = 0; x < t * esc; x++)
                {
                    Color c = f[i].texture.GetPixel(x / esc, y / esc);
                    hoja.SetPixel(i * t * esc + x, y, Color.Lerp(fondo, c, c.a));
                }
            hoja.Apply();
            File.WriteAllBytes("Logs/explosion_mago.png", hoja.EncodeToPNG());
            Debug.Log("[Efectos] vista previa en Logs/explosion_mago.png");
        }

        private static void Hoja(string prefab, string prefijo, string[] clips, string nombre)
        {
            var lista = new System.Collections.Generic.List<AnimationClip>();
            foreach (string c in clips) lista.Add(AssetDatabase.LoadAssetAtPath<AnimationClip>(prefijo + c + ".anim"));
            HojaClips(prefab, lista.ToArray(), AssetDatabase.LoadAssetAtPath<AnimationClip>(prefijo + "reposo.anim"), nombre, 2.6f, 1.8f);
        }

        private static void HojaClips(string prefab, AnimationClip[] clips, AnimationClip reposo, string nombre, float tamano, float alto)
        {
            const int T = 240;
            var escena = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), escena);
            go.transform.position = Vector3.zero;
            var anim = go.GetComponentInChildren<Animator>();
            GameObject raiz = anim != null ? anim.gameObject : go;
            var camGo = new GameObject("Cam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena;
            cam.orthographic = true; cam.orthographicSize = tamano; cam.transform.position = new Vector3(0, alto, -10);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.19f, 0.07f, 0.1f);
            var rt = new RenderTexture(T, T, 24); cam.targetTexture = rt;
            float[] fases = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f };
            var hoja = new Texture2D(T * fases.Length, T * clips.Length, TextureFormat.RGB24, false);
            for (int c = 0; c < clips.Length; c++)
            {
                var clip = clips[c];
                if (clip == null) continue;
                for (int f = 0; f < fases.Length; f++)
                {
                    if (reposo != null) reposo.SampleAnimation(raiz, 0f);
                    clip.SampleAnimation(raiz, clip.length * fases[f]);
                    cam.Render();
                    RenderTexture.active = rt;
                    hoja.ReadPixels(new Rect(0, 0, T, T), T * f, T * (clips.Length - 1 - c));
                }
            }
            hoja.Apply();
            File.WriteAllBytes($"Logs/jefe_{nombre}.png", hoja.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(camGo);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(escena);
            Debug.Log($"[Jefes] vista previa en Logs/jefe_{nombre}.png");
        }
    }
}
