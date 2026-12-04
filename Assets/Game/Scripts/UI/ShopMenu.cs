using System.Collections.Generic;
using Game.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Los Altares (tienda del menú principal / Hub): se gastan Esencias de los Caídos en
    /// Vitalidad, Corrupción, desbloqueos de la Armería y Habilidades.
    /// Va en la raíz del prefab "MenuTienda". Teclas: A / D pestaña, E desbloquear o mejorar,
    /// R equipar habilidad, Q salir.
    /// </summary>
    public class ShopMenu : ShopPanel
    {
        private const int TabVitalidad = 0, TabCorrupcion = 1, TabArmeria = 2, TabHabilidades = 3, TabCount = 4;

        [SerializeField] private ShopCatalog _catalog;
        [Tooltip("Para mostrar a cuánto vende el Mercader cada arma y armadura.")]
        [SerializeField] private MerchantCatalog _merchantCatalog;

        [Header("Pestañas (Vitalidad, Corrupción, Armería, Habilidades)")]
        [SerializeField] private Button[] _tabButtons;
        [SerializeField] private TMP_Text[] _tabLabels;
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabInactive;

        [Header("Páginas")]
        [SerializeField] private GameObject _upgradePage;
        [SerializeField] private GameObject _armoryPage;
        [SerializeField] private GameObject _skillsPage;
        [SerializeField] private GameObject _detailPanel;

        [Header("Vitalidad / Corrupción")]
        [SerializeField] private Image _upIcon;
        [SerializeField] private TMP_Text _upName;
        [SerializeField] private TMP_Text _upDescription;
        [SerializeField] private Image[] _upPips;
        [SerializeField] private Sprite _pipBlood;
        [SerializeField] private Sprite _pipEssence;
        [SerializeField] private Sprite _pipEmpty;
        [SerializeField] private TMP_Text _upStatLabel;
        [SerializeField] private TMP_Text _upStatValue;
        [SerializeField] private GameObject _upCostRow;
        [SerializeField] private TMP_Text _upCostLabel;
        [SerializeField] private TMP_Text _upCost;
        [SerializeField] private Button _upgradeButton;

        [Header("Armería y Habilidades")]
        [SerializeField] private ShopRow _cellTemplate;
        [SerializeField] private RectTransform _weaponGrid;
        [SerializeField] private RectTransform _armorGrid;
        [SerializeField] private RectTransform _skillGrid;
        [SerializeField] private Image[] _equippedIcons;
        [SerializeField] private Sprite _badgeSlot1;
        [SerializeField] private Sprite _badgeSlot2;
        [SerializeField] private int _columns = 6;

        [Header("Detalle")]
        [SerializeField] private TMP_Text _detailName;
        [SerializeField] private TMP_Text _detailStatLabels;
        [SerializeField] private TMP_Text _detailStatValues;
        [SerializeField] private TMP_Text _detailDescription;
        [SerializeField] private GameObject _detailCostRow;
        [SerializeField] private TMP_Text _detailCost;
        [SerializeField] private GameObject _actionHint;
        [SerializeField] private TMP_Text _actionHintLabel;
        [SerializeField] private GameObject _equipHint;
        [SerializeField] private TMP_Text _equipHintLabel;

        [Header("Pie")]
        [SerializeField] private TMP_Text _essencesText;

        private readonly List<ShopRow> _weaponCells = new List<ShopRow>();
        private readonly List<ShopRow> _armorCells = new List<ShopRow>();
        private readonly List<ShopRow> _skillCells = new List<ShopRow>();
        private bool _built;
        private int _tab;
        private ShopRow _current;
        private ShopRow _lastArmory;
        private ShopRow _lastSkill;
        private GameObject _pendingSelection;

        protected override void Awake()
        {
            base.Awake();

            for (int i = 0; i < _tabButtons.Length; i++)
            {
                int tab = i;
                _tabButtons[i].onClick.AddListener(() => ShowTab(tab));
                // Las pestañas se cambian con A / D o con el ratón: no entran en la navegación.
                _tabButtons[i].navigation = new Navigation { mode = Navigation.Mode.None };
            }

            if (_upgradeButton != null)
            {
                _upgradeButton.onClick.AddListener(UpgradeCurrent);
                _upgradeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            if (_cellTemplate != null) _cellTemplate.gameObject.SetActive(false);
        }

        private void OnEnable() => PlayerProgress.Changed += Refresh;
        private void OnDisable() => PlayerProgress.Changed -= Refresh;

        protected override GameObject DefaultSelection
        {
            get
            {
                switch (_tab)
                {
                    case TabArmeria:
                        return Pick(_lastArmory, _weaponCells.Count > 0 ? _weaponCells[0] : null);
                    case TabHabilidades:
                        return Pick(_lastSkill, _skillCells.Count > 0 ? _skillCells[0] : null);
                    default:
                        return _upgradeButton != null ? _upgradeButton.gameObject : null;
                }
            }
        }

        private static GameObject Pick(ShopRow preferred, ShopRow fallback)
        {
            ShopRow row = preferred != null ? preferred : fallback;
            return row != null ? row.gameObject : null;
        }

        protected override void OnOpened()
        {
            if (_catalog == null)
            {
                Debug.LogError("ShopMenu: falta asignar el CatalogoTienda.");
                Close();
                return;
            }

            BuildCells();
            ShowTab(TabVitalidad);
        }

        protected override void HandleInput()
        {
            if (UiInput.TabPrev) ShowTab((_tab + TabCount - 1) % TabCount);
            else if (UiInput.TabNext) ShowTab((_tab + 1) % TabCount);
            else if (UiInput.Alt) EquipCurrent();
        }

        // El módulo de UI también navega con A / D: tras cambiar de pestaña fijamos la selección al final del frame.
        private void LateUpdate()
        {
            if (_pendingSelection == null || !IsOpen) return;
            Select(_pendingSelection);
            _pendingSelection = null;
        }

        // ---------- Pestañas ----------

        public void ShowTab(int tab)
        {
            _tab = tab;

            for (int i = 0; i < _tabButtons.Length; i++)
            {
                bool active = i == tab;
                if (_tabButtons[i].targetGraphic is Image image && _tabActive != null)
                    image.sprite = active ? _tabActive : _tabInactive;
                if (i < _tabLabels.Length && _tabLabels[i] != null)
                    _tabLabels[i].color = active ? UiColors.Bone : UiColors.Metal;
            }

            bool upgrade = tab == TabVitalidad || tab == TabCorrupcion;
            if (_upgradePage != null) _upgradePage.SetActive(upgrade);
            if (_armoryPage != null) _armoryPage.SetActive(tab == TabArmeria);
            if (_skillsPage != null) _skillsPage.SetActive(tab == TabHabilidades);
            if (_detailPanel != null) _detailPanel.SetActive(!upgrade);

            _current = null;
            ClearMessage();
            Refresh();

            _pendingSelection = DefaultSelection;
            Select(_pendingSelection);
        }

        // ---------- Celdas ----------

        private void BuildCells()
        {
            if (_built || _cellTemplate == null) return;
            _built = true;

            Fill(ShopCategory.Armas, _weaponGrid, _weaponCells);
            Fill(ShopCategory.Armaduras, _armorGrid, _armorCells);
            Fill(ShopCategory.Habilidades, _skillGrid, _skillCells);

            var armoryLines = new List<List<ShopRow>>();
            armoryLines.AddRange(Chunk(_weaponCells));
            armoryLines.AddRange(Chunk(_armorCells));
            LinkGrid(armoryLines);
            LinkGrid(Chunk(_skillCells));
        }

        private void Fill(ShopCategory category, RectTransform parent, List<ShopRow> cells)
        {
            if (parent == null) return;

            foreach (ShopItem item in _catalog.ItemsIn(category))
            {
                ShopRow cell = Instantiate(_cellTemplate, parent);
                cell.name = "Celda_" + item.id;
                cell.gameObject.SetActive(true);
                cell.Data = item;
                cell.SetIcon(item.icon);
                cell.SetTexts(item.displayName);
                cell.Selected += OnCellSelected;
                cell.Button.onClick.AddListener(() => ActOn(cell));
                cells.Add(cell);
            }
        }

        private List<List<ShopRow>> Chunk(List<ShopRow> cells)
        {
            var lines = new List<List<ShopRow>>();
            int columns = Mathf.Max(1, _columns);
            for (int i = 0; i < cells.Count; i += columns)
                lines.Add(cells.GetRange(i, Mathf.Min(columns, cells.Count - i)));
            return lines;
        }

        private static void LinkGrid(List<List<ShopRow>> lines)
        {
            for (int l = 0; l < lines.Count; l++)
            {
                List<ShopRow> line = lines[l];
                for (int c = 0; c < line.Count; c++)
                {
                    line[c].Button.navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = c > 0 ? line[c - 1].Button : null,
                        selectOnRight = c < line.Count - 1 ? line[c + 1].Button : null,
                        selectOnUp = l > 0 ? At(lines[l - 1], c) : null,
                        selectOnDown = l < lines.Count - 1 ? At(lines[l + 1], c) : null
                    };
                }
            }
        }

        private static Selectable At(List<ShopRow> line, int column) =>
            line.Count == 0 ? null : line[Mathf.Min(column, line.Count - 1)].Button;

        private void OnCellSelected(ShopRow cell)
        {
            if (_current != cell) ClearMessage();
            _current = cell;

            if (_skillCells.Contains(cell)) _lastSkill = cell;
            else _lastArmory = cell;

            UpdateDetail();
        }

        // ---------- Acciones ----------

        private void UpgradeCurrent()
        {
            ShopItem item = UpgradeItem();
            if (item == null) return;
            Buy(item);
        }

        /// <summary>E, Enter o clic sobre una celda: desbloquear (o equipar si ya es tuya).</summary>
        private void ActOn(ShopRow cell)
        {
            if (!(cell.Data is ShopItem item)) return;

            if (!PlayerProgress.IsOwned(item))
                Buy(item);
            else if (item.category == ShopCategory.Habilidades)
                Equip(item);
            else
                ShowMessage(item.IsInitial ? "Es tu equipo inicial." : "Ya está desbloqueado.", false);
        }

        private void EquipCurrent()
        {
            if (_tab != TabHabilidades || _current == null || !(_current.Data is ShopItem item)) return;

            if (PlayerProgress.IsOwned(item)) Equip(item);
            else ShowMessage("Primero tienes que desbloquearla.", false);
        }

        private void Equip(ShopItem item)
        {
            PlayerProgress.CycleEquip(item.id);
            int slot = PlayerProgress.EquippedSlot(item.id);
            ShowMessage(slot < 0 ? $"{item.displayName} desequipada." : $"{item.displayName} equipada en {Roman(slot)}.", true);
        }

        private void Buy(ShopItem item)
        {
            int cost = PlayerProgress.NextCost(item);
            switch (PlayerProgress.TryBuy(item))
            {
                case PurchaseResult.Ok:
                    ShowMessage(item.MaxLevel > 1
                        ? $"{item.displayName} sube a nivel {PlayerProgress.GetLevel(item.id)}."
                        : $"{item.displayName} desbloqueado.", true);
                    break;
                case PurchaseResult.MaxLevel:
                    ShowMessage("Ya está al nivel máximo.", false);
                    break;
                case PurchaseResult.NotEnoughEssences:
                    ShowMessage($"Te faltan {cost - PlayerProgress.Essences} Esencias.", false);
                    break;
                default:
                    ShowMessage("Ya lo tienes.", false);
                    break;
            }
            Refresh();
        }

        // ---------- Pintar ----------

        private ShopItem UpgradeItem() =>
            _catalog == null ? null
            : _catalog.Find(_tab == TabCorrupcion ? ShopCatalog.IdCorrupcion : ShopCatalog.IdVitalidad);

        private void Refresh()
        {
            if (!IsOpen) return;

            if (_essencesText != null) _essencesText.text = PlayerProgress.Essences.ToString();

            foreach (ShopRow cell in _weaponCells) RefreshCell(cell);
            foreach (ShopRow cell in _armorCells) RefreshCell(cell);
            foreach (ShopRow cell in _skillCells) RefreshCell(cell);

            if (_equippedIcons != null)
            {
                for (int slot = 0; slot < _equippedIcons.Length; slot++)
                {
                    if (_equippedIcons[slot] == null) continue;
                    ShopItem skill = _catalog.Find(PlayerProgress.GetEquipped(slot));
                    _equippedIcons[slot].sprite = skill != null ? skill.icon : null;
                    _equippedIcons[slot].enabled = skill != null && skill.icon != null;
                }
            }

            RefreshUpgradePage();
            UpdateDetail();
        }

        private void RefreshCell(ShopRow cell)
        {
            if (!(cell.Data is ShopItem item)) return;

            bool owned = PlayerProgress.IsOwned(item);
            cell.SetLocked(!owned);

            int cost = PlayerProgress.NextCost(item);
            cell.SetPrice(owned || cost < 0 ? null : cost.ToString(),
                cost <= PlayerProgress.Essences ? UiColors.Bone : UiColors.NoMoney);

            int slot = item.category == ShopCategory.Habilidades ? PlayerProgress.EquippedSlot(item.id) : -1;
            cell.SetBadge(slot == 0 ? _badgeSlot1 : slot == 1 ? _badgeSlot2 : null);
        }

        private void RefreshUpgradePage()
        {
            if (_tab != TabVitalidad && _tab != TabCorrupcion) return;

            ShopItem item = UpgradeItem();
            if (item == null) return;

            bool vitality = _tab == TabVitalidad;
            int level = PlayerProgress.GetLevel(item.id);
            int cost = PlayerProgress.NextCost(item);

            if (_upIcon != null)
            {
                _upIcon.sprite = item.icon;
                _upIcon.enabled = item.icon != null;
            }
            if (_upName != null) _upName.text = item.displayName;
            if (_upDescription != null) _upDescription.text = item.description;

            if (_upPips != null)
            {
                for (int i = 0; i < _upPips.Length; i++)
                {
                    if (_upPips[i] == null) continue;
                    _upPips[i].gameObject.SetActive(i < item.MaxLevel);
                    _upPips[i].sprite = i < level ? (vitality ? _pipBlood : _pipEssence) : _pipEmpty;
                }
            }

            int current = vitality ? PlayerProgress.MaxHealth : PlayerProgress.MaxCorruption;
            int step = vitality ? PlayerProgress.HealthPerLevel : PlayerProgress.CorruptionPerLevel;
            if (_upStatLabel != null) _upStatLabel.text = vitality ? "Vida máxima" : "Corrupción máxima";
            if (_upStatValue != null)
            {
                _upStatValue.text = cost < 0
                    ? current.ToString()
                    : $"{current} <color={UiColors.Hex(UiColors.Blood)}>> {current + step}</color>";
            }

            if (_upCostRow != null) _upCostRow.SetActive(cost >= 0);
            if (_upCostLabel != null) _upCostLabel.text = "Siguiente nivel";
            if (_upCost != null)
            {
                _upCost.text = cost >= 0 ? cost.ToString() : "";
                _upCost.color = cost <= PlayerProgress.Essences ? UiColors.Bone : UiColors.NoMoney;
            }
            if (_upgradeButton != null)
            {
                TMP_Text label = _upgradeButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = cost >= 0 ? "Mejorar" : "Nivel máximo";
            }
        }

        private void UpdateDetail()
        {
            if (_tab != TabArmeria && _tab != TabHabilidades) return;

            ShopItem item = _current != null ? _current.Data as ShopItem : null;
            if (item == null)
            {
                SetText(_detailName, "");
                SetText(_detailStatLabels, "");
                SetText(_detailStatValues, "");
                SetText(_detailDescription, "");
                if (_detailCostRow != null) _detailCostRow.SetActive(false);
                if (_actionHint != null) _actionHint.SetActive(false);
                if (_equipHint != null) _equipHint.SetActive(false);
                return;
            }

            bool owned = PlayerProgress.IsOwned(item);
            int cost = PlayerProgress.NextCost(item);
            bool skill = item.category == ShopCategory.Habilidades;

            SetText(_detailName, item.displayName);
            SplitStats(item.stats, out string labels, out string values);
            SetText(_detailStatLabels, labels);
            SetText(_detailStatValues, values);
            SetText(_detailDescription, skill ? item.description : ArmoryNote(item, owned));

            if (_detailCostRow != null) _detailCostRow.SetActive(!owned && cost >= 0);
            if (_detailCost != null)
            {
                _detailCost.text = cost >= 0 ? cost.ToString() : "";
                _detailCost.color = cost <= PlayerProgress.Essences ? UiColors.Bone : UiColors.NoMoney;
            }

            if (_actionHint != null) _actionHint.SetActive(!owned);
            if (_actionHintLabel != null) _actionHintLabel.text = "Desbloquear";

            if (_equipHint != null) _equipHint.SetActive(skill && owned);
            if (_equipHintLabel != null)
            {
                int slot = PlayerProgress.EquippedSlot(item.id);
                _equipHintLabel.text = slot < 0 ? "Equipar en I / II"
                    : slot == 0 ? "Pasar a II" : "Quitar";
            }
        }

        private string ArmoryNote(ShopItem item, bool owned)
        {
            if (item.IsInitial) return item.description + "\nEquipo inicial del guerrero.";

            MerchantItem sold = _merchantCatalog != null ? _merchantCatalog.Find(item.id) : null;
            if (sold == null) return item.description;

            return owned
                ? $"Ya puedes comprarla al Mercader por {sold.price} Cristales."
                : $"Al desbloquearla podrás comprarla al Mercader por {sold.price} Cristales.";
        }

        private static void SplitStats(string stats, out string labels, out string values)
        {
            var l = new System.Text.StringBuilder();
            var v = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(stats))
            {
                foreach (string raw in stats.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    int colon = line.IndexOf(':');
                    l.AppendLine(colon >= 0 ? line.Substring(0, colon).Trim() : line);
                    v.AppendLine(colon >= 0 ? line.Substring(colon + 1).Trim() : "");
                }
            }
            labels = l.ToString().TrimEnd();
            values = v.ToString().TrimEnd();
        }

        private static string Roman(int slot) => slot == 0 ? "I" : "II";

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null) text.text = value;
        }
    }
}
