using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Jefes → Caballero: pies al suelo en la muerte.
    /// En la animación de muerte el Caballero se apoyaba en la espada y las piernas quedaban en el aire. Esto baja
    /// (o sube) el torso en cada fotograma para que el punto más bajo de las piernas quede a la altura de los pies
    /// en reposo, es decir, en el suelo. La espada y el escudo no cuentan (la espada puede clavarse en el suelo).
    /// Se puede repetir: si ya está en el suelo no cambia nada. También guarda Logs/muerte_caballero.png.
    /// </summary>
    public static class PiesAlSuelo
    {
        private const string Prefab = "Assets/Game/Prefabs/Jefes/Jefe_CaballeroAcorazado.prefab";
        private const string Carpeta = "Assets/Game/Animations/Jefes/CaballeroAcorazado/";
        private static readonly string[] Piernas = { "muslo_t", "pierna_t", "muslo_d", "pierna_d" };

        [MenuItem("Blood and Essence/Jefes/Caballero: pies al suelo en la muerte")]
        public static void Ajustar()
        {
            var reposo = AssetDatabase.LoadAssetAtPath<AnimationClip>(Carpeta + "CaballeroAcorazado_reposo.anim");
            var muerte = AssetDatabase.LoadAssetAtPath<AnimationClip>(Carpeta + "CaballeroAcorazado_muerte.anim");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (reposo == null || muerte == null || prefab == null) { Debug.LogError("[Pies] Falta el prefab o los clips."); return; }

            Scene escena = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, escena);
                go.transform.position = Vector3.zero;
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                GameObject raiz = go.GetComponentInChildren<Animator>(true).gameObject;
                var piernas = go.GetComponentsInChildren<SpriteRenderer>(true).Where(r => Piernas.Contains(r.name)).ToList();
                if (piernas.Count == 0) { Debug.LogError("[Pies] No encuentro las piernas."); return; }

                reposo.SampleAnimation(raiz, 0f);
                float suelo = MasBajo(piernas);

                var binding = EditorCurveBinding.FloatCurve("torso", typeof(Transform), "m_LocalPosition.y");
                AnimationCurve y = AnimationUtility.GetEditorCurve(muerte, binding);
                if (y == null) { Debug.LogError("[Pies] La muerte no mueve el torso en Y."); return; }

                // Todos los instantes con clave en cualquier curva: ahí cambia la pose.
                var tiempos = new SortedSet<float>();
                foreach (var b in AnimationUtility.GetCurveBindings(muerte))
                    foreach (var k in AnimationUtility.GetEditorCurve(muerte, b).keys) tiempos.Add(Mathf.Round(k.time * 1000f) / 1000f);

                Transform torso = raiz.transform.Find("torso");
                float escalaY = torso.parent.lossyScale.y;
                var claves = new List<Keyframe>();
                float maxCambio = 0f;
                foreach (float t in tiempos)
                {
                    muerte.SampleAnimation(raiz, t);
                    float dif = (suelo - MasBajo(piernas)) / escalaY; // >0: está hundido, <0: flota
                    maxCambio = Mathf.Max(maxCambio, Mathf.Abs(dif));
                    claves.Add(new Keyframe(t, y.Evaluate(t) + dif));
                }
                var nueva = new AnimationCurve(claves.ToArray());
                for (int i = 0; i < nueva.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(nueva, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(nueva, i, AnimationUtility.TangentMode.Linear);
                }
                Undo.RecordObject(muerte, "Pies al suelo");
                AnimationUtility.SetEditorCurve(muerte, binding, nueva);
                EditorUtility.SetDirty(muerte);
                AssetDatabase.SaveAssets();

                // Comprobación y foto (6 fotogramas de la muerte).
                float peor = 0f;
                foreach (float t in tiempos) { muerte.SampleAnimation(raiz, t); peor = Mathf.Max(peor, Mathf.Abs(MasBajo(piernas) - suelo)); }
                Foto(go, raiz, muerte, escena, suelo);
                Debug.Log($"[Pies] Muerte del Caballero: torso corregido hasta {maxCambio:0.000} u en {tiempos.Count} instantes. " +
                          $"Distancia máxima de las piernas al suelo ahora: {peor:0.000} u. Foto en Logs/muerte_caballero.png");
            }
            finally { EditorSceneManager.ClosePreviewScene(escena); }
        }

        /// <summary>Y más baja de los píxeles visibles (vértices del sprite, no su rectángulo con márgenes).</summary>
        private static float MasBajo(List<SpriteRenderer> rs)
        {
            float min = float.MaxValue;
            foreach (var r in rs)
            {
                if (r.sprite == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                foreach (Vector2 v in r.sprite.vertices) min = Mathf.Min(min, m.MultiplyPoint3x4(v).y);
            }
            return min;
        }

        private static void Foto(GameObject go, GameObject raiz, AnimationClip clip, Scene escena, float suelo)
        {
            const int N = 6, C = 128;
            var sinLuz = new Material(Shader.Find("Sprites/Default"));
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) r.sharedMaterial = sinLuz;
            // Línea del suelo.
            var linea = new GameObject("Suelo"); SceneManager.MoveGameObjectToScene(linea, escena);
            var lr = linea.AddComponent<SpriteRenderer>();
            var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.green); tex.Apply();
            lr.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 1f), 1f);
            lr.sharedMaterial = sinLuz;
            linea.transform.position = new Vector3(0f, suelo, 0f);
            linea.transform.localScale = new Vector3(8f, PixelArt.Px(1), 1f);

            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena; cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.1f, 0.12f, 1f);
            cam.orthographicSize = 2.6f;
            cam.transform.position = new Vector3(0f, suelo + 2.0f, -10f);
            var rt = new RenderTexture(C, C, 24); cam.targetTexture = rt;
            var hoja = new Texture2D(N * C, C, TextureFormat.RGB24, false);
            var lec = new Texture2D(C, C, TextureFormat.RGB24, false);
            for (int i = 0; i < N; i++)
            {
                clip.SampleAnimation(raiz, clip.length * i / (N - 1));
                cam.Render(); RenderTexture.active = rt;
                lec.ReadPixels(new Rect(0, 0, C, C), 0, 0); lec.Apply();
                hoja.SetPixels(i * C, 0, C, C, lec.GetPixels());
            }
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes("Logs/muerte_caballero.png", hoja.EncodeToPNG());
            Object.DestroyImmediate(rt); Object.DestroyImmediate(hoja); Object.DestroyImmediate(lec);
            Object.DestroyImmediate(sinLuz); Object.DestroyImmediate(tex);
        }
    }
}
