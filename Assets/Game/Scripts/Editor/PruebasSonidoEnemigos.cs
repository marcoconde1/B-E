using Game.Audio;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Lista, en Play, qué sonido usará cada enemigo y jefe de la escena (golpe / muerte / ataque).</summary>
    public static class PruebasSonidoEnemigos
    {
        [MenuItem("Blood and Essence/Audio/Sonidos de los enemigos (en Play)")]
        private static void Listar()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Audio] Entra en Play primero."); return; }
            var sb = new System.Text.StringBuilder("[Audio] Sonidos de los enemigos de la escena:\n");
            int sin = 0;
            foreach (var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))
                sin += Linea(sb, e.gameObject, Sonido.Sfx.GolpeEnemigo, Sonido.Sfx.MuerteEnemigo,
                    e.GetComponent<ExploderEnemy>() != null ? Sonido.Sfx.Explosion : null);
            foreach (var b in Object.FindObjectsByType<BossBase>(FindObjectsInactive.Include))
                sin += Linea(sb, b.gameObject, Sonido.Sfx.GolpeEnemigo, Sonido.Sfx.MuerteJefe, Sonido.Sfx.GolpeJefe);
            sb.Insert(0, $"{sin} sonidos sin archivo. ");
            Debug.Log(sb.ToString());
        }

        private static int Linea(System.Text.StringBuilder sb, GameObject go, string golpe, string muerte, string ataque)
        {
            string g = Sonido.ClaveDeEnemigo(go, "golpe", golpe);
            string m = Sonido.ClaveDeEnemigo(go, "muerte", muerte);
            string a = Sonido.ClaveDeEnemigo(go, "ataque", ataque);
            string al = Sonido.ClaveDeEnemigo(go, "alerta", null);
            sb.AppendLine($"  {go.name} ({Sonido.IdEnemigo(go)}): golpe={g ?? "—"}  muerte={m ?? "—"}  ataque={a ?? "—"}  alerta={al ?? "—"}");
            return (g == null ? 1 : 0) + (m == null ? 1 : 0) + (a == null ? 1 : 0);
        }
    }
}
