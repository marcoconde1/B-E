using System.Reflection;
using TGFramework;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Diagnóstico: escribe en la consola qué está pasando con la música (úsalo en Play).</summary>
    public static class EstadoAudio
    {
        [MenuItem("Blood and Essence/Audio/Estado de la música (en Play)")]
        public static void Mostrar()
        {
            var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string oyentes = "";
            foreach (var l in listeners) oyentes += $" {l.gameObject.name}(activo={l.isActiveAndEnabled})";
            var sis = AudioSystem.Instance;
            string musica = "sin AudioSystem";
            if (sis != null)
            {
                var src = typeof(AudioSystem).GetField("_musicSource", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(sis) as AudioSource;
                musica = src == null ? "AudioSystem sin fuente de música"
                    : $"clip={(src.clip ? src.clip.name : "ninguno")} sonando={src.isPlaying} volumen={src.volume:0.00} " +
                      $"mute={src.mute} activo={src.isActiveAndEnabled} t={src.time:0.0} loop={src.loop} mixer={(src.outputAudioMixerGroup ? src.outputAudioMixerGroup.name : "-")}";
            }
            string pedida = typeof(Game.Audio.Sonido).GetField("musicaActual", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as string;
            musica += $" | Sonido pidió: {(pedida ?? "nada")} (¿existe? {(pedida != null && Game.Audio.Sonido.ExisteMusica(pedida))})";
            Debug.Log($"[Audio] escena={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} timeScale={Time.timeScale} " +
                      $"AudioListener.volume={AudioListener.volume:0.00} pause={AudioListener.pause} oyentes:{oyentes}\n[Audio] música: {musica}");
        }
    }
}
