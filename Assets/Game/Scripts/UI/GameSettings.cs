using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Opciones del juego guardadas en PlayerPrefs. Se cargan y aplican solas al arrancar el juego,
    /// así que funcionan en cualquier escena aunque nunca se abra el menú de opciones.
    /// Usa las mismas claves que el AudioSystem de TGFramework ("MusicVolume" y "SfxVolume").
    /// </summary>
    public static class GameSettings
    {
        private const string KeyMaster = "MasterVolume";
        private const string KeyMusic = "MusicVolume";
        private const string KeySfx = "SfxVolume";
        private const string KeyFullscreen = "Fullscreen";

        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static float SfxVolume { get; private set; } = 1f;
        public static bool Fullscreen { get; private set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadOnStartup()
        {
            MasterVolume = PlayerPrefs.GetFloat(KeyMaster, 1f);
            MusicVolume = PlayerPrefs.GetFloat(KeyMusic, 1f);
            SfxVolume = PlayerPrefs.GetFloat(KeySfx, 1f);
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;

            AudioListener.volume = MasterVolume;

            // Solo forzamos la pantalla completa si el jugador ya la cambió alguna vez.
            if (PlayerPrefs.HasKey(KeyFullscreen))
                Screen.fullScreen = Fullscreen;
        }

        public static void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(KeyMaster, MasterVolume);
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            TGFramework.AudioSystem.SetMusicVolume(MusicVolume); // no hace nada si no hay AudioSystem en escena
        }

        public static void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            TGFramework.AudioSystem.SetSFXVolume(SfxVolume);
        }

        public static void SetFullscreen(bool value)
        {
            Fullscreen = value;
            Screen.fullScreen = value;
            PlayerPrefs.SetInt(KeyFullscreen, value ? 1 : 0);
        }

        /// <summary>Escribe las opciones en disco (se llama al cerrar el menú de opciones).</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }
    }
}
