using _Scripts.Player;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// El prefab del jugador traía PlayerAttack, PlayerHealth, PlayerCorruption, PlayerPotions, PlayerAbilities y el
    /// SwordHitbox de la espada, pero las zonas ya los añaden en su escena (configurados): quedaban duplicados
    /// (dos ataques, dos vidas, el catálogo de armas vacío...). Los quita del prefab; las armas de la mano se quedan.
    /// </summary>
    public static class LimpiarJugador
    {
        private const string Prefab = "Assets/Game/Prefabs/Player/Main_Character.prefab";

        [MenuItem("Blood and Essence/Jugador/Quitar componentes duplicados del prefab")]
        public static void Limpiar()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Sal de Play Mode para limpiar el prefab."); return; }
            GameObject raiz = PrefabUtility.LoadPrefabContents(Prefab);
            int quitados = 0;
            quitados += Quitar(raiz.GetComponent<PlayerAttack>());
            quitados += Quitar(raiz.GetComponent<PlayerHealth>());
            quitados += Quitar(raiz.GetComponent("PlayerCorruption"));
            quitados += Quitar(raiz.GetComponent("PlayerPotions"));
            quitados += Quitar(raiz.GetComponent("PlayerAbilities"));
            foreach (SwordHitbox h in raiz.GetComponentsInChildren<SwordHitbox>(true))
                if (h.gameObject.name == "Sword") quitados += Quitar(h);
            PrefabUtility.SaveAsPrefabAsset(raiz, Prefab);
            PrefabUtility.UnloadPrefabContents(raiz);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Jugador] {quitados} componentes duplicados quitados del prefab (las escenas ya tienen los suyos).");
        }

        private static int Quitar(Component c)
        {
            if (c == null) return 0;
            Object.DestroyImmediate(c, true);
            return 1;
        }
    }
}
