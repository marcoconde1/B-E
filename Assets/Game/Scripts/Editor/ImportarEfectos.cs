using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Ajustes de importación de los efectos (Assets/Game/Audio/Sfx), para que suenen siempre y al instante:
    ///   - Precargados (Preload Audio Data): si no, el primer Play de cada clip lo carga en ese momento y a veces no suena.
    ///   - Descomprimidos al cargar y en ADPCM: sin decodificar en mitad del combate.
    ///   - A 44,1 kHz: los archivos vienen a 96–192 kHz, que solo pesan más.
    /// La música (Audio/Musica) no se toca: va en streaming.
    /// </summary>
    public class ImportarEfectos : AssetPostprocessor
    {
        private const string Carpeta = "Assets/Game/Audio/Sfx/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Carpeta)) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            importer.loadInBackground = false;
            var ajustes = importer.defaultSampleSettings;
            ajustes.loadType = AudioClipLoadType.DecompressOnLoad;
            ajustes.compressionFormat = AudioCompressionFormat.ADPCM;
            ajustes.preloadAudioData = true;
            ajustes.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            ajustes.sampleRateOverride = 44100;
            importer.defaultSampleSettings = ajustes;
        }

        [MenuItem("Blood and Essence/Audio/Reimportar efectos")]
        public static void Reimportar()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { Carpeta.TrimEnd('/') });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string g in guids)
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log($"[Audio] {guids.Length} efectos reimportados (precargados, ADPCM, 44,1 kHz).");
        }
    }
}
