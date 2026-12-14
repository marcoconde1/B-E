using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Dibuja poses del jugador sin entrar en Play: muestrea animaciones sobre el prefab en una escena de vista previa
    /// y guarda una tira de fotogramas en Logs/poses.png (fila a fila: Walk, ChargeAttackR, ChargeWalk, ChargeHold).
    /// </summary>
    public static class FotoPoses
    {
        private const string Prefab = "Assets/Game/Prefabs/Player/Main_Character.prefab";
        private static readonly string[] Clips =
        {
            "Assets/Game/Animations/Player/Main_Character_Walk.anim",
            "Assets/Game/Animations/Player/Sword/Main_Character_ChargeAttackR.anim",
            "Assets/Game/Animations/Player/Sword/Main_Character_ChargeWalk.anim",
            "Assets/Game/Animations/Player/Sword/Main_Character_ChargeHold.anim",
        };
        private const int Columnas = 8, Celda = 96; // píxeles de pantalla por celda (×2 del arte aprox.)

        [MenuItem("Blood and Essence/Jugador/Foto de poses (caminar cargando)")]
        public static void Foto()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (prefab == null) { Debug.LogError("[Poses] No encuentro el prefab del jugador."); return; }
            Scene escena = EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, escena);
            go.transform.position = Vector3.zero;
            var animator = go.GetComponentInChildren<Animator>(true);
            GameObject raiz = animator != null ? animator.gameObject : go;

            // Sin luces 2D en la escena de vista previa: material sin iluminación para que se vea.
            var sinLuz = new Material(Shader.Find("Sprites/Default"));
            foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) r.sharedMaterial = sinLuz;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;

            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, escena);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = escena; cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.25f, 0.12f, 0.14f, 1f);
            Bounds b = Limites(go);
            cam.orthographicSize = Mathf.Max(b.extents.y, b.extents.x) * 1.35f;
            cam.transform.position = new Vector3(b.center.x, b.center.y, -10f);
            var rt = new RenderTexture(Celda, Celda, 24); cam.targetTexture = rt;

            var hoja = new Texture2D(Columnas * Celda, Clips.Length * Celda, TextureFormat.RGB24, false);
            var lectura = new Texture2D(Celda, Celda, TextureFormat.RGB24, false);
            for (int fila = 0; fila < Clips.Length; fila++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clips[fila]);
                for (int c = 0; c < Columnas; c++)
                {
                    if (clip != null) clip.SampleAnimation(raiz, clip.length * c / Columnas);
                    cam.Render();
                    RenderTexture.active = rt;
                    lectura.ReadPixels(new Rect(0, 0, Celda, Celda), 0, 0); lectura.Apply();
                    hoja.SetPixels(c * Celda, (Clips.Length - 1 - fila) * Celda, Celda, Celda, lectura.GetPixels());
                }
            }
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes("Logs/poses.png", hoja.EncodeToPNG());
            Object.DestroyImmediate(rt); Object.DestroyImmediate(hoja); Object.DestroyImmediate(lectura); Object.DestroyImmediate(sinLuz);
            EditorSceneManager.ClosePreviewScene(escena);
            Debug.Log("[Poses] Logs/poses.png (filas: Walk, ChargeAttackR, ChargeWalk, ChargeHold).");
        }

        private static Bounds Limites(GameObject go)
        {
            var rs = new List<Renderer>(go.GetComponentsInChildren<SpriteRenderer>(true));
            Bounds b = rs.Count > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
