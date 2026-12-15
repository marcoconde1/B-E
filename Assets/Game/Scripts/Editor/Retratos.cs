using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Retratos PNG (fondo transparente, píxel nítido ×8) de cada personaje en su pose de reposo, en Logs/retratos/.
    /// Para presentaciones y documentos: no hace falta entrar en Play.
    /// </summary>
    public static class Retratos
    {
        private const int Escala = 8; // píxeles de imagen por píxel del arte
        private static bool SinPose;

        [MenuItem("Blood and Essence/Pantallas/Retratos sin pose (Logs)")]
        public static void HacerSinPose() { SinPose = true; try { Hacer(); } finally { SinPose = false; } }

        private static readonly (string prefab, string nombre)[] Lista =
        {
            ("Assets/Game/Prefabs/Player/Main_Character.prefab", "jugador"),
            ("Assets/Game/Prefabs/Enemies/Enemy_Miron.prefab", "miron"),
            ("Assets/Game/Prefabs/Enemies/Enemy_Oyente.prefab", "oyente"),
            ("Assets/Game/Prefabs/Enemies/Enemy_MagoExplosivo.prefab", "mago_explosivo"),
            ("Assets/Game/Prefabs/Enemies/Enemy_Centinela.prefab", "centinela"),
            ("Assets/Game/Prefabs/Enemies/Zona2/Enemy_MironElite.prefab", "miron_elite"),
            ("Assets/Game/Prefabs/Enemies/Zona2/Enemy_GranOyente.prefab", "gran_oyente"),
            ("Assets/Game/Prefabs/Enemies/Zona2/Enemy_MagoCaos.prefab", "mago_caos"),
            ("Assets/Game/Prefabs/Enemies/Zona2/Enemy_CentinelaCorrupto.prefab", "centinela_corrupto"),
            ("Assets/Game/Prefabs/Jefes/Jefe_Carcelero.prefab", "carcelero"),
            ("Assets/Game/Prefabs/Jefes/Jefe_CaballeroAcorazado.prefab", "caballero"),
            ("Assets/Game/Prefabs/Jefes/Jefe_InquisidorCiego.prefab", "inquisidor"),
            ("Assets/Game/Prefabs/Jefes/Jefe_ReyMaldito.prefab", "rey_maldito"),
            ("Assets/Game/Prefabs/Tiendas/Tienda_Mercader.prefab", "mercader"),
        };

        [MenuItem("Blood and Essence/Pantallas/Retratos de los personajes (Logs/retratos)")]
        public static void Hacer()
        {
            Directory.CreateDirectory("Logs/retratos");
            int hechos = 0;
            foreach (var (prefab, nombre) in Lista)
                if (Retrato(prefab, nombre)) hechos++;
            Debug.Log($"[Retratos] {hechos}/{Lista.Length} en Logs/retratos/");
        }

        private static Color32[] Pintar(Camera cam, RenderTexture rt, Color fondo, int w, int h)
        {
            cam.backgroundColor = fondo;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = null;
            var px = t.GetPixels32();
            Object.DestroyImmediate(t);
            return px;
        }

        private static bool Retrato(string ruta, string nombre)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (asset == null) { Debug.LogWarning($"[Retratos] No existe {ruta}"); return false; }

            var escena = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, escena);
            go.transform.position = Vector3.zero;
            try
            {
                // Pose de reposo (idle / reposo) si la tiene.
                var anim = go.GetComponentInChildren<Animator>(true);
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    AnimationClip reposo = null;
                    foreach (var c in anim.runtimeAnimatorController.animationClips)
                    {
                        string n = c.name.ToLowerInvariant();
                        if (n.Contains("idle") || n.Contains("reposo")) { reposo = c; break; }
                    }
                    if (reposo != null && !SinPose) reposo.SampleAnimation(anim.gameObject, 0f);
                    Debug.Log($"[Retratos] {nombre}: pose {(reposo != null ? reposo.name : "-")}");
                }

                var sprites = go.GetComponentsInChildren<SpriteRenderer>(false);
                bool hay = false;
                Bounds b = default;
                foreach (var s in sprites)
                {
                    if (s.sprite == null || !s.enabled || s.color.a < 0.05f) continue;
                    if (!hay) { b = s.bounds; hay = true; } else b.Encapsulate(s.bounds);
                }
                if (!hay) { Debug.LogWarning($"[Retratos] {nombre}: sin sprites"); return false; }
                Debug.Log($"[Retratos] {nombre}: {sprites.Length} sprites, caja {b.center} {b.size}, z {b.min.z}..{b.max.z}");

                float px = 1f / PixelArt.PPU;
                int ancho = Mathf.CeilToInt(b.size.x / px) + 4, alto = Mathf.CeilToInt(b.size.y / px) + 4;
                int w = ancho * Escala, h = alto * Escala;
                if (w > 4096 || h > 4096) { Debug.LogWarning($"[Retratos] {nombre}: demasiado grande ({w}×{h})"); return false; }

                var camGo = new GameObject("Cam");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, escena);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = escena;
                cam.orthographic = true;
                cam.orthographicSize = alto * px * 0.5f;
                cam.transform.position = new Vector3(b.center.x, b.center.y, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.allowMSAA = false;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, antiAliasing = 1 };
                cam.targetTexture = rt;
                cam.aspect = (float)w / h;

                // Algunos materiales no escriben alfa: se pinta sobre negro y sobre blanco y el alfa sale de la diferencia.
                Color32[] negro = Pintar(cam, rt, Color.black, w, h), blanco = Pintar(cam, rt, Color.white, w, h);
                var px32 = new Color32[negro.Length];
                for (int i = 0; i < px32.Length; i++)
                {
                    int dif = ((blanco[i].r - negro[i].r) + (blanco[i].g - negro[i].g) + (blanco[i].b - negro[i].b)) / 3;
                    int a = Mathf.Clamp(255 - dif, 0, 255);
                    if (a == 0) { px32[i] = new Color32(0, 0, 0, 0); continue; }
                    px32[i] = new Color32((byte)Mathf.Min(255, negro[i].r * 255 / a), (byte)Mathf.Min(255, negro[i].g * 255 / a),
                        (byte)Mathf.Min(255, negro[i].b * 255 / a), (byte)a);
                }
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(px32);
                tex.Apply();
                File.WriteAllBytes($"Logs/retratos/{nombre}.png", tex.EncodeToPNG());

                Object.DestroyImmediate(tex);
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(escena);
            }
        }
    }
}
