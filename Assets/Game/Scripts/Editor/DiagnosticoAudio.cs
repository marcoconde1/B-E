using System.Collections.Generic;
using System.Text;
using _Scripts.Player;
using Game.Audio;
using TGFramework;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Audio → Diagnóstico: comprueba en Play qué efectos se reproducen de verdad (fuentes de audio
    /// sonando y su clip), por si un sonido "no se oye": falta en el AudioDatabase, el volumen está a 0, etc.
    /// </summary>
    public static class DiagnosticoAudio
    {
        private const string Menu = "Blood and Essence/Audio/Diagnóstico/";

        [MenuItem(Menu + "Daño al jugador (en Play)")]
        public static void Dano()
        {
            if (!EnPlay()) return;
            var j = Object.FindAnyObjectByType<PlayerHealth>();
            if (j == null) { Debug.LogWarning("[Diagnóstico audio] No hay jugador."); return; }
            j.TakeDamage(1, (Vector2)j.transform.position + Vector2.right);
            Informe("Después de TakeDamage", new[] { Sonido.Sfx.DanoJugador });
        }

        [MenuItem(Menu + "Habilidades de los jefes (en Play)")]
        public static void Jefes()
        {
            if (!EnPlay()) return;
            foreach (string clave in Sonido.Sfx.Jefes) Sonido.Jefe(clave);
            Informe("Después de Sonido.Jefe (las 16)", Sonido.Sfx.Jefes);
        }

        [MenuItem(Menu + "Qué suena ahora (en Play)")]
        public static void Ahora()
        {
            if (!EnPlay()) return;
            Informe("Ahora", new string[0]);
        }

        private static void Informe(string titulo, string[] esperadas)
        {
            var sb = new StringBuilder($"[Diagnóstico audio] {titulo}\n");
            var sistema = AudioSystem.Instance;
            sb.AppendLine(sistema == null ? "  ¡No hay AudioSystem!" : $"  Volumen efectos: {sistema.SfxVolume:0.00}  Música: {sistema.MusicVolume:0.00}");
            sb.AppendLine($"  AudioListener.volume: {AudioListener.volume:0.00}  pausa: {AudioListener.pause}  " +
                          $"listeners: {Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length}");

            var db = Resources.Load<AudioClipDataModel>("Audio/AudioDatabase");
            var col = db != null && db.Collections != null ? db.Collections.Find(c => c != null && c.CollectionName == Sonido.ColeccionSfx) : null;
            foreach (string clave in esperadas)
            {
                var e = col != null && col.Clips != null ? col.Clips.Find(x => x != null && x.Key == clave) : null;
                sb.AppendLine($"  {clave}: {(e == null ? "NO está en el AudioDatabase" : e.Clip == null ? "en el AudioDatabase SIN archivo" : "en el AudioDatabase con " + e.Clip.name)}");
            }

            var sonando = new List<string>();
            foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (s.isPlaying && s.clip != null)
                    sonando.Add($"{s.clip.name} (vol {s.volume:0.00}{(s.mute ? ", MUTE" : "")})");
            sb.AppendLine($"  Fuentes sonando ({sonando.Count}): {string.Join(", ", sonando)}");
            Debug.Log(sb.ToString());
        }

        private static bool EnPlay()
        {
            if (EditorApplication.isPlaying) return true;
            Debug.LogWarning("[Diagnóstico audio] Solo funciona en Play.");
            return false;
        }
    }
}
