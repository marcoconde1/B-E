using TGFramework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Audio
{
    /// <summary>
    /// Música y efectos del juego, sobre el AudioSystem de TGFramework.
    ///
    /// Cómo poner audio (no hace falta tocar código):
    ///   1. Mete los archivos en Assets/Game/Audio/Musica y Assets/Game/Audio/Sfx, con el nombre de su clave
    ///      (por ejemplo "zona1.mp3", "salto.wav"). Las claves están abajo, en Musica.* y Sfx.*.
    ///   2. Menú Blood and Essence → Audio → Preparar audio. Rellena la base de datos con los archivos encontrados.
    /// Lo que no tenga archivo simplemente no suena.
    ///
    /// El AudioSystem se crea solo al arrancar (Resources/Audio/AudioSystem) y la música cambia sola con la escena
    /// y con los jefes. Los volúmenes salen de Opciones (GameSettings).
    /// </summary>
    public static class Sonido
    {
        public const string ColeccionMusica = "Musica";
        public const string ColeccionSfx = "Sfx";

        /// <summary>
        /// Claves de música. La del menú suena también en la historia, en el Hub y al vencer a un jefe.
        /// </summary>
        public static class Musica
        {
            public const string Menu = "menu";
            public const string Zona1 = "zona1";
            public const string Zona2 = "zona2";
            public const string Jefe = "jefe";
            public static readonly string[] Todas = { Menu, Zona1, Zona2, Jefe };
        }

        /// <summary>Claves de efectos.</summary>
        public static class Sfx
        {
            public const string Ataque = "ataque";
            public const string AtaqueFuerte = "ataque_fuerte";
            public const string GolpeEnemigo = "golpe_enemigo";
            public const string Bloqueo = "bloqueo";
            public const string MuerteEnemigo = "muerte_enemigo";
            public const string Explosion = "explosion";
            public const string DanoJugador = "dano_jugador";
            public const string MuerteJugador = "muerte_jugador";
            public const string Salto = "salto";
            public const string Dash = "dash";
            public const string Cristal = "cristal";
            public const string Esencia = "esencia";
            public const string Pocion = "pocion";
            public const string Habilidad = "habilidad";
            public const string GolpeJefe = "golpe_jefe";
            public const string MuerteJefe = "muerte_jefe";
            public const string Compra = "compra";
            public static readonly string[] Todas =
            {
                Ataque, AtaqueFuerte, GolpeEnemigo, Bloqueo, MuerteEnemigo, Explosion, DanoJugador, MuerteJugador,
                Salto, Dash, Cristal, Esencia, Pocion, Habilidad, GolpeJefe, MuerteJefe, Compra,
            };
        }

        private static string musicaActual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Iniciar()
        {
            musicaActual = null;
            if (AudioSystem.Instance == null)
            {
                var prefab = Resources.Load<GameObject>("Audio/AudioSystem");
                if (prefab != null) Object.Instantiate(prefab).name = "AudioSystem";
            }
            SceneManager.sceneLoaded -= AlCargarEscena;
            SceneManager.sceneLoaded += AlCargarEscena;
            PausaEntrePistas.Crear(); // silencio de unos segundos al acabar cada vuelta de la música
        }

        /// <summary>
        /// Música de la primera escena. sceneLoaded no siempre avisa de la escena con la que arranca el juego
        /// (en el editor, con "Enter Play Mode Options" sin recargar el dominio), así que se pide aquí también.
        /// Si ya la pidió AlCargarEscena, no se repite (PonerMusica ignora la misma clave).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MusicaInicial()
        {
            AsegurarOyente();
            PonerMusica(MusicaDeEscena(SceneManager.GetActiveScene().name));
        }

        private static void AlCargarEscena(Scene escena, LoadSceneMode modo)
        {
            if (modo != LoadSceneMode.Single) return;
            AsegurarOyente();
            PonerMusica(MusicaDeEscena(escena.name));
        }

        /// <summary>Sin AudioListener no se oye nada: si la escena no tiene, se le pone a su cámara.</summary>
        private static void AsegurarOyente()
        {
            if (Object.FindAnyObjectByType<AudioListener>() != null) return;
            Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam != null) cam.gameObject.AddComponent<AudioListener>();
            else Debug.LogWarning("[Audio] La escena no tiene cámara ni AudioListener: no se oirá nada.");
        }

        /// <summary>Qué música suena en cada escena (por nombre de escena).</summary>
        public static string MusicaDeEscena(string escena)
        {
            string n = escena.ToLowerInvariant().Replace(" ", "");
            // Menú, historia y Hub comparten la música del menú (no se corta al pasar de una a otra).
            if (n.Contains("menu") || n.Contains("historia") || n.Contains("hub")) return Musica.Menu;
            // Zona 2 con su música; si aún no tiene archivo, suena la de la Zona 1.
            if (n.Contains("zona2")) return ExisteMusica(Musica.Zona2) ? Musica.Zona2 : Musica.Zona1;
            return Musica.Zona1; // Zona 1, DemoScene y cualquier nivel
        }

        /// <summary>Cambia la música con un fundido. Si es la misma que suena, no la reinicia; si no hay archivo, la apaga.</summary>
        public static void PonerMusica(string clave, float fundido = 1f)
        {
            if (clave == musicaActual) return;
            musicaActual = clave;
            if (Hay(ColeccionMusica, clave)) AudioSystem.PlayMusic(ColeccionMusica, clave, fundido);
            else AudioSystem.StopMusic(fundido);
        }

        /// <summary>Vuelve a la música de la escena actual (por ejemplo, al acabar un jefe).</summary>
        public static void MusicaDeLaEscena(float fundido = 1.5f) =>
            PonerMusica(MusicaDeEscena(SceneManager.GetActiveScene().name), fundido);

        /// <summary>Reproduce un efecto (claves en Sonido.Sfx). Sin archivo no hace nada.</summary>
        public static void Efecto(string clave) => AudioSystem.PlaySFX(ColeccionSfx, clave);

        private static AudioClipDataModel baseDatos;

        /// <summary>¿Hay archivo para esta música?</summary>
        public static bool ExisteMusica(string clave) => Hay(ColeccionMusica, clave);

        private static bool Hay(string coleccion, string clave)
        {
            if (baseDatos == null) baseDatos = Resources.Load<AudioClipDataModel>("Audio/AudioDatabase");
            if (baseDatos == null || baseDatos.Collections == null) return false;
            foreach (var c in baseDatos.Collections)
                if (c != null && c.CollectionName == coleccion && c.Clips != null)
                    foreach (var e in c.Clips)
                        if (e != null && e.Key == clave && e.Clip != null) return true;
            return false;
        }
    }
}
