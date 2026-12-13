using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Story.EditorTools
{
    /// <summary>
    /// Menú "Blood and Essence > Historia > Crear escena Historia".
    /// Crea Assets/Game/Scenes/Historia.unity con la introducción (StoryIntro) y la añade a Build Settings detrás
    /// del MainMenu. No abre ni cambia ninguna otra escena, prefab o script: es independiente del resto del juego.
    /// Si la escena ya existe, la vuelve a crear (los textos que hayas cambiado en el Inspector se pierden).
    /// </summary>
    public static class StorySceneBuilder
    {
        private const string ScenePath = "Assets/Game/Scenes/Historia.unity";
        private const float Width = 480f, Height = 270f;

        // Paleta (guía de UI).
        private static readonly Color Black = new Color32(0x04, 0x02, 0x03, 0xff);
        private static readonly Color Bone = new Color32(0xec, 0xe0, 0xcc, 0xff);   // hueso1
        private static readonly Color Metal = new Color32(0x8a, 0x7f, 0x78, 0xff);  // metal2
        private static readonly Color Blood = new Color32(0xc3, 0x24, 0x3a, 0xff);  // sangre3

        [MenuItem("Blood and Essence/Historia/Crear escena Historia")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de crear la escena Historia.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string previous = SceneManager.GetActiveScene().path;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Historia", "La escena Historia ya existe. ¿Crearla de nuevo?\n" +
                                                        "Se pierden los cambios hechos a mano en ella.", "Crear de nuevo", "Cancelar"))
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cámara con fondo negro.
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>(); // sin él no se oye la música
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Black;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            // Lienzo de 480 × 270 escalado a la pantalla.
            var canvasGo = new GameObject("CanvasHistoria");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            RectTransform screen = Rect("Pantalla", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(Width, Height));

            Image background = Rect("Fondo", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<Image>();
            background.rectTransform.offsetMin = background.rectTransform.offsetMax = Vector2.zero;
            background.color = Black;
            background.raycastTarget = false;

            // Ilustración arriba en el centro.
            Image picture = Rect("Ilustracion", screen, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f),
                new Vector2(200f, 110f)).gameObject.AddComponent<Image>();
            picture.raycastTarget = false;
            picture.enabled = false;

            TMP_FontAsset small = FindFont("BE_Peque");
            TMP_FontAsset big = FindFont("BE_Titulo") ?? small;

            TMP_Text body = Text("Texto", screen, small, 1, Bone, TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(440f, 110f));
            TMP_Text title = Text("Titulo", screen, big, 2, Blood, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 40f));
            title.gameObject.SetActive(false);

            TMP_Text hint = Text("Continuar", screen, small, 1, Metal, TextAlignmentOptions.BottomRight,
                new Vector2(1f, 0f), new Vector2(-10f, 8f), new Vector2(120f, 12f));
            hint.text = "E  CONTINUAR";
            TMP_Text skip = Text("Saltar", screen, small, 1, Metal, TextAlignmentOptions.BottomLeft,
                new Vector2(0f, 0f), new Vector2(10f, 8f), new Vector2(120f, 12f));
            skip.text = "ESC  SALTAR";

            // Transición tramada a pantalla completa, encima de todo.
            Sprite[] dither = DitherFrames();
            Image transition = Rect("Transicion", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<Image>();
            transition.rectTransform.offsetMin = transition.rectTransform.offsetMax = Vector2.zero;
            transition.raycastTarget = false;
            if (dither.Length > 1)
            {
                transition.sprite = dither[dither.Length - 1];
                transition.type = Image.Type.Tiled;
                // 1 píxel del tramado = 1 píxel del lienzo de 480 × 270.
                transition.pixelsPerUnitMultiplier = scaler.referencePixelsPerUnit / dither[0].pixelsPerUnit;
            }
            else
            {
                transition.color = Black;
            }

            // Controlador.
            var controllerGo = new GameObject("Historia");
            StoryIntro intro = controllerGo.AddComponent<StoryIntro>();
            var so = new SerializedObject(intro);
            so.FindProperty("_picture").objectReferenceValue = picture;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_continueHint").objectReferenceValue = hint.gameObject;
            so.FindProperty("_transition").objectReferenceValue = transition;
            SerializedProperty frames = so.FindProperty("_ditherFrames");
            frames.arraySize = dither.Length;
            for (int i = 0; i < dither.Length; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = dither[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();

            if (!string.IsNullOrEmpty(previous) && previous != ScenePath) EditorSceneManager.OpenScene(previous);

            Debug.Log($"Escena Historia creada en {ScenePath} y añadida a Build Settings" +
                      (dither.Length > 1 ? $" (transición tramada: {dither.Length} pasos)." : " (sin sprites de tramado: fundido a negro).") +
                      " Último paso: en la escena MainMenu, en MainMenuController, cambia \"Game Scene Name\" a \"Historia\".");
        }

        // ================================================================== ayudas

        private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Texto en mayúsculas con la fuente pixel, a su tamaño exacto o al doble (scale).</summary>
        private static TMP_Text Text(string name, RectTransform parent, TMP_FontAsset font, int scale, Color color,
            TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = Rect(name, parent, anchor, anchor, position, size);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
                text.fontSize = font.faceInfo.pointSize * scale;
            }
            else
            {
                text.fontSize = 8 * scale;
            }
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = FontStyles.UpperCase; // las fuentes pixel solo tienen mayúsculas
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            text.raycastTarget = false;
            return text;
        }

        private static TMP_FontAsset FindFont(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:TMP_FontAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            }
            Debug.LogWarning($"Historia: no se encontró la fuente {name}; se usa la de TextMeshPro por defecto.");
            return null;
        }

        /// <summary>transicion_tramado_00..16 ordenados.</summary>
        private static Sprite[] DitherFrames()
        {
            var sprites = new List<Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("transicion_tramado t:Sprite"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileNameWithoutExtension(path).StartsWith("transicion_tramado_")) continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) sprites.Add(sprite);
            }
            return sprites.OrderBy(s => s.name).ToArray();
        }

        /// <summary>Añade Historia a Build Settings justo detrás del MainMenu (o al final).</summary>
        private static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath)) return;

            int menu = scenes.FindIndex(s => Path.GetFileNameWithoutExtension(s.path) == "MainMenu");
            var entry = new EditorBuildSettingsScene(ScenePath, true);
            if (menu >= 0) scenes.Insert(menu + 1, entry);
            else scenes.Add(entry);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
