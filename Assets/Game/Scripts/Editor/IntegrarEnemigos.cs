using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Une el rig/animaciones de los enemigos (prefabs) con el código de combate de Angel:
    /// EnemyHealth, EnemyDamage y EnemyJump pasan a vivir en los prefabs, y se quitan las copias añadidas en la escena.
    /// </summary>
    public static class IntegrarEnemigos
    {
        private const string Carpeta = "Assets/Game/Prefabs/Enemies/";
        private const string Escena = "Assets/Game/Scenes/Zona 1.unity";

        // vida, daño por contacto (0 = sin EnemyDamage), salta paredes
        private static readonly (string prefab, int vida, int contacto, bool salta)[] Enemigos =
        {
            // Valores del High Concept (Notion): vida y daño de cada enemigo de la Zona 1.
            ("Enemy_Miron", 20, 10, true),
            ("Enemy_Oyente", 25, 12, true),
            ("Enemy_MagoExplosivo", 15, 0, true),
            ("Enemy_Centinela", 40, 15, true),
        };

        [MenuItem("Blood and Essence/Enemigos/Integrar código de combate (vida, daño, salto)")]
        public static void Integrar()
        {
            IntegrarPrefabs();
            LimpiarEscena();
            AssetDatabase.SaveAssets();
            Debug.Log("[IntegrarEnemigos] listo");
        }

        /// <summary>Solo quita de la escena los componentes repetidos (no toca los prefabs).</summary>
        [MenuItem("Blood and Essence/Enemigos/Quitar componentes repetidos en la Zona 1")]
        public static void SoloLimpiarEscena()
        {
            LimpiarEscena();
        }

        private static void IntegrarPrefabs()
        {
            foreach (var e in Enemigos) IntegrarPrefab(e.prefab, e.vida, e.contacto, e.salta);
        }

        private static void IntegrarPrefab(string nombre, int vida, int contacto, bool salta)
        {
            string path = Carpeta + nombre + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var health = root.GetComponent<EnemyHealth>() ?? root.AddComponent<EnemyHealth>();
                var so = new SerializedObject(health);
                so.FindProperty("maxHealth").intValue = vida;
                so.ApplyModifiedPropertiesWithoutUndo();

                var damage = root.GetComponent<EnemyDamage>();
                if (contacto > 0)
                {
                    if (damage == null) damage = root.AddComponent<EnemyDamage>();
                    so = new SerializedObject(damage);
                    so.FindProperty("contactDamage").intValue = contacto;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else if (damage != null) Object.DestroyImmediate(damage, true);

                if (salta)
                {
                    var jump = root.GetComponent<EnemyJump>() ?? root.AddComponent<EnemyJump>();
                    Transform ground = Hijo(root, "GroundCheck", 0);
                    Transform wall = Hijo(root, "WallCheck", 1);
                    so = new SerializedObject(jump);
                    so.FindProperty("jumpForce").floatValue = 10f;
                    so.FindProperty("jumpCooldown").floatValue = 0.5f;
                    so.FindProperty("groundCheck").objectReferenceValue = ground;
                    so.FindProperty("groundCheckRadius").floatValue = 0.15f;
                    so.FindProperty("wallCheck").objectReferenceValue = wall;
                    so.FindProperty("wallCheckDistance").floatValue = 0.4f;
                    so.FindProperty("groundLayer").intValue = 1 << LayerMask.NameToLayer("Ground");
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                var cols = root.GetComponents<Collider2D>();
                var hijos = root.GetComponentsInChildren<Collider2D>().Where(c => c.gameObject != root).ToArray();
                Debug.Log($"[IntegrarEnemigos] {nombre}: vida {vida}, contacto {contacto}, colliders raíz {cols.Length} " +
                          $"({string.Join(",", cols.Select(c => c.GetType().Name + (c.isTrigger ? "(trigger)" : "")))}), " +
                          $"colliders hijos {hijos.Length}, capa {LayerMask.LayerToName(root.layer)}");

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Busca el hijo directo; si no existe lo crea en los pies (0) o delante a media altura baja (1).</summary>
        private static Transform Hijo(GameObject root, string nombre, int tipo)
        {
            var t = root.transform.Find(nombre);
            if (t != null) return t;

            var go = new GameObject(nombre);
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);

            Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.5f);
            var col = root.GetComponent<Collider2D>();
            if (col != null)
            {
                Vector2 off = col.offset;
                Vector2 size = col is BoxCollider2D bc ? bc.size
                             : col is CapsuleCollider2D cc ? cc.size
                             : Vector2.one * ((col as CircleCollider2D)?.radius * 2f ?? 0.5f);
                b = new Bounds(off, size);
            }
            go.transform.localPosition = tipo == 0
                ? new Vector3(b.center.x, b.min.y, 0f)
                : new Vector3(b.max.x + PixelArt.Px(2f), b.min.y + PixelArt.Px(8f), 0f);
            Debug.Log($"[IntegrarEnemigos] creado {root.name}/{nombre} en {go.transform.localPosition}");
            return go.transform;
        }

        /// <summary>Si la copia de la escena tenía puntos de patrulla colocados en la sala, los pasa a la del prefab.</summary>
        private static void CopiarPuntosDePatrulla(Component duplicado, GameObject inst)
        {
            if (!(duplicado is PatrolEnemy)) return;
            var origen = new SerializedObject(duplicado);
            var destino = inst.GetComponents<PatrolEnemy>().FirstOrDefault(p => p != duplicado);
            if (destino == null) return;
            var so = new SerializedObject(destino);
            foreach (string campo in new[] { "pointA", "pointB" })
            {
                var valor = origen.FindProperty(campo).objectReferenceValue;
                if (valor != null) so.FindProperty(campo).objectReferenceValue = valor;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[IntegrarEnemigos] {inst.name}: puntos de patrulla de la escena pasados a la IA del prefab");
        }

        private static void LimpiarEscena()
        {
            var scene = EditorSceneManager.OpenScene(Escena, OpenSceneMode.Single);
            int quitados = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var inst in go.GetComponentsInChildren<Transform>(true)
                             .Select(t => t.gameObject)
                             .Where(PrefabUtility.IsOutermostPrefabInstanceRoot))
                {
                    // Componentes añadidos en la escena que ya vienen en el prefab (código de combate de Angel,
                    // IA antigua duplicada...): dos copias moverían y atacarían a la vez.
                    var added = PrefabUtility.GetAddedComponents(inst)
                        .Where(a => a.instanceComponent is MonoBehaviour mb &&
                                    inst.GetComponents(mb.GetType()).Length > 1)
                        .ToList();
                    // Física añadida en la escena a un enemigo (Rigidbody2D repetido, colliders de la escala
                    // antigua que sobresalen por debajo de los pies y lo dejan flotando): manda la del prefab.
                    if (inst.layer == LayerMask.NameToLayer("Enemy"))
                        added.AddRange(PrefabUtility.GetAddedComponents(inst)
                            .Where(a => a.instanceComponent is Rigidbody2D ||
                                        (a.instanceComponent is Collider2D c && !c.isTrigger)));
                    foreach (var a in added)
                        CopiarPuntosDePatrulla(a.instanceComponent, inst);
                    foreach (var a in added)
                    {
                        Debug.Log($"[IntegrarEnemigos] quitado de escena: {inst.name}.{a.instanceComponent.GetType().Name}");
                        a.Revert(InteractionMode.AutomatedAction);
                        quitados++;
                    }
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[IntegrarEnemigos] escena: {quitados} componentes duplicados quitados");
        }
    }
}
