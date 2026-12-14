using System.Collections.Generic;
using System.IO;
using Game.Audio;
using TGFramework;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Blood and Essence → Audio → Preparar audio:
    ///   - Crea Assets/Game/Audio/Musica y Assets/Game/Audio/Sfx (ahí van tus archivos).
    ///   - Crea o actualiza Resources/Audio/AudioDatabase con todas las claves de Sonido.Musica y Sonido.Sfx,
    ///     y asigna cada archivo cuyo nombre sea su clave ("zona1.mp3" → música zona1, "salto.wav" → efecto salto).
    ///   - Copia el prefab AudioSystem de TGFramework a Resources/Audio (se crea solo al jugar).
    /// Puedes volver a ejecutarlo cada vez que añadas archivos. También puedes asignarlos a mano en el AudioDatabase.
    /// </summary>
    public static class PrepararAudio
    {
        private const string CarpetaMusica = "Assets/Game/Audio/Musica";
        private const string CarpetaSfx = "Assets/Game/Audio/Sfx";
        private const string CarpetaResources = "Assets/Game/Resources/Audio";
        private const string RutaBase = CarpetaResources + "/AudioDatabase.asset";
        private const string RutaSistema = CarpetaResources + "/AudioSystem.prefab";
        private const string PrefabTG = "Assets/TGFramework/Audio/Prefabs/AudioSystem.prefab";

        [MenuItem("Blood and Essence/Audio/Preparar audio")]
        public static void Preparar() => Preparar(true);

        /// <summary>
        /// Se ejecuta solo al añadir, quitar o renombrar archivos en Assets/Game/Audio: así basta con soltar el
        /// archivo en la carpeta (no hace falta acordarse de "Preparar audio").
        /// </summary>
        private class AlCambiarAudio : AssetPostprocessor
        {
            private static bool pendiente;

            private static void OnPostprocessAllAssets(string[] importados, string[] borrados, string[] movidos, string[] desde)
            {
                bool toca = false;
                foreach (var lista in new[] { importados, borrados, movidos, desde })
                    foreach (string r in lista)
                        if (r.StartsWith(CarpetaMusica + "/") || r.StartsWith(CarpetaSfx + "/")) toca = true;
                if (!toca || pendiente) return;
                pendiente = true;
                EditorApplication.delayCall += () => { pendiente = false; Preparar(false); };
            }
        }

        /// <summary>
        /// Al recompilar: si el código tiene claves nuevas que aún no están en el AudioDatabase (p. ej. se añadieron los
        /// archivos antes de compilar el código que los usa), lo rellena. Sin esto esos sonidos no suenan.
        /// </summary>
        [UnityEditor.Callbacks.DidReloadScripts]
        private static void AlRecompilar()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var db = AssetDatabase.LoadAssetAtPath<AudioClipDataModel>(RutaBase);
                if (db == null || db.Collections == null || FaltanClaves(db, Sonido.ColeccionSfx, Sonido.Sfx.Todas) ||
                    FaltanClaves(db, Sonido.ColeccionMusica, Sonido.Musica.Todas))
                    Preparar(false);
            };
        }

        private static bool FaltanClaves(AudioClipDataModel db, string coleccion, string[] claves)
        {
            var col = db.Collections.Find(c => c != null && c.CollectionName == coleccion);
            if (col == null || col.Clips == null) return true;
            foreach (string clave in claves)
                if (!col.Clips.Exists(x => x != null && x.Key == clave)) return true;
            return false;
        }

        private static void Preparar(bool seleccionar)
        {
            Carpeta(CarpetaMusica); Carpeta(CarpetaSfx); Carpeta(CarpetaResources);

            var db = AssetDatabase.LoadAssetAtPath<AudioClipDataModel>(RutaBase);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<AudioClipDataModel>();
                AssetDatabase.CreateAsset(db, RutaBase);
            }
            if (db.Collections == null) db.Collections = new List<AudioClipDataModel.AudioCollection>();

            int musica = Rellenar(db, Sonido.ColeccionMusica, Sonido.Musica.Todas, CarpetaMusica, out var faltanM);
            int sfx = Rellenar(db, Sonido.ColeccionSfx, Sonido.Sfx.Todas, CarpetaSfx, out var faltanS);
            EditorUtility.SetDirty(db);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaSistema) == null) AssetDatabase.CopyAsset(PrefabTG, RutaSistema);
            var sistema = AssetDatabase.LoadAssetAtPath<GameObject>(RutaSistema);
            var comp = sistema != null ? sistema.GetComponent<AudioSystem>() : null;
            if (comp != null)
            {
                var so = new SerializedObject(comp);
                so.FindProperty("_audioDatabase").objectReferenceValue = db;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sistema);
            }
            AssetDatabase.SaveAssets();

            Debug.Log($"[Audio] Música: {musica}/{Sonido.Musica.Todas.Length} con archivo. Efectos: {sfx}/{Sonido.Sfx.Todas.Length}.\n" +
                      $"Música sin archivo (pon \"clave.mp3/.wav/.ogg\" en {CarpetaMusica}): {string.Join(", ", faltanM)}\n" +
                      $"Efectos sin archivo (en {CarpetaSfx}): {string.Join(", ", faltanS)}");
            if (seleccionar) Selection.activeObject = db;
        }

        private static int Rellenar(AudioClipDataModel db, string nombre, string[] claves, string carpeta, out List<string> faltan)
        {
            var col = db.Collections.Find(c => c != null && c.CollectionName == nombre);
            if (col == null)
            {
                col = new AudioClipDataModel.AudioCollection { CollectionName = nombre, Clips = new List<AudioClipDataModel.AudioEntry>() };
                db.Collections.Add(col);
            }
            if (col.Clips == null) col.Clips = new List<AudioClipDataModel.AudioEntry>();

            // Archivos de la carpeta por nombre (sin extensión, en minúsculas).
            var archivos = new Dictionary<string, AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { carpeta }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                archivos[Path.GetFileNameWithoutExtension(ruta).ToLowerInvariant()] = AssetDatabase.LoadAssetAtPath<AudioClip>(ruta);
            }

            int con = 0;
            faltan = new List<string>();
            foreach (string clave in claves)
            {
                var e = col.Clips.Find(x => x != null && x.Key == clave);
                if (e == null) { e = new AudioClipDataModel.AudioEntry { Key = clave }; col.Clips.Add(e); }
                if (archivos.TryGetValue(clave, out var clip)) e.Clip = clip; // si no hay archivo, respeta lo asignado a mano
                if (e.Clip != null) con++; else faltan.Add(clave);
            }
            return con;
        }

        private static void Carpeta(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
            Carpeta(padre);
            AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
        }
    }
}
