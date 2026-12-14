using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Escenas → Añadir más enemigos (Zona 1 y 2): junto a cada enemigo común pone otro igual
    /// (mismo prefab, mismos ajustes y su patrulla), a unas casillas a un lado, solo si allí hay suelo a la misma
    /// altura, no hay pared en medio, no hay otro enemigo ni pinchos cerca y no cae en la sala de un jefe.
    /// Los nuevos se llaman "… (extra)". Si una escena ya tiene extras, no añade más (se puede repetir sin duplicar).
    /// Menú "Quitar los enemigos extra" para deshacerlo.
    /// </summary>
    public static class MasEnemigos
    {
        private const string Escenas = "Assets/Game/Scenes/";
        private const string Extra = " (extra)";
        private static readonly float[] Desplazamientos = { 2.5f, -2.5f, 3.5f, -3.5f, 1.8f, -1.8f };
        private const float DistanciaMinima = 1.6f;

        [MenuItem("Blood and Essence/Escenas/Añadir más enemigos (Zona 1 y 2)")]
        public static void Anadir() => Recorrer(true);

        [MenuItem("Blood and Essence/Escenas/Quitar los enemigos extra (Zona 1 y 2)")]
        public static void Quitar() => Recorrer(false);

        private static void Recorrer(bool anadir)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Enemigos] Sal de Play primero."); return; }
            foreach (string zona in new[] { "Zona 1", "Zona 2" })
            {
                string ruta = Escenas + zona + ".unity";
                Scene s = SceneManager.GetSceneByPath(ruta);
                bool yaAbierta = s.IsValid() && s.isLoaded;
                if (!yaAbierta) s = EditorSceneManager.OpenScene(ruta, OpenSceneMode.Additive);
                string resumen = anadir ? AnadirEn(s) : QuitarEn(s);
                EditorSceneManager.SaveScene(s);
                Debug.Log($"[Enemigos] {zona}: {resumen}");
                if (!yaAbierta) EditorSceneManager.CloseScene(s, true);
            }
        }

        private static string QuitarEn(Scene s)
        {
            int n = 0;
            foreach (EnemyHealth e in Enemigos(s))
                if (e.gameObject.name.EndsWith(Extra)) { Object.DestroyImmediate(e.gameObject); n++; }
            return $"{n} enemigos extra quitados.";
        }

        private static string AnadirEn(Scene s)
        {
            List<EnemyHealth> enemigos = Enemigos(s);
            foreach (EnemyHealth e in enemigos)
                if (e.gameObject.name.EndsWith(Extra)) return "ya tenía enemigos extra, no se añaden más.";

            Physics2D.SyncTransforms();
            var arenas = new List<Bounds>();
            var pinchos = new List<Bounds>();
            foreach (GameObject r in s.GetRootGameObjects())
            {
                foreach (BossArena a in r.GetComponentsInChildren<BossArena>(true))
                    arenas.Add(a.GetComponent<BoxCollider2D>().bounds);
                foreach (Collider2D c in r.GetComponentsInChildren<Collider2D>(true))
                    if (c.name.ToLowerInvariant().Contains("pincho") || c.transform.parent != null && c.transform.parent.name.ToLowerInvariant().Contains("pincho"))
                        pinchos.Add(c.bounds);
            }
            var ocupados = new List<Vector2>();
            foreach (EnemyHealth e in enemigos) ocupados.Add(e.transform.position);

            int puestos = 0, sinSitio = 0;
            foreach (EnemyHealth e in enemigos)
            {
                Vector2 origen = e.transform.position;
                float? sueloOrigen = Suelo(origen);
                if (sueloOrigen == null) { sinSitio++; continue; }

                Vector2? sitio = null;
                foreach (float dx in Desplazamientos)
                {
                    Vector2 p = new Vector2(origen.x + dx, origen.y);
                    float? suelo = Suelo(p);
                    if (suelo == null || Mathf.Abs(suelo.Value - sueloOrigen.Value) > 0.15f) continue; // otra altura o vacío
                    if (HayPared(origen, p)) continue;
                    if (Dentro(arenas, p, 1.5f) || Dentro(pinchos, p, 1.2f)) continue;
                    bool cerca = false;
                    foreach (Vector2 o in ocupados) if (Vector2.Distance(o, p) < DistanciaMinima) { cerca = true; break; }
                    if (cerca) continue;
                    sitio = new Vector2(p.x, origen.y);
                    break;
                }
                if (sitio == null) { sinSitio++; continue; }

                GameObject copia = Duplicar(e.gameObject);
                if (copia == null) { sinSitio++; continue; }
                copia.transform.position = new Vector3(sitio.Value.x, sitio.Value.y, e.transform.position.z);
                copia.name = e.gameObject.name + Extra;
                ocupados.Add(sitio.Value);
                Physics2D.SyncTransforms();
                puestos++;
            }
            EditorSceneManager.MarkSceneDirty(s);
            return $"{puestos} enemigos añadidos ({sinSitio} sin sitio cerca).";
        }

        private static List<EnemyHealth> Enemigos(Scene s)
        {
            var lista = new List<EnemyHealth>();
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (EnemyHealth e in r.GetComponentsInChildren<EnemyHealth>(true))
                    if (e.GetComponentInParent<BossBase>() == null && PrefabUtility.IsOutermostPrefabInstanceRoot(e.gameObject))
                        lista.Add(e);
            return lista;
        }

        /// <summary>Copia de la instancia con sus cambios sobre el prefab (vida, patrulla, etc.), en el mismo padre.</summary>
        private static GameObject Duplicar(GameObject original)
        {
            GameObject fuente = PrefabUtility.GetCorrespondingObjectFromSource(original);
            if (fuente == null) return null;
            var copia = (GameObject)PrefabUtility.InstantiatePrefab(fuente, original.transform.parent);
            if (copia.scene != original.scene) SceneManager.MoveGameObjectToScene(copia, original.scene);
            PrefabUtility.SetPropertyModifications(copia, PrefabUtility.GetPropertyModifications(original));
            copia.transform.SetSiblingIndex(original.transform.GetSiblingIndex() + 1);
            return copia;
        }

        /// <summary>Altura del suelo justo debajo de p (o null si no hay suelo cerca).</summary>
        private static float? Suelo(Vector2 p)
        {
            foreach (RaycastHit2D h in Physics2D.RaycastAll(p + Vector2.up * 0.6f, Vector2.down, 1.6f))
                if (EsSolido(h.collider)) return h.point.y;
            return null;
        }

        private static bool HayPared(Vector2 a, Vector2 b)
        {
            Vector2 alto = Vector2.up * 0.6f;
            foreach (RaycastHit2D h in Physics2D.LinecastAll(a + alto, b + alto))
                if (EsSolido(h.collider)) return true;
            return false;
        }

        private static bool EsSolido(Collider2D c) =>
            c != null && !c.isTrigger && c.GetComponentInParent<EnemyHealth>() == null &&
            c.GetComponentInParent<BossBase>() == null && c.GetComponentInParent<_Scripts.Player.PlayerMovement>() == null;

        private static bool Dentro(List<Bounds> zonas, Vector2 p, float margen)
        {
            foreach (Bounds b in zonas)
                if (p.x > b.min.x - margen && p.x < b.max.x + margen && p.y > b.min.y - margen && p.y < b.max.y + margen) return true;
            return false;
        }
    }
}
