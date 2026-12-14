using System.IO;
using System.Reflection;
using Game.Story;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Historia → Foto de las páginas (en Play): dibuja cada página de la historia (texto
    /// completo, sin la transición) en Logs/historia.png, una debajo de otra, a 480 × 270. No depende de que
    /// el editor esté dibujando fotogramas (con Unity en segundo plano el Game view casi no se actualiza).
    /// </summary>
    public static class FotoHistoria
    {
        private const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

        [MenuItem("Blood and Essence/Historia/Probar el sonido de escritura (en Play)")]
        public static void ProbarLetra()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Historia] Solo en Play."); return; }
            var intro = Object.FindAnyObjectByType<StoryIntro>();
            if (intro == null)
            {
                Debug.Log("[Historia] Cargando la escena Historia: vuelve a usar este menú cuando esté cargada.");
                UnityEngine.SceneManagement.SceneManager.LoadScene("Historia");
                return;
            }
            typeof(StoryIntro).GetMethod("SonarLetra", Priv).Invoke(intro, null);
            var fuente = (AudioSource)typeof(StoryIntro).GetField("_typeSound", Priv).GetValue(intro);
            var clip = (AudioClip)typeof(StoryIntro).GetField("_letra", Priv).GetValue(intro);
            Debug.Log(fuente == null
                ? "[Historia] Sin sonido de escritura: no hay AudioSource ni 'historia_letra' en el AudioDatabase."
                : $"[Historia] Escritura: clip {(clip != null ? clip.name : fuente.clip != null ? fuente.clip.name : "NINGUNO")}, " +
                  $"sonando {fuente.isPlaying}, volumen {fuente.volume:0.00}, tono {fuente.pitch:0.00}, " +
                  $"AudioListener.volume {AudioListener.volume:0.00}");
        }

        [MenuItem("Blood and Essence/Historia/Foto de las páginas (en Play)")]
        public static void Foto()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Historia] Solo en Play, con la escena Historia."); return; }
            var intro = Object.FindAnyObjectByType<StoryIntro>();
            if (intro == null) { Debug.LogWarning("[Historia] No hay StoryIntro en la escena."); return; }
            intro.StopAllCoroutines();

            var paginas = (StoryIntro.Page[])typeof(StoryIntro).GetField("_pages", Priv).GetValue(intro);
            var mostrar = typeof(StoryIntro).GetMethod("ShowPage", Priv);
            var transicion = (Image)typeof(StoryIntro).GetField("_transition", Priv).GetValue(intro);
            var cuerpo = (TMP_Text)typeof(StoryIntro).GetField("_body", Priv).GetValue(intro);
            var titulo = (TMP_Text)typeof(StoryIntro).GetField("_title", Priv).GetValue(intro);
            var pista = (GameObject)typeof(StoryIntro).GetField("_continueHint", Priv).GetValue(intro);

            Canvas canvas = (cuerpo != null ? cuerpo : titulo).canvas.rootCanvas;
            Camera cam = Camera.main;
            const int W = 480, H = 270;
            var rt = new RenderTexture(W, H, 24);
            var salida = new Texture2D(W, H * paginas.Length, TextureFormat.RGB24, false);

            RenderMode modo = canvas.renderMode;
            Camera camAntes = canvas.worldCamera;
            RenderTexture destinoAntes = cam.targetTexture;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            cam.targetTexture = rt;
            try
            {
                for (int i = 0; i < paginas.Length; i++)
                {
                    mostrar.Invoke(intro, new object[] { paginas[i] });
                    if (transicion != null) transicion.enabled = false;
                    if (cuerpo != null) cuerpo.maxVisibleCharacters = 99999;
                    if (titulo != null) titulo.maxVisibleCharacters = 99999;
                    if (pista != null) pista.SetActive(true);
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active = rt;
                    salida.ReadPixels(new Rect(0, 0, W, H), 0, H * (paginas.Length - 1 - i));
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = destinoAntes;
                canvas.renderMode = modo;
                canvas.worldCamera = camAntes;
                Object.Destroy(rt);
            }
            salida.Apply();
            string ruta = Path.Combine(Application.dataPath, "../Logs/historia.png");
            File.WriteAllBytes(ruta, salida.EncodeToPNG());
            Object.Destroy(salida);
            Debug.Log($"[Historia] {paginas.Length} páginas en Logs/historia.png");
        }
    }
}
