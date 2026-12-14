using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Escenas → Quitar espada del suelo y poner inventario en el Hub:
    ///   - Zona 1 y Zona 2: borra las espadas para recoger (SwordPickup); ya se empieza con la espada.
    ///   - Hub: añade el HUD del jugador solo con el inventario (pociones, habilidades, arma y armadura).
    /// Se puede repetir sin duplicar nada.
    /// </summary>
    public static class EspadaYHudHub
    {
        private const string Escenas = "Assets/Game/Scenes/";
        private const string Hud = "Assets/Game/Prefabs/UI/HudJugador.prefab";

        [MenuItem("Blood and Essence/Escenas/Quitar espada del suelo y poner inventario en el Hub")]
        public static void Aplicar()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Escenas] Sal de Play primero."); return; }
            // Abre las escenas aparte (Additive) y guarda solo esas: no toca las que tengas abiertas sin guardar.

            foreach (string zona in new[] { "Zona 1", "Zona 2" })
            {
                Scene s = Abrir(zona, out bool abierta);
                int n = 0;
                foreach (GameObject r in s.GetRootGameObjects())
                    foreach (SwordPickup p in r.GetComponentsInChildren<SwordPickup>(true)) { Object.DestroyImmediate(p.gameObject); n++; }
                EditorSceneManager.SaveScene(s);
                Debug.Log($"[Escenas] {zona}: {n} espada(s) del suelo quitada(s).");
                if (!abierta) EditorSceneManager.CloseScene(s, true);
            }

            Scene hub = Abrir("Hub", out bool hubAbierta);
            bool ya = false;
            foreach (GameObject r in hub.GetRootGameObjects()) if (r.GetComponentInChildren<PlayerHud>(true) != null) ya = true;
            if (!ya)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Hud);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hub);
                var hud = go.GetComponentInChildren<PlayerHud>(true);
                var so = new SerializedObject(hud);
                so.FindProperty("_soloInventario").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(hub);
                Debug.Log("[Escenas] Hub: HUD de inventario añadido.");
            }
            else Debug.Log("[Escenas] Hub: ya tenía el HUD del jugador.");
            if (!hubAbierta) EditorSceneManager.CloseScene(hub, true);
        }

        private static Scene Abrir(string nombre, out bool yaAbierta)
        {
            Scene s = SceneManager.GetSceneByPath(Escenas + nombre + ".unity");
            yaAbierta = s.IsValid() && s.isLoaded;
            return yaAbierta ? s : EditorSceneManager.OpenScene(Escenas + nombre + ".unity", OpenSceneMode.Additive);
        }
    }
}
