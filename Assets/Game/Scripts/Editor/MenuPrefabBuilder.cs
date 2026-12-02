using System.IO;
using Game.MainMenu;
using Game.Progress;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Menú "Blood and Essence > Crear menús de Opciones y Pausa".
    /// Configura los sprites de UI y crea los prefabs MenuOpciones y MenuPausa en Assets/Game/Prefabs/UI.
    /// Se puede volver a ejecutar las veces que haga falta: reemplaza los prefabs.
    /// </summary>
    public static class MenuPrefabBuilder
    {
        private const string UiSpritesFolder = "Assets/Game/Sprites/UI/Menus";
        private const string FontsFolder = "Assets/Game/Fonts";
        private const string PrefabsFolder = "Assets/Game/Prefabs/UI";
        private const string CatalogPath = "Assets/Game/Data/CatalogoTienda.asset";
        private const float LabelSize = 8f; // tamaño del texto en píxeles del juego (ajústalo a tu fuente)

        private static readonly Color Bone = new Color32(0xec, 0xe0, 0xcc, 0xff);
        private static readonly Color BoneDark = new Color32(0x8a, 0x7f, 0x78, 0xff);
        private static readonly Color Essence = new Color32(0xb0, 0x6a, 0xd0, 0xff);
        private static readonly Color Line = new Color32(0x31, 0x14, 0x1d, 0xff);

        private static TMP_FontAsset _font;
        private static int _uiLayer;

        [MenuItem("Blood and Essence/Crear menús de Opciones y Pausa")]
        public static void BuildAll()
        {
            ConfigureSprites();

            _uiLayer = LayerMask.NameToLayer("UI");
            _font = FindFont();

            EnsureFolder(PrefabsFolder);

            GameObject optionsPrefab = BuildOptionsPrefab();
            if (optionsPrefab == null) return;

            GameObject pausePrefab = BuildPausePrefab(optionsPrefab);
            if (pausePrefab == null) return;

            GameObject shopPrefab = BuildShopPrefab(EnsureCatalog());
            if (shopPrefab == null) return;

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(shopPrefab);
            Debug.Log($"Menús creados en {PrefabsFolder}: MenuOpciones, MenuPausa y MenuTienda.");
        }

        [MenuItem("Blood and Essence/Crear solo el menú de Tienda")]
        public static void BuildShopOnly()
        {
            ConfigureSprites();
            _uiLayer = LayerMask.NameToLayer("UI");
            _font = FindFont();
            EnsureFolder(PrefabsFolder);

            GameObject shopPrefab = BuildShopPrefab(EnsureCatalog());
            if (shopPrefab == null) return;

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(shopPrefab);
            Debug.Log($"Tienda creada en {PrefabsFolder}/MenuTienda.prefab");
        }

        [MenuItem("Blood and Essence/Pruebas/Dar 10 Esencias")]
        public static void GiveEssences()
        {
            PlayerProgress.AddEssences(10);
            Debug.Log($"Esencias: {PlayerProgress.Essences}");
        }

        [MenuItem("Blood and Essence/Pruebas/Borrar progreso de la tienda")]
        public static void ResetProgress()
        {
            PlayerProgress.ResetAll(AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath));
            Debug.Log("Progreso de la tienda borrado (Esencias a 0 y nada comprado).");
        }

        // ------------------------------------------------------------------ sprites

        private static void ConfigureSprites()
        {
            if (!AssetDatabase.IsValidFolder(UiSpritesFolder))
            {
                Debug.LogError($"No existe la carpeta {UiSpritesFolder}. Copia ahí los PNG de UI.");
                return;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiSpritesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                string file = Path.GetFileNameWithoutExtension(path);
                // Bordes para los sprites que se estiran (9-slice)
                Vector4 border = Vector4.zero;
                if (file == "ui_marco") border = new Vector4(4, 4, 4, 4);
                else if (file == "ui_slider_fondo") border = new Vector4(2, 2, 2, 2);
                else if (file == "ui_slider_relleno") border = new Vector4(1, 1, 1, 1);

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.spriteBorder = border;
                importer.SaveAndReimport();
            }
        }

        private static Sprite LoadSprite(string fileName)
        {
            string direct = $"{UiSpritesFolder}/{fileName}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(direct);
            if (sprite != null) return sprite;

            // Si no está en la carpeta de UI (por ejemplo los del menú principal), lo buscamos en Assets/Game.
            foreach (string guid in AssetDatabase.FindAssets(fileName + " t:Sprite", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == fileName)
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            Debug.LogError($"No se encontró el sprite '{fileName}'. ¿Está importado como Sprite dentro de Assets/Game?");
            return null;
        }

        private static TMP_FontAsset FindFont()
        {
            if (AssetDatabase.IsValidFolder(FontsFolder))
            {
                string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontsFolder });
                if (guids.Length > 0)
                    return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            Debug.LogWarning("No hay Font Asset de TextMeshPro en Assets/Game/Fonts: se usará la fuente por defecto.");
            return TMP_Settings.defaultFontAsset;
        }

        // ------------------------------------------------------------------ menú de opciones

        private static GameObject BuildOptionsPrefab()
        {
            Sprite frame = LoadSprite("ui_marco");
            Sprite track = LoadSprite("ui_slider_fondo");
            Sprite fill = LoadSprite("ui_slider_relleno");
            Sprite handle = LoadSprite("menu_cursor_cristal");
            Sprite box = LoadSprite("ui_toggle_caja");
            Sprite check = LoadSprite("ui_toggle_marca");
            Sprite title = LoadSprite("menu_titulo_opciones");
            Sprite[] back = LoadButtonSprites("volver");
            if (frame == null || track == null || fill == null || handle == null || box == null || check == null ||
                title == null || back == null)
                return null;

            Canvas canvas = NewCanvas("MenuOpciones", null, 50);
            GameObject root = canvas.gameObject;
            OptionsMenu menu = root.AddComponent<OptionsMenu>();

            RectTransform panel = NewRect("Panel", root.transform);
            Stretch(panel);

            RectTransform dim = NewRect("Oscurecer", panel);
            Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.7f);
            dimImage.raycastTarget = true; // bloquea los clics a lo que hay detrás

            RectTransform marco = NewRect("Marco", panel);
            Place(marco, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(224, 140));
            AddImage(marco, frame, sliced: true);

            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 topLeft = new Vector2(0f, 1f);

            RectTransform titleRect = NewRect("Titulo", marco);
            Place(titleRect, top, topLeft, new Vector2(-Mathf.Floor(title.rect.width / 2f), -8), title.rect.size);
            AddImage(titleRect, title);

            float[] rows = { -34, -52, -70, -88 };
            Slider master = BuildSliderRow(marco, "Fila_VolumenGeneral", "Volumen general", rows[0], track, fill, handle, out TMP_Text masterValue);
            Slider music = BuildSliderRow(marco, "Fila_Musica", "Música", rows[1], track, fill, handle, out TMP_Text musicValue);
            Slider sfx = BuildSliderRow(marco, "Fila_Efectos", "Efectos", rows[2], track, fill, handle, out TMP_Text sfxValue);
            Toggle fullscreen = BuildToggleRow(marco, "Fila_PantallaCompleta", "Pantalla completa", rows[3], box, check);

            Button backButton = BuildSpriteButton(marco, "Btn_Volver", back,
                new Vector2(-Mathf.Floor(back[0].rect.width / 2f), -114), top);

            Chain(master, music, sfx, fullscreen, backButton);

            var so = new SerializedObject(menu);
            so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_masterSlider").objectReferenceValue = master;
            so.FindProperty("_musicSlider").objectReferenceValue = music;
            so.FindProperty("_sfxSlider").objectReferenceValue = sfx;
            so.FindProperty("_fullscreenToggle").objectReferenceValue = fullscreen;
            so.FindProperty("_backButton").objectReferenceValue = backButton;
            so.FindProperty("_masterValue").objectReferenceValue = masterValue;
            so.FindProperty("_musicValue").objectReferenceValue = musicValue;
            so.FindProperty("_sfxValue").objectReferenceValue = sfxValue;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, "MenuOpciones");
        }

        private static Slider BuildSliderRow(RectTransform parent, string name, string label, float y,
            Sprite track, Sprite fill, Sprite handle, out TMP_Text valueText)
        {
            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 topLeft = new Vector2(0f, 1f);

            RectTransform row = NewRect(name, parent);
            Place(row, top, topLeft, new Vector2(-100, y), new Vector2(200, 10));

            TMP_Text labelText = NewText(row, "Texto", label, new Vector2(0, 0), new Vector2(100, 10),
                TextAlignmentOptions.Left, Bone);

            // Deslizador
            RectTransform sliderRect = NewRect("Deslizador", row);
            Place(sliderRect, topLeft, topLeft, new Vector2(106, 0), new Vector2(64, 10));
            Slider slider = sliderRect.gameObject.AddComponent<Slider>();

            RectTransform bg = NewRect("Fondo", sliderRect);
            bg.anchorMin = new Vector2(0f, 0.5f);
            bg.anchorMax = new Vector2(1f, 0.5f);
            bg.pivot = new Vector2(0.5f, 0.5f);
            bg.anchoredPosition = Vector2.zero;
            bg.sizeDelta = new Vector2(0, 5);
            AddImage(bg, track, sliced: true, raycast: true);

            RectTransform fillArea = NewRect("Area_Relleno", sliderRect);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.anchoredPosition = Vector2.zero;
            fillArea.sizeDelta = new Vector2(-2, 3);

            RectTransform fillRect = NewRect("Relleno", fillArea);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;
            AddImage(fillRect, fill, sliced: true);

            RectTransform handleArea = NewRect("Area_Manija", sliderRect);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.sizeDelta = new Vector2(-handle.rect.width, 0);

            RectTransform handleRect = NewRect("Manija", handleArea);
            handleRect.anchorMin = new Vector2(0f, 0.5f);
            handleRect.anchorMax = new Vector2(0f, 0.5f);
            handleRect.sizeDelta = handle.rect.size;
            Image handleImage = AddImage(handleRect, handle, raycast: true);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 10;
            slider.wholeNumbers = true;
            slider.value = 10;
            slider.transition = Selectable.Transition.None;

            valueText = NewText(row, "Valor", "100%", new Vector2(174, 0), new Vector2(26, 10),
                TextAlignmentOptions.Right, BoneDark);

            SelectableHighlight highlight = sliderRect.gameObject.AddComponent<SelectableHighlight>();
            highlight.SetTargets(new Graphic[] { labelText });
            return slider;
        }

        private static Toggle BuildToggleRow(RectTransform parent, string name, string label, float y, Sprite box, Sprite check)
        {
            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 topLeft = new Vector2(0f, 1f);

            RectTransform row = NewRect(name, parent);
            Place(row, top, topLeft, new Vector2(-100, y), new Vector2(200, 10));

            TMP_Text labelText = NewText(row, "Texto", label, new Vector2(0, 0), new Vector2(100, 10),
                TextAlignmentOptions.Left, Bone);

            RectTransform toggleRect = NewRect("Casilla", row);
            Place(toggleRect, topLeft, topLeft, new Vector2(106, 0), box.rect.size);
            Image boxImage = AddImage(toggleRect, box, raycast: true);

            RectTransform mark = NewRect("Marca", toggleRect);
            Place(mark, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, check.rect.size);
            Image markImage = AddImage(mark, check);

            Toggle toggle = toggleRect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = markImage;
            toggle.transition = Selectable.Transition.None;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            toggle.isOn = true;

            SelectableHighlight highlight = toggleRect.gameObject.AddComponent<SelectableHighlight>();
            highlight.SetTargets(new Graphic[] { labelText });
            return toggle;
        }

        // ------------------------------------------------------------------ menú de pausa

        private static GameObject BuildPausePrefab(GameObject optionsPrefab)
        {
            Sprite title = LoadSprite("menu_titulo_pausa");
            Sprite cursorSprite = LoadSprite("menu_cursor_cristal");
            Sprite[] resume = LoadButtonSprites("continuar");
            Sprite[] options = LoadButtonSprites("opciones");
            Sprite[] mainMenu = LoadButtonSprites("menu_principal");
            if (title == null || cursorSprite == null || resume == null || options == null || mainMenu == null)
                return null;

            var root = new GameObject("MenuPausa");
            PauseMenu pause = root.AddComponent<PauseMenu>();

            Canvas canvas = NewCanvas("CanvasPausa", root.transform, 40);

            RectTransform panel = NewRect("Panel", canvas.transform);
            Stretch(panel);

            RectTransform dim = NewRect("Oscurecer", panel);
            Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.6f);
            dimImage.raycastTarget = true;

            Vector2 center = new Vector2(0.5f, 0.5f);

            RectTransform titleRect = NewRect("Titulo", panel);
            Place(titleRect, center, new Vector2(0f, 1f), new Vector2(-Mathf.Floor(title.rect.width / 2f), 38), title.rect.size);
            AddImage(titleRect, title);

            // Cursor (cristal) que se mueve al botón seleccionado
            RectTransform cursor = NewRect("Cursor", panel);
            Place(cursor, center, new Vector2(0f, 1f), Vector2.zero, cursorSprite.rect.size);
            AddImage(cursor, cursorSprite);

            Button resumeButton = BuildSpriteButton(panel, "Btn_Continuar", resume,
                new Vector2(-Mathf.Floor(resume[0].rect.width / 2f), 10), center);
            Button optionsButton = BuildSpriteButton(panel, "Btn_Opciones", options,
                new Vector2(-Mathf.Floor(options[0].rect.width / 2f), -8), center);
            Button mainMenuButton = BuildSpriteButton(panel, "Btn_MenuPrincipal", mainMenu,
                new Vector2(-Mathf.Floor(mainMenu[0].rect.width / 2f), -26), center);

            foreach (Button b in new[] { resumeButton, optionsButton, mainMenuButton })
            {
                MenuButton menuButton = b.gameObject.AddComponent<MenuButton>();
                var mbSo = new SerializedObject(menuButton);
                mbSo.FindProperty("_cursor").objectReferenceValue = cursor;
                mbSo.ApplyModifiedPropertiesWithoutUndo();
            }

            Chain(resumeButton, optionsButton, mainMenuButton);

            // El menú de opciones va dentro del prefab de pausa (como prefab anidado).
            var optionsInstance = (GameObject)PrefabUtility.InstantiatePrefab(optionsPrefab);
            optionsInstance.transform.SetParent(root.transform, false);

            var so = new SerializedObject(pause);
            so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_resumeButton").objectReferenceValue = resumeButton;
            so.FindProperty("_optionsButton").objectReferenceValue = optionsButton;
            so.FindProperty("_mainMenuButton").objectReferenceValue = mainMenuButton;
            so.FindProperty("_optionsMenu").objectReferenceValue = optionsInstance.GetComponent<OptionsMenu>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, "MenuPausa");
        }

        // ------------------------------------------------------------------ tienda

        private static ShopCatalog EnsureCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog != null) return catalog; // ya existe: no pisamos lo que hayan editado

            EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));
            catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            catalog.ResetToDesignValues();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Catálogo de la tienda creado en {CatalogPath} con los valores del High Concept.");
            return catalog;
        }

        private static GameObject BuildShopPrefab(ShopCatalog catalog)
        {
            Sprite frame = LoadSprite("ui_marco");
            Sprite title = LoadSprite("menu_titulo_tienda");
            Sprite essence = LoadSprite("ui_icono_esencia");
            Sprite[] buy = LoadButtonSprites("comprar");
            Sprite[] back = LoadButtonSprites("volver");
            if (catalog == null || frame == null || title == null || essence == null || buy == null || back == null)
                return null;

            Vector2 topLeft = new Vector2(0f, 1f);

            Canvas canvas = NewCanvas("MenuTienda", null, 50);
            GameObject root = canvas.gameObject;
            ShopMenu shop = root.AddComponent<ShopMenu>();

            RectTransform panel = NewRect("Panel", root.transform);
            Stretch(panel);

            RectTransform dim = NewRect("Oscurecer", panel);
            Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.75f);
            dimImage.raycastTarget = true;

            RectTransform marco = NewRect("Marco", panel);
            Place(marco, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 224));
            AddImage(marco, frame, sliced: true);

            // Título y contador de Esencias
            RectTransform titleRect = NewRect("Titulo", marco);
            Place(titleRect, topLeft, topLeft, new Vector2(200 - Mathf.Floor(title.rect.width / 2f), -8), title.rect.size);
            AddImage(titleRect, title);

            TMP_Text essencesText = NewText(marco, "Esencias", "0", new Vector2(300, -12), new Vector2(54, 10),
                TextAlignmentOptions.Right, Essence);
            RectTransform essenceIcon = NewRect("IconoEsencia", marco);
            Place(essenceIcon, topLeft, topLeft, new Vector2(356, -13), essence.rect.size);
            AddImage(essenceIcon, essence);

            // Pestañas
            string[] tabNames = { "Mejoras", "Habilidades", "Armas", "Armaduras" };
            float[] tabX = { 12, 60, 130, 168 };
            float[] tabW = { 44, 66, 34, 58 };
            var tabButtons = new Button[tabNames.Length];
            var tabLabels = new TMP_Text[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                TMP_Text label = NewText(marco, "Pestana_" + tabNames[i], tabNames[i], new Vector2(tabX[i], -30),
                    new Vector2(tabW[i], 10), TextAlignmentOptions.Left, BoneDark);
                label.raycastTarget = true; // para poder hacer clic
                Button tab = label.gameObject.AddComponent<Button>();
                tab.targetGraphic = label;
                tab.transition = Selectable.Transition.None;
                tabButtons[i] = tab;
                tabLabels[i] = label;
            }

            NewLine(marco, "LineaPestanas", new Vector2(12, -42), new Vector2(376, 1));
            NewLine(marco, "LineaCentral", new Vector2(214, -48), new Vector2(1, 140));

            // Lista + plantilla de fila
            RectTransform list = NewRect("Lista", marco);
            Place(list, topLeft, topLeft, new Vector2(12, -48), new Vector2(196, 150));

            RectTransform rowRect = NewRect("PlantillaFila", list);
            Place(rowRect, topLeft, topLeft, Vector2.zero, new Vector2(196, 14));
            Image rowHit = rowRect.gameObject.AddComponent<Image>();
            rowHit.color = new Color(0f, 0f, 0f, 0f); // invisible, solo para recibir el ratón
            rowHit.raycastTarget = true;
            Button rowButton = rowRect.gameObject.AddComponent<Button>();
            rowButton.targetGraphic = rowHit;
            rowButton.transition = Selectable.Transition.None;

            TMP_Text rowName = NewText(rowRect, "Nombre", "Nombre", new Vector2(2, -2), new Vector2(120, 10),
                TextAlignmentOptions.Left, Bone);
            TMP_Text rowState = NewText(rowRect, "Estado", "0", new Vector2(106, -2), new Vector2(76, 10),
                TextAlignmentOptions.Right, Bone);
            RectTransform rowIcon = NewRect("IconoEsencia", rowRect);
            Place(rowIcon, topLeft, topLeft, new Vector2(185, -3), essence.rect.size);
            Image rowIconImage = AddImage(rowIcon, essence);

            ShopRow row = rowRect.gameObject.AddComponent<ShopRow>();
            var rowSo = new SerializedObject(row);
            rowSo.FindProperty("_name").objectReferenceValue = rowName;
            rowSo.FindProperty("_state").objectReferenceValue = rowState;
            rowSo.FindProperty("_essenceIcon").objectReferenceValue = rowIconImage;
            rowSo.ApplyModifiedPropertiesWithoutUndo();

            // Detalle
            TMP_Text detailName = NewText(marco, "Detalle_Nombre", "", new Vector2(222, -48), new Vector2(166, 10),
                TextAlignmentOptions.Left, Essence);
            TMP_Text detailDescription = NewText(marco, "Detalle_Descripcion", "", new Vector2(222, -62),
                new Vector2(166, 40), TextAlignmentOptions.TopLeft, Bone, wrap: true);
            TMP_Text detailStats = NewText(marco, "Detalle_Datos", "", new Vector2(222, -104),
                new Vector2(166, 28), TextAlignmentOptions.TopLeft, BoneDark, wrap: true);
            TMP_Text detailCost = NewText(marco, "Detalle_Costo", "", new Vector2(222, -134), new Vector2(166, 10),
                TextAlignmentOptions.Left, Bone);

            Button buyButton = BuildSpriteButton(marco, "Btn_Comprar", buy,
                new Vector2(222 + Mathf.Floor((166 - buy[0].rect.width) / 2f), -150), topLeft);

            TMP_Text message = NewText(marco, "Mensaje", "", new Vector2(222, -170), new Vector2(166, 10),
                TextAlignmentOptions.Center, Bone);

            NewText(marco, "Ayuda", "Q / E: pestañas", new Vector2(12, -206), new Vector2(120, 10),
                TextAlignmentOptions.Left, BoneDark);

            Button backButton = BuildSpriteButton(marco, "Btn_Volver", back,
                new Vector2(200 - Mathf.Floor(back[0].rect.width / 2f), -200), topLeft);

            var so = new SerializedObject(shop);
            so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_catalog").objectReferenceValue = catalog;
            SetArray(so.FindProperty("_tabButtons"), tabButtons);
            SetArray(so.FindProperty("_tabLabels"), tabLabels);
            so.FindProperty("_listParent").objectReferenceValue = list;
            so.FindProperty("_rowTemplate").objectReferenceValue = row;
            so.FindProperty("_detailName").objectReferenceValue = detailName;
            so.FindProperty("_detailDescription").objectReferenceValue = detailDescription;
            so.FindProperty("_detailStats").objectReferenceValue = detailStats;
            so.FindProperty("_detailCost").objectReferenceValue = detailCost;
            so.FindProperty("_message").objectReferenceValue = message;
            so.FindProperty("_buyButton").objectReferenceValue = buyButton;
            so.FindProperty("_essencesText").objectReferenceValue = essencesText;
            so.FindProperty("_backButton").objectReferenceValue = backButton;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, "MenuTienda");
        }

        private static void NewLine(RectTransform parent, string name, Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = Line;
            image.raycastTarget = false;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        // ------------------------------------------------------------------ ayudantes

        private static Sprite[] LoadButtonSprites(string name)
        {
            Sprite normal = LoadSprite($"menu_boton_{name}_normal");
            Sprite hover = LoadSprite($"menu_boton_{name}_hover");
            Sprite pressed = LoadSprite($"menu_boton_{name}_pulsado");
            if (normal == null || hover == null || pressed == null) return null;
            return new[] { normal, hover, pressed };
        }

        private static Button BuildSpriteButton(RectTransform parent, string name, Sprite[] sprites, Vector2 position, Vector2 anchor)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, anchor, new Vector2(0f, 1f), position, sprites[0].rect.size);
            Image image = AddImage(rect, sprites[0], raycast: true);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = sprites[1],
                selectedSprite = sprites[1],
                pressedSprite = sprites[2]
            };
            return button;
        }

        private static void Chain(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var nav = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Length) % items.Length],
                    selectOnDown = items[(i + 1) % items.Length]
                };
                items[i].navigation = nav;
            }
        }

        private static Canvas NewCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = _uiLayer;
            if (parent != null) go.transform.SetParent(parent, false);

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = true;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480, 270);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 16;
            return canvas;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = _uiLayer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image AddImage(RectTransform rect, Sprite sprite, bool sliced = false, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = raycast;
            return image;
        }

        private static TMP_Text NewText(RectTransform parent, string name, string text, Vector2 position, Vector2 size,
            TextAlignmentOptions alignment, Color color, bool wrap = false)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size);

            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = LabelSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            string path = $"{PrefabsFolder}/{name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            Object.DestroyImmediate(root);

            if (!success)
            {
                Debug.LogError($"No se pudo guardar {path}");
                return null;
            }
            return prefab;
        }

        private static void EnsureFolder(string folder)
        {
            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
