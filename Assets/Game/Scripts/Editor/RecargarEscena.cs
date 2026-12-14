using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Vuelve a abrir la escena activa tal como está guardada en disco (descarta los cambios sin guardar).</summary>
    public static class RecargarEscena
    {
        [MenuItem("Blood and Essence/Recargar la escena sin guardar")]
        public static void Recargar()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Sal de Play Mode para recargar la escena."); return; }
            string ruta = EditorSceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(ruta)) return;
            EditorSceneManager.OpenScene(ruta, OpenSceneMode.Single);
            Debug.Log($"[Escena] {ruta} recargada desde el disco (cambios sin guardar descartados).");
        }
    }
}
