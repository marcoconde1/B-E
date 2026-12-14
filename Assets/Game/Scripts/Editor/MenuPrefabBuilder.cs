using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Progress;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Menú "Blood and Essence > Crear menús de UI".
    /// Construye, siguiendo las maquetas de arte (UI/Referencia, 480 × 270):
    ///   MenuOpciones, MenuPausa, MenuTienda (Altares), MenuMercader y MenuForja  → Assets/Game/Prefabs/UI
    ///   Tienda_Mercader y Tienda_Forja (para colocar en los niveles)               → Assets/Game/Prefabs/Tiendas
    /// Además configura los sprites (9-slice), crea la fuente pixel BE_Peque desde fuente_peque.fnt
    /// y prepara los catálogos. Se puede volver a ejecutar: reemplaza los prefabs.
    /// Todas las coordenadas son las de las maquetas (x hacia la derecha, y hacia abajo).
    /// </summary>
    public static partial class MenuPrefabBuilder
    {
        private const string UiRoot = "Assets/Game/Sprites/UI";
        private static readonly string[] SpriteFolders = { "Tiendas", "HUD", "Opciones", "Iconos", "Pantallas", "Objetos" };
        private const string FontsFolder = "Assets/Game/Fonts";
        private const string PrefabsFolder = "Assets/Game/Prefabs/UI";
        private const string WorldPrefabsFolder = "Assets/Game/Prefabs/Tiendas";
        private const string CatalogPath = "Assets/Game/Data/CatalogoTienda.asset";
        private const string MerchantCatalogPath = "Assets/Game/Data/CatalogoMercader.asset";

        private const float TextSize = 9f; // = pointSize de BE_Peque: 1 px del arte = 1 unidad del canvas
        private static readonly Color KeyInk = new Color32(0x1c, 0x11, 0x16, 0xff);

        private static TMP_FontAsset _font;
        private static int _uiLayer;

        // ================================================================== menús

        [MenuItem("Blood and Essence/Crear menús de UI (Opciones, Pausa y tiendas)")]
        public static void BuildAll()
        {
            ConfigureSprites();
            _uiLayer = LayerMask.NameToLayer("UI");
            _font = BuildPixelFont("fuente_peque", "BE_Peque");
            BuildPixelFont("fuente_titulo", "BE_Titulo");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;

            ShopCatalog catalog = EnsureCatalog();
            MerchantCatalog merchant = EnsureMerchantCatalog();

            EnsureFolder(PrefabsFolder);
            EnsureFolder(WorldPrefabsFolder);

            GameObject options = BuildOptions();
            if (options == null) return;
            BuildPause(options);
            GameObject altares = BuildAltares(catalog, merchant);
            GameObject merchantMenu = BuildMerchant(merchant, catalog);
            GameObject forge = BuildForge(merchant);
            BuildShopKeeper("Tienda_Mercader", ShopTrigger.Kind.Mercader);
            BuildShopKeeper("Tienda_Forja", ShopTrigger.Kind.Forja);
            BuildShopKeeper("Tienda_Altares", ShopTrigger.Kind.Altares, 4.4f, 2.2f);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(altares);
            Debug.Log("Menús de UI creados: MenuOpciones, MenuPausa, MenuTienda (Altares), MenuMercader y MenuForja " +
                      $"en {PrefabsFolder}; Tienda_Mercader y Tienda_Forja en {WorldPrefabsFolder}." +
                      (merchantMenu == null || forge == null ? " (Hubo errores: revisa la consola.)" : ""));
        }

        [MenuItem("Blood and Essence/Pruebas/Dar 10 Esencias")]
        public static void GiveEssences()
        {
            PlayerProgress.AddEssences(10);
            Debug.Log($"Esencias: {PlayerProgress.Essences}");
        }

        [MenuItem("Blood and Essence/Pruebas/Dar 50 Cristales (en Play)")]
        public static void GiveCrystals()
        {
            RunState.AddCrystals(50);
            Debug.Log($"Cristales: {RunState.Crystals}" +
                      (Application.isPlaying ? "" : " (fuera de Play se pierden al entrar en Play)"));
        }

        [MenuItem("Blood and Essence/Pruebas/Borrar progreso de la tienda")]
        public static void ResetProgress()
        {
            PlayerProgress.ResetAll(AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath));
            Debug.Log("Progreso de la tienda borrado (Esencias a 0, nada comprado ni equipado).");
        }

        // ================================================================== Opciones

        private static GameObject BuildOptions()
        {
            var root = new GameObject("MenuOpciones");
            OptionsMenu menu = root.AddComponent<OptionsMenu>();
            RectTransform screen = NewScreen(root, "CanvasOpciones", 50, out RectTransform panel);

            const int top = 67, left = 111, width = 258, height = 136;
            Img(screen, "Marco", "hud_marco_9slice", left, top, width, height, raycast: true);
            Img(screen, "Titulo", "opc_titulo", 240 - 47, top + 5);
            Img(screen, "Separador", "hud_separador", 125, top + 29, 230, 3);

            Slider master = SliderRow(screen, "Volumen general", top + 35);
            Slider music = SliderRow(screen, "Música", top + 53);
            Slider sfx = SliderRow(screen, "Efectos", top + 71);
            Toggle fullscreen = ToggleRow(screen, "Pantalla completa", top + 89);
            Chain(master, music, sfx, fullscreen);

            KeyHint(screen, "Hint_Cambiar", "E", "Cambiar", left + 10, top + 117, button: false);
            Button back = KeyHint(screen, "Btn_Volver", "Q", "Volver", left + 194, top + 117, button: true).button;

            Bind(menu,
                ("_panel", panel.gameObject),
                ("_masterSlider", master), ("_musicSlider", music), ("_sfxSlider", sfx),
                ("_fullscreenToggle", fullscreen), ("_backButton", back));

            return SavePrefab(root, PrefabsFolder, "MenuOpciones");
        }

        private static (RectTransform bg, GameObject cursor, TMP_Text label) OptionRow(RectTransform screen, string label, int y)
        {
            RectTransform bg = Img(screen, "Fila_" + label, "tienda_fila_seleccionada", 118, y, 244, 16).rectTransform;
            bg.gameObject.SetActive(false);
            Image cursor = Img(screen, "Cursor_" + label, "hud_cursor_seleccion", 116, y - 2, 248, 20);
            cursor.gameObject.SetActive(false);
            TMP_Text text = Txt(screen, "Texto_" + label, label, 125, y + 6, 140);
            return (bg, cursor.gameObject, text);
        }

        private static Slider SliderRow(RectTransform screen, string label, int y)
        {
            var row = OptionRow(screen, label, y);

            // El deslizador es solo el riel: así un clic en el texto no cambia el volumen.
            Image track = Img(screen, "Deslizador_" + label, "opc_riel", 270, y + 6, 80, 5, raycast: true);
            Slider slider = track.gameObject.AddComponent<Slider>();

            RectTransform fillArea = NewRect("AreaRelleno", track.transform);
            Stretch(fillArea, 1, 1, 1, 1);
            Image fill = Img(fillArea, "Relleno", "opc_riel_relleno", 0, 0, 2, 3);
            Stretch(fill.rectTransform, 0, 0, 0, 0);
            fill.type = Image.Type.Simple;

            RectTransform handleArea = NewRect("AreaPerilla", track.transform);
            Stretch(handleArea, 2, 0, 2, 0);
            Sprite knobNormal = LoadSprite("opc_perilla_normal");
            Sprite knobHover = LoadSprite("opc_perilla_hover");
            RectTransform knob = NewRect("Perilla", handleArea);
            knob.anchorMin = knob.anchorMax = new Vector2(0f, 0.5f);
            knob.pivot = new Vector2(0.5f, 0.5f);
            knob.sizeDelta = new Vector2(5, 9);
            Image knobImage = AddImage(knob, knobNormal);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob;
            slider.targetGraphic = knobImage;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 10;
            slider.wholeNumbers = true;
            slider.value = 10;

            SelectableHighlight highlight = track.gameObject.AddComponent<SelectableHighlight>();
            Bind(highlight,
                ("_targets", new Object[] { row.label }),
                ("_showWhenSelected", new Object[] { row.bg.gameObject, row.cursor }),
                ("_hoverImages", new Object[] { knobImage }),
                ("_normalSprites", new Object[] { knobNormal }),
                ("_hoverSprites", new Object[] { knobHover }));
            return slider;
        }

        private static Toggle ToggleRow(RectTransform screen, string label, int y)
        {
            var row = OptionRow(screen, label, y);

            Image box = Img(screen, "Casilla_" + label, "opc_casilla_marcada_normal", 343, y + 4, 9, 9, raycast: true);
            Toggle toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.transition = Selectable.Transition.None;
            toggle.isOn = true;

            SpriteToggle sprites = box.gameObject.AddComponent<SpriteToggle>();
            Bind(sprites,
                ("_box", box),
                ("_offNormal", LoadSprite("opc_casilla_vacia_normal")),
                ("_offHover", LoadSprite("opc_casilla_vacia_hover")),
                ("_onNormal", LoadSprite("opc_casilla_marcada_normal")),
                ("_onHover", LoadSprite("opc_casilla_marcada_hover")));

            SelectableHighlight highlight = box.gameObject.AddComponent<SelectableHighlight>();
            Bind(highlight,
                ("_targets", new Object[] { row.label }),
                ("_showWhenSelected", new Object[] { row.bg.gameObject, row.cursor }));
            return toggle;
        }

        // ================================================================== Pausa

        private static GameObject BuildPause(GameObject optionsPrefab)
        {
            var root = new GameObject("MenuPausa");
            PauseMenu pause = root.AddComponent<PauseMenu>();
            RectTransform screen = NewScreen(root, "CanvasPausa", 40, out RectTransform panel);

            Img(screen, "Marco", "hud_marco_9slice", 166, 73, 148, 124, raycast: true);
            Img(screen, "Titulo", "pantalla_pausa_titulo", 240 - 31, 77);
            Img(screen, "Separador", "hud_separador", 180, 101, 120, 3);

            Button resume = SpriteButton(screen, "Btn_Continuar", "pausa_boton_continuar", 240, 111, centered: true);
            Button options = SpriteButton(screen, "Btn_Opciones", "pausa_boton_opciones", 240, 130, centered: true);
            Button abandon = SpriteButton(screen, "Btn_AbandonarRun", "pausa_boton_abandonar_run", 240, 149, centered: true);
            Button quit = SpriteButton(screen, "Btn_Salir", "pausa_boton_salir", 240, 168, centered: true);
            if (resume == null || options == null || abandon == null || quit == null)
            {
                Object.DestroyImmediate(root);
                return null;
            }
            Chain(resume, options, abandon, quit);

            // El menú de opciones va dentro del prefab de pausa (como prefab anidado).
            var optionsInstance = (GameObject)PrefabUtility.InstantiatePrefab(optionsPrefab);
            optionsInstance.transform.SetParent(root.transform, false);

            Bind(pause,
                ("_panel", panel.gameObject),
                ("_resumeButton", resume), ("_optionsButton", options),
                ("_mainMenuButton", abandon), ("_quitButton", quit),
                ("_optionsMenu", optionsInstance.GetComponent<OptionsMenu>()));

            return SavePrefab(root, PrefabsFolder, "MenuPausa");
        }

        // ================================================================== Altares

        private static GameObject BuildAltares(ShopCatalog catalog, MerchantCatalog merchant)
        {
            var root = new GameObject("MenuTienda");
            ShopMenu shop = root.AddComponent<ShopMenu>();
            RectTransform screen = NewScreen(root, "CanvasTienda", 45, out RectTransform panel);

            Img(screen, "Marco", "hud_marco_9slice_esencia", 71, 32, 338, 206, raycast: true);
            Img(screen, "Titulo", "tienda_titulo_altares", 240 - 43, 37);
            Img(screen, "Contenido", "hud_marco_9slice_oscuro", 79, 74, 321, 143);

            // Pestañas
            string[] tabNames = { "Vitalidad", "Corrupción", "Armería", "Habilidades" };
            int[][] tabX = { new[] { 82, 128 }, new[] { 132, 185 }, new[] { 189, 230 }, new[] { 234, 287 } };
            var tabButtons = new Object[4];
            var tabLabels = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                Image tab = Img(screen, "Pestana_" + tabNames[i], "tienda_pestana_inactiva",
                    tabX[i][0], 63, tabX[i][1] - tabX[i][0], 12, raycast: true);
                Button button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = tab;
                button.transition = Selectable.Transition.None;
                tabButtons[i] = button;
                tabLabels[i] = Txt(tab.rectTransform, "Texto", tabNames[i], 0, 4, tabX[i][1] - tabX[i][0],
                    TextAlignmentOptions.Top, UiColors.Metal);
            }

            // --- Vitalidad / Corrupción ---
            RectTransform upgrade = Page(screen, "Pagina_Mejora");
            Img(upgrade, "MarcoIcono", "hud_hueco", 89, 85);
            Image upIcon = Img(upgrade, "Icono", "hud_icono_vida", 95, 90, 9, 9); // los iconos del HUD miden 9 × 9
            upIcon.preserveAspect = true;
            TMP_Text upName = Txt(upgrade, "Nombre", "Vitalidad", 113, 88, 200);
            TMP_Text upDesc = Txt(upgrade, "Descripcion", "", 113, 96, 200, color: UiColors.Metal);
            Txt(upgrade, "NivelTexto", "Nivel", 89, 115, 40, color: UiColors.Metal);
            var pips = new Object[3];
            for (int i = 0; i < 3; i++) pips[i] = Img(upgrade, "Nivel_" + (i + 1), "tienda_nivel_vacio", 120 + 7 * i, 115);
            TMP_Text statLabel = Txt(upgrade, "DatoTexto", "Vida máxima", 89, 130, 60, color: UiColors.Metal);
            TMP_Text statValue = Txt(upgrade, "DatoValor", "", 155, 130, 80);
            RectTransform upCostRow = Page(upgrade, "Costo");
            TMP_Text upCostLabel = Txt(upCostRow, "Texto", "Siguiente nivel", 89, 147, 60, color: UiColors.Metal);
            Img(upCostRow, "IconoEsencia", "hud_icono_esencia", 155, 145);
            TMP_Text upCost = Txt(upCostRow, "Valor", "", 165, 147, 30);
            Button upgradeButton = KeyHint(upgrade, "Btn_Mejorar", "E", "Mejorar", 89, 163, button: true).button;

            // --- Armería ---
            RectTransform armory = Page(screen, "Pagina_Armeria");
            Txt(armory, "ArmasTexto", "Armas", 89, 82, 60, color: UiColors.Metal);
            RectTransform weaponGrid = Grid(armory, "Armas", 89, 89);
            Txt(armory, "ArmadurasTexto", "Armaduras", 89, 125, 60, color: UiColors.Metal);
            RectTransform armorGrid = Grid(armory, "Armaduras", 89, 133);
            ShopRow cellTemplate = Cell(armory, "PlantillaCelda");
            cellTemplate.gameObject.SetActive(false);

            // --- Habilidades ---
            RectTransform skills = Page(screen, "Pagina_Habilidades");
            Txt(skills, "EquipadasTexto", "Equipadas", 89, 82, 60, color: UiColors.Metal);
            var equipped = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                int x = 89 + 26 * i;
                Img(skills, "Hueco_" + (i + 1), "hud_hueco_habilidad", x, 89);
                Image icon = Img(skills, "Equipada_" + (i + 1), null, x + 2, 91, 16, 16);
                icon.enabled = false;
                equipped[i] = icon;
                Img(skills, "Marca_" + (i + 1), i == 0 ? "tienda_marca_equipada_1" : "tienda_marca_equipada_2", x + 14, 86);
            }
            Txt(skills, "DisponiblesTexto", "Disponibles", 89, 120, 60, color: UiColors.Metal);
            RectTransform skillGrid = Grid(skills, "Habilidades", 89, 128);

            // --- Detalle (Armería y Habilidades) ---
            RectTransform detail = Page(screen, "Detalle");
            TMP_Text detailName = Txt(detail, "Nombre", "", 226, 84, 165);
            TMP_Text statLabels = Txt(detail, "DatosTexto", "", 226, 95, 40, color: UiColors.Metal, wrap: true, height: 30, pitch: 7);
            TMP_Text statValues = Txt(detail, "DatosValor", "", 268, 95, 120, wrap: true, height: 30, pitch: 7);
            TMP_Text detailDesc = Txt(detail, "Descripcion", "", 226, 126, 165, wrap: true, height: 26, pitch: 8);
            RectTransform detailCostRow = Page(detail, "Costo");
            Txt(detailCostRow, "Texto", "Desbloquear", 226, 157, 50, color: UiColors.Metal);
            Img(detailCostRow, "IconoEsencia", "hud_icono_esencia", 281, 155);
            TMP_Text detailCost = Txt(detailCostRow, "Valor", "", 291, 157, 30);
            var action = KeyHint(detail, "Hint_Desbloquear", "E", "Desbloquear", 226, 170, button: false);
            var equip = KeyHint(detail, "Hint_Equipar", "R", "Equipar en I / II", 226, 184, button: false);

            // --- Mensaje y pie ---
            TMP_Text message = Txt(screen, "Mensaje", "", 79, 207, 321, TextAlignmentOptions.Top);
            Txt(screen, "EsenciasTexto", "Tus esencias", 82, 226, 60, color: UiColors.Metal);
            Img(screen, "IconoEsencia", "hud_icono_esencia", 137, 224);
            TMP_Text essences = Txt(screen, "Esencias", "0", 147, 226, 40);
            Img(screen, "Tecla_A", "hud_tecla", 271, 223);
            Txt(screen, "Letra_A", "A", 271, 226, 9, TextAlignmentOptions.Top, KeyInk);
            KeyHint(screen, "Hint_Pestana", "D", "Pestaña", 281, 223, button: false);
            Button close = KeyHint(screen, "Btn_Salir", "Q", "Salir", 355, 223, button: true).button;

            Bind(shop,
                ("_panel", panel.gameObject), ("_closeButton", close), ("_message", message), ("_pauseGame", false),
                ("_catalog", catalog), ("_merchantCatalog", merchant),
                ("_tabButtons", tabButtons), ("_tabLabels", tabLabels),
                ("_tabActive", LoadSprite("tienda_pestana_activa")), ("_tabInactive", LoadSprite("tienda_pestana_inactiva")),
                ("_upgradePage", upgrade.gameObject), ("_armoryPage", armory.gameObject),
                ("_skillsPage", skills.gameObject), ("_detailPanel", detail.gameObject),
                ("_upIcon", upIcon), ("_upName", upName), ("_upDescription", upDesc), ("_upPips", pips),
                ("_pipBlood", LoadSprite("tienda_nivel_sangre_lleno")), ("_pipEssence", LoadSprite("tienda_nivel_esencia_lleno")),
                ("_pipEmpty", LoadSprite("tienda_nivel_vacio")),
                ("_upStatLabel", statLabel), ("_upStatValue", statValue),
                ("_upCostRow", upCostRow.gameObject), ("_upCostLabel", upCostLabel), ("_upCost", upCost),
                ("_upgradeButton", upgradeButton),
                ("_cellTemplate", cellTemplate), ("_weaponGrid", weaponGrid), ("_armorGrid", armorGrid), ("_skillGrid", skillGrid),
                ("_equippedIcons", equipped),
                ("_badgeSlot1", LoadSprite("tienda_marca_equipada_1")), ("_badgeSlot2", LoadSprite("tienda_marca_equipada_2")),
                ("_columns", 6),
                ("_detailName", detailName), ("_detailStatLabels", statLabels), ("_detailStatValues", statValues),
                ("_detailDescription", detailDesc), ("_detailCostRow", detailCostRow.gameObject), ("_detailCost", detailCost),
                ("_actionHint", action.root), ("_actionHintLabel", action.label),
                ("_equipHint", equip.root), ("_equipHintLabel", equip.label),
                ("_essencesText", essences));

            return SavePrefab(root, PrefabsFolder, "MenuTienda");
        }

        private static RectTransform Grid(RectTransform parent, string name, int x, int y)
        {
            RectTransform grid = Box(parent, "Rejilla_" + name, x, y, 160, 32);
            GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(20, 30);
            layout.spacing = new Vector2(3, 4); // 6 armas (con el arco) caben sin pisar el detalle
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6;
            return grid;
        }

        /// <summary>Celda de 20 × 20 de los Altares, con el precio debajo.</summary>
        private static ShopRow Cell(RectTransform parent, string name)
        {
            RectTransform cell = Box(parent, name, 300, 200, 20, 30);
            Image background = Img(cell, "Fondo", "hud_hueco", 0, 0, 20, 20, raycast: true);
            Image marker = Img(cell, "Cursor", "hud_cursor_seleccion", -2, -2, 24, 24);
            Image icon = Img(cell, "Icono", null, 2, 2, 16, 16);
            icon.preserveAspect = true;
            Image lockImage = Img(cell, "Candado", "tienda_candado", 13, 12);
            Image badge = Img(cell, "Marca", null, 13, -3, 9, 9);
            badge.enabled = false;
            TMP_Text price = Txt(cell, "Precio", "", -6, 23, 18, TextAlignmentOptions.TopRight);
            Image priceIcon = Img(cell, "IconoEsencia", "hud_icono_esencia", 13, 21);

            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;

            ShopRow row = cell.gameObject.AddComponent<ShopRow>();
            Bind(row,
                ("_background", background), ("_normalSprite", LoadSprite("hud_hueco")),
                ("_selectedSprite", LoadSprite("hud_hueco_activo")),
                ("_selectionMarker", marker.gameObject), ("_icon", icon),
                ("_price", price), ("_priceIcon", priceIcon), ("_lock", lockImage.gameObject), ("_badge", badge));
            return row;
        }

        // ================================================================== Mercader

        private static GameObject BuildMerchant(MerchantCatalog merchant, ShopCatalog catalog)
        {
            var root = new GameObject("MenuMercader");
            MerchantMenu menu = root.AddComponent<MerchantMenu>();
            RectTransform screen = NewScreen(root, "CanvasMercader", 45, out RectTransform panel);

            Img(screen, "Marco", "hud_marco_9slice_sangre", 76, 37, 328, 196, raycast: true);
            Img(screen, "Titulo", "tienda_titulo_mercader", 240 - 95, 42);

            // Lista con desplazamiento: 6 filas visibles de 22 px.
            RectTransform viewport = Box(screen, "Lista", 80, 70, 184, 134);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Box(viewport, "Contenido", 2, 2, 180, 22 * 12);
            ShopRow template = ListRow(content, "PlantillaFila", 0, 0, 176, 20, "hud_icono_cristal", subtitle: false);
            template.gameObject.SetActive(false);

            // Detalle
            Img(screen, "MarcoDetalle", "hud_marco_9slice_oscuro", 263, 72, 134, 134);
            Image icon = Img(screen, "Icono", null, 270, 79, 16, 16);
            icon.preserveAspect = true;
            TMP_Text name = Txt(screen, "Nombre", "", 291, 81, 100, wrap: true, height: 18, pitch: 8);
            TMP_Text desc = Txt(screen, "Descripcion", "", 270, 106, 122, wrap: true, height: 34, pitch: 8);
            TMP_Text info = Txt(screen, "Info", "", 270, 142, 122, color: UiColors.Metal);
            RectTransform priceRow = Page(screen, "Precio");
            Img(priceRow, "IconoCristal", "hud_icono_cristal", 270, 154);
            TMP_Text price = Txt(priceRow, "Valor", "", 281, 156, 40);
            var buy = KeyHint(screen, "Hint_Comprar", "E", "Comprar", 270, 170, button: false);
            Button close = KeyHint(screen, "Btn_Salir", "Q", "Salir", 270, 186, button: true).button;

            // Pie
            Txt(screen, "CristalesTexto", "Tus cristales", 84, 219, 60, color: UiColors.Metal);
            Img(screen, "IconoCristal", "hud_icono_cristal", 144, 217);
            TMP_Text crystals = Txt(screen, "Cristales", "0", 154, 219, 40);
            TMP_Text message = Txt(screen, "Mensaje", "", 180, 219, 217, TextAlignmentOptions.TopRight);

            Bind(menu,
                ("_panel", panel.gameObject), ("_closeButton", close), ("_message", message), ("_pauseGame", true),
                ("_catalog", merchant), ("_shopCatalog", catalog),
                ("_rowTemplate", template), ("_listContent", content), ("_rowPitch", 22f), ("_visibleRows", 6),
                ("_detailIcon", icon), ("_detailName", name), ("_detailDescription", desc), ("_detailInfo", info),
                ("_detailPriceRow", priceRow.gameObject), ("_detailPrice", price), ("_buyHint", buy.root),
                ("_crystalsText", crystals));

            return SavePrefab(root, PrefabsFolder, "MenuMercader");
        }

        // ================================================================== Forja

        private static GameObject BuildForge(MerchantCatalog merchant)
        {
            var root = new GameObject("MenuForja");
            ForgeMenu menu = root.AddComponent<ForgeMenu>();
            RectTransform screen = NewScreen(root, "CanvasForja", 45, out RectTransform panel);

            Img(screen, "Marco", "hud_marco_9slice_sangre", 91, 50, 298, 170, raycast: true);
            Img(screen, "Titulo", "tienda_titulo_forja", 240 - 87, 55);
            Img(screen, "Separador", "hud_separador", 99, 80, 282, 3);

            var weapon = Gear(screen, "Arma", 103);
            var armor = Gear(screen, "Armadura", 245);

            ShopRow repairWeapon = ListRow(screen, "Fila_RepararArma", 99, 120, 282, 20, "hud_icono_cristal", subtitle: true);
            ShopRow repairArmor = ListRow(screen, "Fila_RepararArmadura", 99, 142, 282, 20, "hud_icono_cristal", subtitle: true);
            ShopRow potion = ListRow(screen, "Fila_MejorarPocion", 99, 164, 282, 20, "hud_icono_cristal", subtitle: true);
            SetRowTexts(repairWeapon, "Reparar arma", "Devuelve todos los hits al arma");
            SetRowTexts(repairArmor, "Reparar armadura", "Devuelve todos los hits a la armadura");
            SetRowTexts(potion, "Mejorar poción", "La siguiente poción cura o dura +50%");

            TMP_Text message = Txt(screen, "Mensaje", "", 99, 191, 282, TextAlignmentOptions.Top);

            Txt(screen, "CristalesTexto", "Tus cristales", 101, 207, 60, color: UiColors.Metal);
            Img(screen, "IconoCristal", "hud_icono_cristal", 161, 205);
            TMP_Text crystals = Txt(screen, "Cristales", "0", 171, 207, 40);
            KeyHint(screen, "Hint_Usar", "E", "Usar", 283, 204, button: false);
            Button close = KeyHint(screen, "Btn_Salir", "Q", "Salir", 325, 204, button: true).button;

            Bind(menu,
                ("_panel", panel.gameObject), ("_closeButton", close), ("_message", message), ("_pauseGame", true),
                ("_catalog", merchant),
                ("_weaponIcon", weapon.icon), ("_weaponName", weapon.name), ("_weaponBar", weapon.bar), ("_weaponHits", weapon.hits),
                ("_armorIcon", armor.icon), ("_armorName", armor.name), ("_armorBar", armor.bar), ("_armorHits", armor.hits),
                ("_repairWeaponRow", repairWeapon), ("_repairArmorRow", repairArmor), ("_potionRow", potion),
                ("_crystalsText", crystals));

            return SavePrefab(root, PrefabsFolder, "MenuForja");
        }

        private static (Image icon, TMP_Text name, Image bar, TMP_Text hits) Gear(RectTransform screen, string label, int x)
        {
            Image icon = Img(screen, label + "_Icono", null, x, 87, 16, 16);
            icon.preserveAspect = true;
            TMP_Text name = Txt(screen, label + "_Nombre", "", x + 20, 89, 120);
            Img(screen, label + "_Barra", "hud_durabilidad_marco", x + 20, 97, 100, 4);
            Image fill = Img(screen, label + "_Durabilidad", "hud_durabilidad_relleno", x + 21, 98, 98, 2);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            TMP_Text hits = Txt(screen, label + "_Hits", "", x + 20, 104, 100, color: UiColors.Metal);
            return (icon, name, fill, hits);
        }

        // ================================================================== filas

        /// <summary>Fila de lista (Mercader y Forja): fondo 9-slice, icono, título, subtítulo y precio con icono.</summary>
        private static ShopRow ListRow(RectTransform parent, string name, int x, int y, int w, int h, string priceIcon, bool subtitle)
        {
            RectTransform rect = Box(parent, name, x, y, w, h);
            Image background = Img(rect, "Fondo", "tienda_fila_normal", 0, 0, w, h, raycast: true);
            Image marker = Img(rect, "Cursor", "hud_cursor_seleccion", -2, -2, w + 4, h + 4);

            Image icon = null;
            int textX = 7;
            if (!subtitle)
            {
                icon = Img(rect, "Icono", null, 6, 2, 16, 16);
                icon.preserveAspect = true;
                textX = 26;
            }

            TMP_Text title = Txt(rect, "Titulo", "", textX, subtitle ? 4 : 8, w - textX - 40);
            TMP_Text sub = subtitle ? Txt(rect, "Subtitulo", "", textX, 12, w - textX - 40, color: UiColors.Metal) : null;
            Image coin = Img(rect, "IconoPrecio", priceIcon, w - 30, 6);
            TMP_Text price = Txt(rect, "Precio", "", w - 24, 8, 18, TextAlignmentOptions.TopRight);
            Image lockImage = Img(rect, "Candado", "tienda_candado", w - 16, 6);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;

            ShopRow row = rect.gameObject.AddComponent<ShopRow>();
            Bind(row,
                ("_background", background),
                ("_normalSprite", LoadSprite("tienda_fila_normal")),
                ("_selectedSprite", LoadSprite("tienda_fila_seleccionada")),
                ("_lockedSprite", LoadSprite("tienda_fila_bloqueada")),
                ("_selectionMarker", marker.gameObject), ("_icon", icon), ("_title", title), ("_subtitle", sub),
                ("_price", price), ("_priceIcon", coin), ("_lock", lockImage.gameObject));
            lockImage.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
            return row;
        }

        private static void SetRowTexts(ShopRow row, string title, string subtitle)
        {
            var so = new SerializedObject(row);
            ((TMP_Text)so.FindProperty("_title").objectReferenceValue).text = title;
            ((TMP_Text)so.FindProperty("_subtitle").objectReferenceValue).text = subtitle;
        }

        // ================================================================== tiendas en el nivel

        private static GameObject BuildShopKeeper(string name, ShopTrigger.Kind kind, float width = 2.5f, float indicatorHeight = 2.4f)
        {
            var root = new GameObject(name);
            BoxCollider2D area = root.AddComponent<BoxCollider2D>();
            area.isTrigger = true;
            area.size = new Vector2(width, 2f);
            area.offset = new Vector2(0f, 1f);

            // El Mercader lleva su personaje (Sprites/NPC/mercader_errante) y el indicador "E" encima de la cabeza.
            if (kind == ShopTrigger.Kind.Mercader)
            {
                float height = AddMerchantVisual(root);
                if (height > 0f) indicatorHeight = height + 0.4f;
            }

            GameObject indicator = NewIndicator(root.transform, indicatorHeight);
            ShopTrigger trigger = root.AddComponent<ShopTrigger>();
            Bind(trigger, ("_kind", (int)kind), ("_indicator", indicator));

            return SavePrefab(root, WorldPrefabsFolder, name);
        }

        /// <summary>
        /// Crea Tienda_Mercader (con el personaje del Mercader), sin regenerar los menús, y la pone en la Sala 4
        /// de Zona 1 (Refugio del Mercader) junto con MenuMercader. No duplica nada si se ejecuta otra vez.
        /// </summary>
        [MenuItem("Blood and Essence/Montar Mercader (en la Sala 4 de Zona 1)")]
        public static void BuildMerchantKeeper()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar el Mercader.");
                return;
            }

            var menu = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/MenuMercader.prefab");
            if (menu == null)
            {
                Debug.LogError("Falta MenuMercader: ejecuta antes \"Crear menús de UI\".");
                return;
            }

            EnsureFolder(WorldPrefabsFolder);
            GameObject prefab = BuildShopKeeper("Tienda_Mercader", ShopTrigger.Kind.Mercader);
            if (prefab == null) return;
            AssetDatabase.SaveAssets();

            // Sala 4 está en x = 63,7 (arte de 400 × 270 px con la norma de PixelArt). Como en la referencia del arte
            // (prueba_mercader_sala4), el Mercader va justo a la izquierda de la mesa de pociones (empieza en x = 248 px)
            // con los pies en el suelo (y = 238 px). Se coloca por su borde derecho para que no tape la mesa.
            float merchantWidth = PixelArt.Px(35f) * CharacterScale;
            float tableLeft = 63.7f + PixelArt.Px(248f - 200f);
            Scene zone = OpenScene(Zone1Scene, out bool wasClosed);
            AddOnce(zone, menu, "MenuMercader", Vector3.zero);
            PlaceMerchant(zone, prefab, new Vector3(tableLeft - merchantWidth / 2f - 0.05f, PixelArt.Px(135f - 238f), 0f));
            EditorSceneManager.SaveScene(zone);
            if (wasClosed) EditorSceneManager.CloseScene(zone, true);

            Debug.Log($"Tienda_Mercader creada con el Mercader en {WorldPrefabsFolder} y puesta en la Sala 4 de Zona 1 con MenuMercader.");
        }

        /// <summary>
        /// Deja un único Tienda_Mercader en "position", a escala 1 en el mundo (dentro de una sala, que está a 0,6,
        /// el Mercader encogería). Si hay más de uno, se queda el que está dentro de una sala.
        /// </summary>
        private static void PlaceMerchant(Scene scene, GameObject prefab, Vector3 position)
        {
            var found = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Tienda_Mercader" && t.GetComponent<ShopTrigger>() != null) found.Add(t.gameObject);

            if (found.Count == 0)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = "Tienda_Mercader";
                instance.transform.position = position;
                EditorSceneManager.MarkSceneDirty(scene);
                return;
            }

            GameObject keep = found.Find(g => g.transform.parent != null) ?? found[0];
            foreach (GameObject extra in found)
                if (extra != keep) Object.DestroyImmediate(extra);

            Transform k = keep.transform;
            k.position = position;
            Vector3 parentScale = k.parent != null ? k.parent.lossyScale : Vector3.one;
            k.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private const string MerchantSpritesFolder = "Assets/Game/Sprites/NPC/mercader_errante";
        private const string NpcAnimationsFolder = "Assets/Game/Animations/NPC";

        /// <summary>Norma pixel art: los personajes van a escala ×1 con el tamaño de píxel de PixelArt.</summary>
        private const float CharacterScale = 1f;

        /// <summary>Personaje del Mercader con su animación de reposo (2 fotogramas, 0,5 s cada uno). Devuelve su altura.</summary>
        private static float AddMerchantVisual(GameObject root)
        {
            Sprite[] frames =
            {
                LoadSpriteAt($"{MerchantSpritesFolder}/mercader_reposo_1.png"),
                LoadSpriteAt($"{MerchantSpritesFolder}/mercader_reposo_2.png"),
            };
            if (frames[0] == null || frames[1] == null)
            {
                Debug.LogError($"No se encontraron los sprites del Mercader en {MerchantSpritesFolder}.");
                return 0f;
            }

            var visual = new GameObject("Mercader");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * CharacterScale;

            // Centrado en el objeto y con los pies en el suelo (y = 0), sea cual sea el pivote del sprite.
            Sprite first = frames[0];
            float ppu = first.pixelsPerUnit;
            visual.transform.localPosition = new Vector3(
                (first.pivot.x - first.rect.width * 0.5f) / ppu * CharacterScale,
                first.pivot.y / ppu * CharacterScale, 0f);

            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = first;
            sr.sortingOrder = 2;

            Animator animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = EnsureLoopController("Mercader", "Mercader_Reposo", frames, 0.5f);

            return first.rect.height / ppu * CharacterScale;
        }

        private static Sprite LoadSpriteAt(string texturePath)
        {
            // Norma pixel art: tamaño de píxel de PixelArt y sin filtro.
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer && SpriteRule.Apply(importer))
            {
                importer.SaveAndReimport();
            }

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(texturePath))
                if (asset is Sprite sprite) return sprite;
            return null;
        }

        /// <summary>Animator con un único estado: los fotogramas en bucle, cada uno durante "frameTime" segundos.</summary>
        private static RuntimeAnimatorController EnsureLoopController(string controllerName, string clipName, Sprite[] frames, float frameTime)
        {
            EnsureFolder(NpcAnimationsFolder);

            string clipPath = $"{NpcAnimationsFolder}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.ClearCurves();
            clip.frameRate = 12;

            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i * frameTime, value = frames[i] };
            // Último fotograma clave un fotograma antes del final: Unity suma ese fotograma a la duración del clip.
            keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length * frameTime - 1f / clip.frameRate, value = frames[frames.Length - 1] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);

            string controllerPath = $"{NpcAnimationsFolder}/{controllerName}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.layers[0].stateMachine.AddState(clipName).motion = clip;
            }
            return controller;
        }

        private static GameObject NewIndicator(Transform parent, float height)
        {
            var indicator = new GameObject("Indicador_E");
            indicator.transform.SetParent(parent, false);
            indicator.transform.localPosition = new Vector3(0f, height, 0f);
            SpriteRenderer sr = indicator.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("indicador_interactuar");
            sr.sortingOrder = 50;
            return indicator;
        }

        private static GameObject BuildPortal(string name, string sceneName)
        {
            var root = new GameObject(name);
            BoxCollider2D area = root.AddComponent<BoxCollider2D>();
            area.isTrigger = true;
            area.size = new Vector2(1.5f, 3f);
            area.offset = new Vector2(0f, 1.5f);

            GameObject indicator = NewIndicator(root.transform, 2.6f);
            LevelPortal portal = root.AddComponent<LevelPortal>();
            Bind(portal, ("_sceneName", sceneName), ("_startsNewRun", true), ("_indicator", indicator));

            return SavePrefab(root, LevelPrefabsFolder, name);
        }

        // ================================================================== Hub

        private const string LevelPrefabsFolder = "Assets/Game/Prefabs/Niveles";
        private const string MainMenuScene = "Assets/Game/Scenes/MainMenu.unity";
        private const string HubScene = "Assets/Game/Scenes/Hub.unity";
        private const string Zone1Scene = "Assets/Game/Scenes/Zona 1.unity";

        /// <summary>
        /// Monta el Hub: Altares (pedestales de la izquierda), salida a Zona 1 (arco de la derecha) y Pausa;
        /// pone la Pausa en Zona 1 y deja Build Settings en orden MainMenu, Hub, Zona 1.
        /// No duplica nada si se ejecuta otra vez (busca los objetos por nombre).
        /// </summary>
        [MenuItem("Blood and Essence/Montar Hub (Altares, salida a Zona 1 y Pausa)")]
        public static void SetupHub()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar el Hub.");
                return;
            }

            var pause = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/MenuPausa.prefab");
            var altares = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/MenuTienda.prefab");
            if (pause == null || altares == null)
            {
                Debug.LogError("Faltan MenuPausa o MenuTienda: ejecuta antes \"Crear menús de UI\".");
                return;
            }

            _uiLayer = LayerMask.NameToLayer("UI");
            EnsureFolder(WorldPrefabsFolder);
            EnsureFolder(LevelPrefabsFolder);
            GameObject altarTrigger = BuildShopKeeper("Tienda_Altares", ShopTrigger.Kind.Altares, 4.4f, 2.2f);
            GameObject exitPortal = BuildPortal("Portal_Nivel", "Zona 1");

            // Posiciones medidas sobre el arte del Hub (600 × 270 px, 16 px/u, escala 0,6; el suelo está en y = -3,86).
            Scene hub = OpenScene(HubScene, out bool hubWasClosed);
            AddOnce(hub, pause, "MenuPausa", Vector3.zero);
            AddOnce(hub, altares, "MenuTienda", Vector3.zero);
            AddOnce(hub, altarTrigger, "Tienda_Altares", new Vector3(-5.25f, -3.86f, 0f));
            AddOnce(hub, exitPortal, "Salida_Zona1", new Vector3(10.6f, -3.86f, 0f));
            SetGroundLayer(hub);
            SetCameraTarget(hub);
            EditorSceneManager.SaveScene(hub);
            if (hubWasClosed) EditorSceneManager.CloseScene(hub, true);

            Scene zone = OpenScene(Zone1Scene, out bool zoneWasClosed);
            AddOnce(zone, pause, "MenuPausa", Vector3.zero);
            EditorSceneManager.SaveScene(zone);
            if (zoneWasClosed) EditorSceneManager.CloseScene(zone, true);

            var scenes = new List<EditorBuildSettingsScene>();
            foreach (string path in new[] { MainMenuScene, HubScene, Zone1Scene })
                scenes.Add(new EditorBuildSettingsScene(path, true));
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != MainMenuScene && existing.path != HubScene && existing.path != Zone1Scene)
                    scenes.Add(existing);
            }
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log("Hub montado: Altares, salida a Zona 1 y Pausa. Pausa añadida a Zona 1. Build Settings: MainMenu, Hub, Zona 1.");
        }

        // ================================================================== carteles de zona

        /// <summary>
        /// Carteles de entrada según maqueta_cartel_zona: banda negra de lado a lado (cartel_banda),
        /// subtítulo pequeño en rojo ("ZONA I") y el título centrado; aparecen con un fundido y se quedan unos 2 s.
        ///   Zona 1: sustituye al cartel antiguo (cartel_zona_1, en el mundo) y conecta su ActivadorTarjeta al nuevo.
        ///   Hub: "Santuario de Resurrección", con un ActivadorTarjeta que cubre todo el Hub (sale al entrar).
        /// </summary>
        [MenuItem("Blood and Essence/Carteles de zona (Zona 1 y Hub)")]
        public static void SetupZoneCard()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar los carteles.");
                return;
            }

            _uiLayer = LayerMask.NameToLayer("UI");
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontsFolder}/BE_Peque.asset");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            EnsureFolder(PrefabsFolder);

            GameObject prefab = BuildZoneCard("CartelZona1", "cartel_zona1_titulo", "Zona I");
            if (prefab == null) return;

            Scene zone = OpenScene(Zone1Scene, out bool wasClosed);
            AddOnce(zone, prefab, "CartelZona1", Vector3.zero);

            TarjetaTitulo card = null;
            foreach (GameObject root in zone.GetRootGameObjects())
                if (root.name == "CartelZona1") card = root.GetComponentInChildren<TarjetaTitulo>(true);

            var oldCards = new HashSet<GameObject>();
            foreach (GameObject root in zone.GetRootGameObjects())
                foreach (ActivadorTarjeta trigger in root.GetComponentsInChildren<ActivadorTarjeta>(true))
                {
                    var so = new SerializedObject(trigger);
                    SerializedProperty p = so.FindProperty("tarjeta");
                    var current = p.objectReferenceValue as TarjetaTitulo;
                    if (current == null || current == card || current.name != "cartel_zona_1") continue;
                    oldCards.Add(current.gameObject);
                    p.objectReferenceValue = card;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

            foreach (GameObject old in oldCards) Object.DestroyImmediate(old);

            EditorSceneManager.MarkSceneDirty(zone);
            EditorSceneManager.SaveScene(zone);
            if (wasClosed) EditorSceneManager.CloseScene(zone, true);

            GameObject hubPrefab = BuildZoneCard("CartelHub", "cartel_hub_titulo", null);
            if (hubPrefab == null) return;
            Scene hub = OpenScene(HubScene, out bool hubWasClosed);
            AddOnce(hub, hubPrefab, "CartelHub", Vector3.zero);
            AddHubCardTrigger(hub);
            EditorSceneManager.SaveScene(hub);
            if (hubWasClosed) EditorSceneManager.CloseScene(hub, true);

            Debug.Log($"Carteles creados en {PrefabsFolder} (CartelZona1 y CartelHub) y puestos en Zona 1 y el Hub " +
                      $"({oldCards.Count} cartel antiguo sustituido).");
        }

        /// <summary>Trigger del tamaño de todo el Hub: el jugador aparece dentro y el cartel sale al entrar.</summary>
        private static void AddHubCardTrigger(Scene hub)
        {
            TarjetaTitulo card = null;
            GameObject player = null;
            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (GameObject root in hub.GetRootGameObjects())
            {
                if (root.name == "CartelHub") card = root.GetComponentInChildren<TarjetaTitulo>(true);
                if (root.CompareTag("Player")) { player = root; continue; }
                foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sprite == null) continue;
                    if (!hasBounds) { bounds = sr.bounds; hasBounds = true; }
                    else bounds.Encapsulate(sr.bounds);
                }
            }
            if (card == null) return;
            if (!hasBounds) bounds = new Bounds(Vector3.zero, new Vector3(22.5f, 10.125f, 0f));

            GameObject trigger = null;
            foreach (GameObject root in hub.GetRootGameObjects())
                if (root.name == "ActivadorCartelHub") trigger = root;
            if (trigger == null)
            {
                trigger = new GameObject("ActivadorCartelHub");
                SceneManager.MoveGameObjectToScene(trigger, hub);
                trigger.AddComponent<BoxCollider2D>();
                trigger.AddComponent<ActivadorTarjeta>();
            }

            trigger.transform.position = new Vector3(bounds.center.x, bounds.center.y, 0f);
            var box = trigger.GetComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.offset = Vector2.zero;
            box.size = new Vector2(bounds.size.x, bounds.size.y);
            Bind(trigger.GetComponent<ActivadorTarjeta>(), ("tarjeta", card), ("targetPlayer", player),
                ("soloUnaVez", true), ("retraso", 0.3f));
            EditorSceneManager.MarkSceneDirty(hub);
        }

        private static GameObject BuildZoneCard(string name, string titleSprite, string subtitle)
        {
            var root = new GameObject(name);
            Canvas canvas = NewCanvas("CanvasCartel", root.transform, 30);
            Object.DestroyImmediate(canvas.GetComponent<GraphicRaycaster>());

            // La tarjeta va en un hijo: TarjetaTitulo cambia la escala y el CanvasScaler controla la del Canvas.
            RectTransform card = NewRect("Cartel", canvas.transform);
            Stretch(card, 0, 0, 0, 0);
            card.gameObject.AddComponent<CanvasGroup>();

            // Banda: de lado a lado aunque la pantalla sea más ancha que 480; en la maqueta va de y = 84 a 132.
            RectTransform band = NewRect("Banda", card);
            band.anchorMin = new Vector2(0f, 0.5f);
            band.anchorMax = new Vector2(1f, 0.5f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = new Vector2(0f, 135f - 108f);
            band.sizeDelta = new Vector2(0f, 48f);
            Image bandImage = AddImage(band, LoadSprite("cartel_banda"));
            bandImage.type = Image.Type.Tiled; // el tramado de los bordes se repite cada 16 px, sin estirarse

            RectTransform screen = NewRect("Pantalla", card);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.anchoredPosition = Vector2.zero;
            screen.sizeDelta = new Vector2(480, 270);

            if (!string.IsNullOrEmpty(subtitle))
                Txt(screen, "Subtitulo", subtitle, 0, 96, 480, TextAlignmentOptions.Top, UiColors.NoMoney);
            Image title = Img(screen, "Titulo", titleSprite, 0, 100);
            title.rectTransform.anchoredPosition = new Vector2(Mathf.Round((480f - title.rectTransform.sizeDelta.x) / 2f), -100f);

            TarjetaTitulo tarjeta = card.gameObject.AddComponent<TarjetaTitulo>();
            Bind(tarjeta, ("duracionEntrada", 0.4f), ("duracionVisible", 2f), ("duracionSalida", 0.4f),
                ("escalaInicial", 1f), ("animTrigger", ""), ("usarTiempoReal", true));

            card.gameObject.SetActive(false);
            return SavePrefab(root, PrefabsFolder, name);
        }

        // ================================================================== jefes de la Zona 1

        private const string BossCardSubtitleCarcelero = "Minijefe - Guardián de las Mazmorras";
        private const string BossCardSubtitleCaballero = "Jefe - Guardián de la Ciudadela";

        /// <summary>
        /// Coloca los jefes de la Zona 1 (antes hay que importarlos con "Jefes/Importar jefes de la Zona 1"):
        ///   - El Carcelero en la Sala 8 y el Caballero Acorazado en la Sala 9, mirando hacia la entrada.
        ///   - Una arena (trigger del tamaño de la sala) que los despierta al entrar el jugador y saca su cartel.
        ///   - Los carteles según maqueta_cartel_jefe: banda abajo, título del jefe y subtítulo.
        /// </summary>
        [MenuItem("Blood and Essence/Jefes/Montar jefes en la Zona 1 (Salas 8 y 9)")]
        public static void SetupZone1Bosses()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Sal de Play Mode antes de montar los jefes.");
                return;
            }

            var carcelero = AssetDatabase.LoadAssetAtPath<GameObject>($"{BossRigImporter.PrefabsFolder}/Jefe_Carcelero.prefab");
            var caballero = AssetDatabase.LoadAssetAtPath<GameObject>($"{BossRigImporter.PrefabsFolder}/Jefe_CaballeroAcorazado.prefab");
            if (carcelero == null || caballero == null)
            {
                Debug.LogError("Primero importa los jefes (Blood and Essence/Jefes/Importar jefes de la Zona 1).");
                return;
            }

            _uiLayer = LayerMask.NameToLayer("UI");
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontsFolder}/BE_Peque.asset");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            EnsureFolder(PrefabsFolder);

            GameObject cardCarcelero = BuildBossCard("CartelJefe_Carcelero", "cartel_jefe_carcelero", BossCardSubtitleCarcelero);
            GameObject cardCaballero = BuildBossCard("CartelJefe_Caballero", "cartel_jefe_caballero_acorazado", BossCardSubtitleCaballero);

            Scene zone = OpenScene(Zone1Scene, out bool wasClosed);
            AddOnce(zone, cardCarcelero, "CartelJefe_Carcelero", Vector3.zero);
            AddOnce(zone, cardCaballero, "CartelJefe_Caballero", Vector3.zero);

            const float floorY = -3.8625f;
            // Sala 8: 600 px (22,5 u) centrada en x = 142,45. Sala 9: 800 px (30 u) centrada en x = 168,7.
            PlaceBoss(zone, carcelero, "Jefe_Carcelero", new Vector3(146.5f, floorY, 0f), "Arena_Carcelero",
                new Vector2(142.45f, 0f), new Vector2(22.5f, 10.125f), "CartelJefe_Carcelero");
            PlaceBoss(zone, caballero, "Jefe_CaballeroAcorazado", new Vector3(179f, floorY, 0f), "Arena_Caballero",
                new Vector2(168.7f, 0f), new Vector2(30f, 10.125f), "CartelJefe_Caballero");

            EditorSceneManager.MarkSceneDirty(zone);
            EditorSceneManager.SaveScene(zone);
            if (wasClosed) EditorSceneManager.CloseScene(zone, true);
            Debug.Log("Jefes de la Zona 1 colocados: Carcelero (Sala 8) y Caballero Acorazado (Sala 9), con arenas y carteles.");
        }

        private static void PlaceBoss(Scene scene, GameObject prefab, string bossName, Vector3 position,
            string arenaName, Vector2 arenaCenter, Vector2 arenaSize, string cardName)
        {
            GameObject boss = null, arena = null;
            TarjetaTitulo card = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == bossName) boss = root;
                if (root.name == arenaName) arena = root;
                if (root.name == cardName) card = root.GetComponentInChildren<TarjetaTitulo>(true);
            }

            if (boss == null)
            {
                boss = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                boss.name = bossName;
            }
            boss.transform.position = position;
            boss.transform.localScale = new Vector3(-1f, 1f, 1f); // mira a la izquierda, hacia la entrada

            if (arena == null)
            {
                arena = new GameObject(arenaName);
                SceneManager.MoveGameObjectToScene(arena, scene);
                arena.AddComponent<BoxCollider2D>();
                arena.AddComponent<BossArena>();
            }
            arena.transform.position = arenaCenter;
            var box = arena.GetComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.offset = Vector2.zero;
            box.size = arenaSize;
            Bind(arena.GetComponent<BossArena>(), ("jefe", boss.GetComponent<BossBase>()), ("cartel", card));
        }

        /// <summary>Cartel de jefe (maqueta_cartel_jefe_480x270): banda de y = 178 a 226, título en y = 184 y subtítulo en y = 210.</summary>
        private static GameObject BuildBossCard(string name, string titleSprite, string subtitle)
        {
            var root = new GameObject(name);
            Canvas canvas = NewCanvas("CanvasCartel", root.transform, 30);
            Object.DestroyImmediate(canvas.GetComponent<GraphicRaycaster>());

            RectTransform card = NewRect("Cartel", canvas.transform);
            Stretch(card, 0, 0, 0, 0);
            card.gameObject.AddComponent<CanvasGroup>();

            RectTransform band = NewRect("Banda", card);
            band.anchorMin = new Vector2(0f, 0.5f);
            band.anchorMax = new Vector2(1f, 0.5f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = new Vector2(0f, 135f - 202f);
            band.sizeDelta = new Vector2(0f, 48f);
            Image bandImage = AddImage(band, LoadSprite("cartel_banda"));
            bandImage.type = Image.Type.Tiled;

            RectTransform screen = NewRect("Pantalla", card);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.anchoredPosition = Vector2.zero;
            screen.sizeDelta = new Vector2(480, 270);

            Image title = Img(screen, "Titulo", titleSprite, 0, 184);
            title.rectTransform.anchoredPosition = new Vector2(Mathf.Round((480f - title.rectTransform.sizeDelta.x) / 2f), -184f);
            Txt(screen, "Subtitulo", subtitle, 0, 210, 480, TextAlignmentOptions.Top, new Color32(0xc8, 0xb8, 0xa6, 0xff));

            TarjetaTitulo tarjeta = card.gameObject.AddComponent<TarjetaTitulo>();
            Bind(tarjeta, ("duracionEntrada", 0.4f), ("duracionVisible", 2.5f), ("duracionSalida", 0.4f),
                ("escalaInicial", 1f), ("animTrigger", ""), ("usarTiempoReal", true));

            card.gameObject.SetActive(false);
            return SavePrefab(root, PrefabsFolder, name);
        }

        /// <summary>Las cámaras de Cinemachine sin objetivo pasan a seguir al jugador (tag Player).</summary>
        private static void SetCameraTarget(Scene scene)
        {
            Transform player = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.CompareTag("Player")) { player = root.transform; break; }
            if (player == null)
            {
                Debug.LogWarning("Hub: no hay ningún objeto con el tag Player para la cámara.");
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (var cam in root.GetComponentsInChildren<Unity.Cinemachine.CinemachineCamera>(true))
                {
                    if (cam.Follow != null) continue;
                    Undo.RecordObject(cam, "Cámara sigue al jugador");
                    cam.Follow = player;
                    EditorUtility.SetDirty(cam);
                    EditorSceneManager.MarkSceneDirty(scene);
                }
        }

        /// <summary>El jugador solo detecta suelo en la capa Ground (para saltar): las colisiones del piso deben estar en ella.</summary>
        private static void SetGroundLayer(Scene scene)
        {
            int ground = LayerMask.NameToLayer("Ground");
            if (ground < 0) return;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Colisiones_Piso") continue;
                    foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = ground;
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
        }

        private static Scene OpenScene(string path, out bool wasClosed)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            wasClosed = !scene.isLoaded;
            return wasClosed ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : scene;
        }

        private static void AddOnce(Scene scene, GameObject prefab, string name, Vector3 position)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = name;
            instance.transform.position = position;
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // ================================================================== catálogos

        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            { ShopCatalog.IdVitalidad, "hud_icono_vida" },
            { ShopCatalog.IdCorrupcion, "hud_icono_corrupcion" },
            { "disparo_corrupcion", "icono_habilidad_disparo_de_corrupcion" },
            { "embestida_sangrienta", "icono_habilidad_embestida_sangrienta" },
            { "estallido", "icono_habilidad_estallido" },
            { "drenar", "icono_habilidad_drenar" },
            { "lluvia_cristales", "icono_habilidad_lluvia_de_cristales" },
            { "espada_sangre", "icono_arma_espada_de_sangre" },
            { "dagas_gemelas", "icono_arma_dagas_gemelas" },
            { "hacha_verdugo", "icono_arma_hacha_del_verdugo" },
            { "lanza_hueso", "icono_arma_lanza_de_hueso" },
            { "guadana_maldita", "icono_arma_guadana_maldita" },
            { "armadura_sangre", "icono_armadura_armadura_de_sangre" },
            { "cota_hueso", "icono_armadura_cota_de_hueso" },
            { "manto_penitente", "icono_armadura_manto_del_penitente" },
            { "coraza_caido", "icono_armadura_coraza_del_caido" },
            { "vestidura_corrupta", "icono_armadura_vestidura_corrupta" },
            { "pocion_vida", "icono_pocion_vida" },
            { "pocion_corrupcion", "icono_pocion_corrupcion" },
            { "pocion_escudo", "icono_pocion_escudo" },
            { "aceite_fuego", "icono_pocion_aceite_fuego" },
        };

        private static Sprite IconFor(string id) =>
            id != null && Icons.TryGetValue(id, out string file) ? LoadSprite(file) : null;

        private static ShopCatalog EnsureCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null)
            {
                EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));
                catalog = ScriptableObject.CreateInstance<ShopCatalog>();
                catalog.ResetToDesignValues();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
                Debug.Log($"Catálogo de la tienda creado en {CatalogPath}.");
            }

            // Pone los iconos que falten y pasa los datos del formato antiguo ("Daño 6 · Muy rápida · 90 hits")
            // al nuevo ("Daño: 6", uno por línea). Lo que se haya editado con el formato nuevo no se toca.
            var design = ScriptableObject.CreateInstance<ShopCatalog>();
            design.ResetToDesignValues();
            foreach (ShopItem item in catalog.items)
            {
                if (item == null) continue;
                if (item.icon == null) item.icon = IconFor(item.id);

                ShopItem fresh = design.Find(item.id);
                if (fresh != null && item.stats != null && item.stats.Contains("·"))
                {
                    item.stats = fresh.stats;
                    item.description = fresh.description;
                }
            }
            Object.DestroyImmediate(design);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static MerchantCatalog EnsureMerchantCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MerchantCatalog>(MerchantCatalogPath);
            if (catalog == null)
            {
                EnsureFolder(Path.GetDirectoryName(MerchantCatalogPath).Replace('\\', '/'));
                catalog = ScriptableObject.CreateInstance<MerchantCatalog>();
                catalog.ResetToDesignValues();
                AssetDatabase.CreateAsset(catalog, MerchantCatalogPath);
                Debug.Log($"Catálogo del Mercader creado en {MerchantCatalogPath}.");
            }

            foreach (MerchantItem item in catalog.items)
            {
                if (item != null && item.icon == null) item.icon = IconFor(item.id);
            }
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        // ================================================================== sprites

        private static Vector4 BorderFor(string file)
        {
            if (file.StartsWith("hud_marco_9slice") || file == "hud_barra_marco" ||
                file.StartsWith("tienda_fila_") || file.StartsWith("tienda_pestana_")) return new Vector4(3, 3, 3, 3);
            if (file == "hud_jefe_marco") return new Vector4(9, 4, 9, 4);
            if (file == "hud_durabilidad_marco") return new Vector4(1, 1, 1, 1);
            if (file == "hud_cursor_seleccion") return new Vector4(6, 6, 6, 6);
            if (file == "hud_separador" || file == "tienda_separador_largo") return new Vector4(5, 0, 5, 0);
            if (file.StartsWith("aviso_marco_")) return new Vector4(4, 4, 4, 4);
            if (file == "opc_riel") return new Vector4(2, 2, 2, 2);
            if (file == "cartel_banda") return new Vector4(0, 8, 0, 8);
            return Vector4.zero;
        }

        private static void ConfigureSprites()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string folder in SpriteFolders)
                {
                    string path = $"{UiRoot}/{folder}";
                    if (!AssetDatabase.IsValidFolder(path)) continue;

                    foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                    {
                        string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                        if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer)) continue;

                        Vector4 border = BorderFor(Path.GetFileNameWithoutExtension(assetPath));
                        if (importer.textureType == TextureImporterType.Sprite &&
                            importer.spriteImportMode == SpriteImportMode.Single &&
                            Mathf.Approximately(importer.spritePixelsPerUnit, 16) &&
                            importer.filterMode == FilterMode.Point &&
                            importer.spriteBorder == border) continue;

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

                // Las fuentes se usan como textura (atlas de TextMeshPro), no como sprite.
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{UiRoot}/Fuentes" }))
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer)) continue;
                    if (importer.textureType == TextureImporterType.Default && importer.filterMode == FilterMode.Point) continue;

                    importer.textureType = TextureImporterType.Default;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static Sprite LoadSprite(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;

            foreach (string folder in SpriteFolders)
            {
                Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiRoot}/{folder}/{fileName}.png");
                if (direct != null) return direct;
            }

            foreach (string guid in AssetDatabase.FindAssets(fileName + " t:Sprite", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == fileName)
                    return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            Debug.LogError($"No se encontró el sprite '{fileName}' en {UiRoot}.");
            return null;
        }

        // ================================================================== fuente pixel (BMFont → TextMeshPro)

        /// <summary>
        /// Crea (o actualiza) un TMP_FontAsset estático a partir de un .fnt de BMFont en formato texto.
        /// pointSize = lineHeight, así con fontSize = lineHeight cada píxel del arte mide 1 unidad.
        /// </summary>
        private static TMP_FontAsset BuildPixelFont(string fntName, string assetName)
        {
            string fntPath = $"{UiRoot}/Fuentes/{fntName}.fnt";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{UiRoot}/Fuentes/{fntName}.png");
            if (!File.Exists(fntPath) || texture == null)
            {
                Debug.LogWarning($"No se encontró {fntPath} o su PNG: se usará la fuente por defecto de TextMeshPro.");
                return null;
            }

            int size = 0, lineHeight = 0, baseLine = 0, scaleW = texture.width, scaleH = texture.height;
            var chars = new List<int[]>(); // id, x, y, w, h, xoffset, yoffset, xadvance
            foreach (string line in File.ReadAllLines(fntPath))
            {
                if (line.StartsWith("info ")) size = Field(line, "size");
                else if (line.StartsWith("common "))
                {
                    lineHeight = Field(line, "lineHeight");
                    baseLine = Field(line, "base");
                    scaleW = Field(line, "scaleW");
                    scaleH = Field(line, "scaleH");
                }
                else if (line.StartsWith("char "))
                {
                    chars.Add(new[]
                    {
                        Field(line, "id"), Field(line, "x"), Field(line, "y"), Field(line, "width"), Field(line, "height"),
                        Field(line, "xoffset"), Field(line, "yoffset"), Field(line, "xadvance")
                    });
                }
            }

            EnsureFolder(FontsFolder);
            string assetPath = $"{FontsFolder}/{assetName}.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            bool isNew = font == null;
            if (isNew) font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            font.name = assetName;

            var face = new FaceInfo
            {
                familyName = assetName,
                styleName = "Regular",
                pointSize = lineHeight,
                scale = 1,
                lineHeight = lineHeight,
                ascentLine = baseLine,
                capLine = size,
                meanLine = Mathf.Max(1, size - 1),
                baseline = 0,
                descentLine = baseLine - lineHeight,
                superscriptOffset = baseLine,
                superscriptSize = 0.5f,
                subscriptOffset = -1,
                subscriptSize = 0.5f,
                underlineOffset = -1,
                underlineThickness = 1,
                strikethroughOffset = Mathf.Max(1, size / 2),
                strikethroughThickness = 1,
                tabWidth = 4 * Mathf.Max(1, size),
            };
            font.faceInfo = face;

            font.glyphTable.Clear();
            font.characterTable.Clear();
            foreach (int[] c in chars)
            {
                var glyph = new Glyph((uint)c[0],
                    new GlyphMetrics(c[3], c[4], c[5], baseLine - c[6], c[7]),
                    new GlyphRect(c[1], scaleH - c[2] - c[4], c[3], c[4]), 1f, 0);
                font.glyphTable.Add(glyph);
                font.characterTable.Add(new TMP_Character((uint)c[0], font, glyph));
            }

            font.atlasTextures = new[] { texture };
            SetInternal(font, "atlasWidth", scaleW);
            SetInternal(font, "atlasHeight", scaleH);
            SetInternal(font, "atlasPadding", 0);
            SetInternal(font, "atlasRenderMode", GlyphRenderMode.RASTER_HINTED);
            SetInternal(font, "version", "1.1.0");

            Material material = font.material;
            bool newMaterial = material == null;
            if (newMaterial)
            {
                Shader shader = Shader.Find("TextMeshPro/Bitmap") ?? Shader.Find("TextMeshPro/Mobile/Bitmap");
                material = new Material(shader) { name = assetName + " Material" };
            }
            material.SetTexture("_MainTex", texture);
            font.material = material;

            if (isNew) AssetDatabase.CreateAsset(font, assetPath);
            if (newMaterial) AssetDatabase.AddObjectToAsset(material, font);

            font.ReadFontAssetDefinition();
            EditorUtility.SetDirty(font);
            return font;
        }

        private static int Field(string line, string key)
        {
            Match m = Regex.Match(line, @"\b" + key + @"=(-?\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        }

        private static void SetInternal(object target, string property, object value)
        {
            PropertyInfo info = target.GetType().GetProperty(property,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = info?.GetSetMethod(true);
            if (setter != null) setter.Invoke(target, new[] { value });
            else Debug.LogWarning($"TMP_FontAsset: no se pudo asignar {property}.");
        }

        // ================================================================== ayudantes de maquetación

        /// <summary>Canvas a 480 × 270 con el Panel (lo que se muestra / oculta), el fondo oscuro y la "Pantalla"
        /// de 480 × 270 donde se colocan las cosas con las coordenadas de las maquetas.</summary>
        private static RectTransform NewScreen(GameObject root, string canvasName, int order, out RectTransform panel)
        {
            Canvas canvas = NewCanvas(canvasName, root.transform, order);

            panel = NewRect("Panel", canvas.transform);
            Stretch(panel, 0, 0, 0, 0);

            RectTransform dim = NewRect("Oscurecer", panel);
            Stretch(dim, 0, 0, 0, 0);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.55f);
            dimImage.raycastTarget = true;

            RectTransform screen = NewRect("Pantalla", panel);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.anchoredPosition = Vector2.zero;
            screen.sizeDelta = new Vector2(480, 270);
            return screen;
        }

        /// <summary>Contenedor del tamaño de la pantalla (para páginas y grupos que se activan juntos).</summary>
        private static RectTransform Page(RectTransform parent, string name)
        {
            RectTransform rect = NewRect(name, parent);
            Stretch(rect, 0, 0, 0, 0);
            return rect;
        }

        /// <summary>Rectángulo con la esquina superior izquierda en (x, y) del padre, y hacia abajo.</summary>
        private static RectTransform Box(RectTransform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>Imagen; sin tamaño usa el del sprite. Los sprites con borde se dibujan en 9-slice.</summary>
        private static Image Img(RectTransform parent, string name, string sprite, float x, float y,
            float w = -1, float h = -1, bool raycast = false)
        {
            Sprite s = LoadSprite(sprite);
            if (w < 0) w = s != null ? s.rect.width : 16;
            if (h < 0) h = s != null ? s.rect.height : 16;

            RectTransform rect = Box(parent, name, x, y, w, h);
            Image image = AddImage(rect, s);
            image.raycastTarget = raycast;
            if (s == null) image.enabled = false;
            return image;
        }

        private static Image AddImage(RectTransform rect, Sprite sprite)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Texto con la fuente pixel, en mayúsculas. (x, y) es donde empieza la parte de arriba de las letras
        /// en la maqueta: la fuente reserva 2 px encima para las tildes.
        /// </summary>
        private static TMP_Text Txt(RectTransform parent, string name, string text, float x, float y, float w,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft, Color? color = null,
            bool wrap = false, float height = 9f, float pitch = 9f)
        {
            RectTransform rect = Box(parent, name, x, y - 2, w, Mathf.Max(9f, height));

            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = TextSize;
            tmp.fontStyle = FontStyles.UpperCase;
            tmp.color = color ?? UiColors.Bone;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.lineSpacing = (pitch - 9f) * 100f / 9f; // TMP mide el interlineado en centésimas de em
            tmp.extraPadding = false;
            tmp.raycastTarget = false;
            tmp.richText = true;
            return tmp;
        }

        /// <summary>Atajo de teclado de las maquetas: tecla (hud_tecla) + texto. Con button = true se puede pulsar con el ratón.</summary>
        private static (GameObject root, Button button, TMP_Text label) KeyHint(RectTransform parent, string name,
            string key, string label, float x, float y, bool button)
        {
            float width = 12 + 6 * label.Length;
            RectTransform rect = Box(parent, name, x, y, width, 10);
            Img(rect, "Tecla", "hud_tecla", 0, 0);
            Txt(rect, "Letra", key, 0, 3, 9, TextAlignmentOptions.Top, KeyInk);
            TMP_Text text = Txt(rect, "Texto", label, 12, 3, width - 12);

            Button b = null;
            if (button)
            {
                Image hit = rect.gameObject.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0f);
                b = rect.gameObject.AddComponent<Button>();
                b.targetGraphic = hit;
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
            }
            return (rect.gameObject, b, text);
        }

        /// <summary>Botón con los sprites del arte: {nombre}_normal, _hover (también al seleccionar) y _pulsado.</summary>
        private static Button SpriteButton(RectTransform parent, string name, string sprite, float x, float y, bool centered = false)
        {
            Sprite normal = LoadSprite(sprite + "_normal");
            Sprite hover = LoadSprite(sprite + "_hover");
            Sprite pressed = LoadSprite(sprite + "_pulsado");
            if (normal == null || hover == null || pressed == null) return null;

            if (centered) x -= Mathf.Floor(normal.rect.width / 2f);
            Image image = Img(parent, name, sprite + "_normal", x, y, raycast: true);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = hover,
                selectedSprite = hover,
                pressedSprite = pressed
            };
            return button;
        }

        private static void Chain(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = items[(i - 1 + items.Length) % items.Length],
                    selectOnDown = items[(i + 1) % items.Length]
                };
            }
        }

        private static Canvas NewCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = _uiLayer;
            go.transform.SetParent(parent, false);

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

        private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Asigna campos [SerializeField] privados: objetos, arrays de objetos, bool, int, float o enum (como int).</summary>
        private static void Bind(Object target, params (string field, object value)[] pairs)
        {
            var so = new SerializedObject(target);
            foreach ((string field, object value) in pairs)
            {
                SerializedProperty p = so.FindProperty(field);
                if (p == null)
                {
                    Debug.LogError($"{target.GetType().Name} no tiene el campo {field}.");
                    continue;
                }

                switch (value)
                {
                    case null: p.objectReferenceValue = null; break;
                    case Object[] array:
                        p.arraySize = array.Length;
                        for (int i = 0; i < array.Length; i++)
                            p.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                        break;
                    case Object obj: p.objectReferenceValue = obj; break;
                    case string text: p.stringValue = text; break;
                    case bool b: p.boolValue = b; break;
                    case float f: p.floatValue = f; break;
                    case int n:
                        if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = n;
                        else p.intValue = n;
                        break;
                    default: Debug.LogError($"Tipo no soportado para {field}."); break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string folder, string name)
        {
            string path = $"{folder}/{name}.prefab";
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
