using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Revisión del proyecto: scripts que faltan, referencias rotas (Missing) y componentes duplicados en
    /// prefabs y escenas del juego. Escribe el informe en Logs/validacion.txt y en la consola.
    /// </summary>
    public static class ValidarProyecto
    {
        [MenuItem("Blood and Essence/Validar proyecto (referencias rotas)")]
        public static void Validar()
        {
            var sb = new StringBuilder();
            int problemas = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try { problemas += Revisar(root, path, sb); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var go in scene.GetRootGameObjects()) problemas += Revisar(go, path, sb);
            }

            sb.Insert(0, $"Validación: {problemas} problema(s)\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/validacion.txt", sb.ToString());
            Debug.Log("[Validar] " + sb);
        }

        private static int Revisar(GameObject root, string origen, StringBuilder sb)
        {
            int n = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string ruta = Ruta(t);
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missing > 0) { sb.AppendLine($"{origen} | {ruta}: {missing} script(s) que faltan"); n++; }

                var tipos = new Dictionary<System.Type, int>();
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    if (c is MonoBehaviour) tipos[c.GetType()] = tipos.TryGetValue(c.GetType(), out int k) ? k + 1 : 1;

                    var so = new SerializedObject(c);
                    var it = so.GetIterator();
                    while (it.NextVisible(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (it.objectReferenceValue == null && !it.objectReferenceEntityIdValue.Equals(default(EntityId)))
                        {
                            sb.AppendLine($"{origen} | {ruta} | {c.GetType().Name}.{it.propertyPath}: referencia rota (Missing)");
                            n++;
                        }
                    }
                }
                foreach (var kv in tipos.Where(kv => kv.Value > 1))
                {
                    sb.AppendLine($"{origen} | {ruta}: {kv.Key.Name} repetido ×{kv.Value}");
                    n++;
                }
            }
            return n;
        }

        private static string Ruta(Transform t) => t.parent == null ? t.name : Ruta(t.parent) + "/" + t.name;
    }
}
