using System.Reflection;
using TGFramework;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Cuando la pista de música termina, deja unos segundos de silencio y la vuelve a empezar
    /// (en vez del bucle continuo del AudioSystem). Lo crea Sonido al arrancar; vive entre escenas.
    /// Si cambia la música (otra escena, un jefe), la nueva empieza al momento, sin esperar.
    /// </summary>
    public class PausaEntrePistas : MonoBehaviour
    {
        /// <summary>Segundos de silencio entre una vuelta de la pista y la siguiente.</summary>
        public const float Silencio = 15f;

        private static readonly FieldInfo CampoFuente =
            typeof(AudioSystem).GetField("_musicSource", BindingFlags.Instance | BindingFlags.NonPublic);

        private AudioSource fuente;
        private AudioClip enEspera;   // pista que terminó y espera para volver a sonar
        private float reanudarEn;

        public static void Crear()
        {
            if (FindAnyObjectByType<PausaEntrePistas>() != null) return;
            var go = new GameObject("PausaEntrePistas");
            DontDestroyOnLoad(go);
            go.AddComponent<PausaEntrePistas>();
        }

        private void Update()
        {
            if (fuente == null)
            {
                if (AudioSystem.Instance == null || CampoFuente == null) return;
                fuente = CampoFuente.GetValue(AudioSystem.Instance) as AudioSource;
                if (fuente == null) return;
            }

            fuente.loop = false;
            AudioClip clip = fuente.clip;

            if (clip == null || fuente.isPlaying) { enEspera = null; return; } // sin música o sonando

            // La pista terminó: empieza la cuenta del silencio (tiempo real, no le afecta la pausa del juego).
            if (enEspera != clip)
            {
                enEspera = clip;
                reanudarEn = Time.unscaledTime + Silencio;
                return;
            }
            if (Time.unscaledTime < reanudarEn) return;

            enEspera = null;
            fuente.time = 0f;
            fuente.Play();
        }
    }
}
