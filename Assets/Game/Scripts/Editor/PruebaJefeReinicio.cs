using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>Pruebas en Play: cargar la Zona 1 y reiniciar el combate del Caballero como si salieras de su sala.</summary>
    public static class PruebaJefeReinicio
    {
        [MenuItem("Blood and Essence/Jefes/Probar: cargar Zona 1 (en Play)")]
        public static void CargarZona1()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Jefes] Solo en Play."); return; }
            SceneManager.LoadScene("Zona 1");
        }

        [MenuItem("Blood and Essence/Jefes/Probar: empezar y reiniciar el Caballero (en Play)")]
        public static void Reiniciar()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[Jefes] Solo en Play."); return; }
            var jefe = Object.FindAnyObjectByType<CaballeroBoss>();
            if (jefe == null) { Debug.LogWarning("[Jefes] No hay Caballero en la escena."); return; }
            BossArena arena = null;
            foreach (BossArena a in Object.FindObjectsByType<BossArena>()) if (a.Jefe == jefe) arena = a;
            jefe.Activar(arena);
            jefe.RecibirDano(jefe.VidaMaxima * 0.6f);
            Vector3 antes = jefe.transform.position;
            Debug.Log($"[Jefes] Antes: activo={jefe.Activo} vida={jefe.Vida}/{jefe.VidaMaxima} fase2={jefe.Fase2}");
            jefe.Reiniciar();
            Debug.Log($"[Jefes] Después: activo={jefe.Activo} vida={jefe.Vida}/{jefe.VidaMaxima} fase2={jefe.Fase2} " +
                      $"estado={jefe.EstadoGeneral} actual={(BossBase.Actual != null)} pos {antes} → {jefe.transform.position}");
        }
    }
}
