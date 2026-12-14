using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>Saca en Play los carteles de la escena para compararlos con las maquetas de la UI.</summary>
    public static class PruebasCarteles
    {
        private static int _siguiente;

        [MenuItem("Blood and Essence/Carteles/Mostrar el siguiente cartel (en Play)")]
        public static void Siguiente()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Esta prueba solo funciona en Play."); return; }
            var todas = Resources.FindObjectsOfTypeAll<TarjetaTitulo>();
            var lista = new System.Collections.Generic.List<TarjetaTitulo>();
            foreach (var t in todas) if (t.gameObject.scene.IsValid()) lista.Add(t);
            if (lista.Count == 0) { Debug.LogWarning("[Carteles] No hay carteles en la escena."); return; }
            var c = lista[_siguiente++ % lista.Count];
            c.Mostrar();
            Debug.Log($"[Carteles] mostrando {c.transform.root.name} ({lista.Count} en la escena)");
        }
    

        /// <summary>
        /// Deja el título de cada prefab Cartel* a su tamaño en píxeles y centrado en los 480 px, como en las maquetas.
        /// </summary>
        [MenuItem("Blood and Essence/Carteles/Centrar títulos como la maqueta")]
        public static void CentrarTitulos()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Sal de Play Mode."); return; }
            int cambiados = 0;
            foreach (string guid in AssetDatabase.FindAssets("Cartel t:Prefab", new[] { "Assets/Game/Prefabs/UI" }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                GameObject raiz = PrefabUtility.LoadPrefabContents(ruta);
                bool cambio = false;
                foreach (var img in raiz.GetComponentsInChildren<Image>(true))
                {
                    if (img.name != "Titulo" || img.sprite == null) continue;
                    var rt = img.rectTransform;
                    Vector2 tam = img.sprite.rect.size;
                    var pos = new Vector2(Mathf.Round((480f - tam.x) / 2f), rt.anchoredPosition.y);
                    if (rt.sizeDelta == tam && rt.anchoredPosition == pos) continue;
                    rt.sizeDelta = tam; rt.anchoredPosition = pos; cambio = true;
                }
                if (cambio) { PrefabUtility.SaveAsPrefabAsset(raiz, ruta); cambiados++; Debug.Log($"[Carteles] {raiz.name} ajustado"); }
                PrefabUtility.UnloadPrefabContents(raiz);
            }
            Debug.Log($"[Carteles] {cambiados} carteles ajustados.");
        }

        /// <summary>Pinta cada prefab Cartel* a 480 × 270 en Logs/cartel_*.png (sin entrar en Play).</summary>
        [MenuItem("Blood and Essence/Carteles/Vista previa (Logs)")]
        public static void VistaPrevia()
        {
            var escena = EditorSceneManager.NewPreviewScene();
            try
            {
                var camGo = new GameObject("Cam"); EditorSceneManager.MoveGameObjectToScene(camGo, escena);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = escena; cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(0x3a, 0x22, 0x2a, 0xff); cam.orthographic = true;
                var rt = new RenderTexture(480, 270, 24); cam.targetTexture = rt;
                foreach (string guid in AssetDatabase.FindAssets("Cartel t:Prefab", new[] { "Assets/Game/Prefabs/UI" }))
                {
                    string ruta = AssetDatabase.GUIDToAssetPath(guid);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ruta), escena);
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                    foreach (var cg in go.GetComponentsInChildren<CanvasGroup>(true)) cg.alpha = 1f;
                    foreach (var c in go.GetComponentsInChildren<Canvas>(true))
                    {
                        c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 5f;
                        var sc = c.GetComponent<CanvasScaler>(); if (sc) sc.enabled = true;
                    }
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Logs/cartel_{go.name}.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
                }
                Debug.Log("[Carteles] vistas previas en Logs/cartel_*.png");
            }
            finally { EditorSceneManager.ClosePreviewScene(escena); }
        }
    }
}
