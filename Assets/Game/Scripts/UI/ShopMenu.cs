using System;
using System.Collections.Generic;
using Game.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Tienda del menú principal (los Altares del Hub): se gastan Esencias de los Caídos en mejoras
    /// permanentes, habilidades y desbloqueos de armas y armaduras.
    /// Va en la raíz del prefab "MenuTienda". Se abre con Open() y se cierra con Esc o "Volver".
    /// Q / E (o LB / RB en el mando) cambian de pestaña.
    /// </summary>
    public class ShopMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private ShopCatalog _catalog;

        [Header("Pestañas (en orden: Mejoras, Habilidades, Armas, Armaduras)")]
        [SerializeField] private Button[] _tabButtons;
        [SerializeField] private TMP_Text[] _tabLabels;

        [Header("Lista")]
        [SerializeField] private RectTransform _listParent;
        [SerializeField] private ShopRow _rowTemplate;

        [Header("Detalle")]
        [SerializeField] private TMP_Text _detailName;
        [SerializeField] private TMP_Text _detailDescription;
        [SerializeField] private TMP_Text _detailStats;
        [SerializeField] private TMP_Text _detailCost;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private Button _buyButton;

        [Header("Otros")]
        [SerializeField] private TMP_Text _essencesText;
        [SerializeField] private Button _backButton;

        private static readonly Color TabNormal = new Color32(0x8a, 0x7f, 0x78, 0xff);
        private static readonly Color TabActive = new Color32(0xe2, 0x41, 0x4f, 0xff);
        private static readonly Color MessageGood = new Color32(0xb0, 0x6a, 0xd0, 0xff);
        private static readonly Color MessageBad = new Color32(0xe2, 0x41, 0x4f, 0xff);

        public event Action Closed;
        public bool IsOpen => _panel != null && _panel.activeSelf;
        public int ClosedOnFrame { get; private set; } = -1;

        private readonly List<ShopRow> _rows = new List<ShopRow>();
        private ShopCategory _currentTab = ShopCategory.Mejoras;
        private ShopRow _currentRow;
        private GameObject _returnSelection;
        private int _openedOnFrame = -1;

        private void Awake()
        {
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                ShopCategory category = (ShopCategory)i;
                _tabButtons[i].onClick.AddListener(() => ShowTab(category));

                // Las pestañas se usan con ratón o Q/E: no entran en la navegación con flechas.
                _tabButtons[i].navigation = new Navigation { mode = Navigation.Mode.None };
            }

            _buyButton.onClick.AddListener(BuyCurrent);
            _backButton.onClick.AddListener(Close);
            _rowTemplate.gameObject.SetActive(false);
            _panel.SetActive(false);
        }

        private void OnEnable() => PlayerProgress.Changed += RefreshAll;
        private void OnDisable() => PlayerProgress.Changed -= RefreshAll;

        public void Open(GameObject returnSelection = null)
        {
            if (_catalog == null)
            {
                Debug.LogError("ShopMenu: falta asignar el CatalogoTienda.");
                return;
            }

            EventSystem eventSystem = EventSystem.current;
            _returnSelection = returnSelection != null
                ? returnSelection
                : (eventSystem != null ? eventSystem.currentSelectedGameObject : null);

            _panel.SetActive(true);
            _openedOnFrame = Time.frameCount;
            _message.text = "";
            ShowTab(ShopCategory.Mejoras);
        }

        public void Close()
        {
            if (!IsOpen) return;

            _panel.SetActive(false);
            ClosedOnFrame = Time.frameCount;
            Closed?.Invoke();

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_returnSelection);
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedOnFrame) return;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) ||
                Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                Close();
                return;
            }

            int tabCount = Enum.GetValues(typeof(ShopCategory)).Length;
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4))
                ShowTab((ShopCategory)(((int)_currentTab + tabCount - 1) % tabCount));
            else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5))
                ShowTab((ShopCategory)(((int)_currentTab + 1) % tabCount));

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == null && _rows.Count > 0)
                eventSystem.SetSelectedGameObject((_currentRow != null ? _currentRow : _rows[0]).gameObject);
        }

        public void ShowTab(ShopCategory category)
        {
            _currentTab = category;

            for (int i = 0; i < _tabLabels.Length; i++)
                _tabLabels[i].color = i == (int)category ? TabActive : TabNormal;

            // Borrar las filas anteriores y crear las de esta pestaña.
            foreach (ShopRow row in _rows)
                Destroy(row.gameObject);
            _rows.Clear();
            _currentRow = null;

            foreach (ShopItem item in _catalog.ItemsIn(category))
            {
                ShopRow row = Instantiate(_rowTemplate, _listParent);
                row.name = "Fila_" + item.id;
                RectTransform rect = (RectTransform)row.transform;
                RectTransform template = (RectTransform)_rowTemplate.transform;
                rect.anchoredPosition = template.anchoredPosition + new Vector2(0f, -template.sizeDelta.y * _rows.Count);

                row.gameObject.SetActive(true);
                row.Bind(item, OnRowSelected, OnRowSubmitted);
                _rows.Add(row);
            }

            SetupNavigation();
            _message.text = "";

            if (_rows.Count > 0 && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_rows[0].gameObject);
        }

        private void SetupNavigation()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = _rows[(i - 1 + _rows.Count) % _rows.Count].Button,
                    selectOnDown = _rows[(i + 1) % _rows.Count].Button,
                    selectOnRight = _buyButton
                };
            }
            UpdateSideNavigation();
        }

        // Comprar y Volver vuelven a la fila que estaba seleccionada.
        private void UpdateSideNavigation()
        {
            Selectable row = _currentRow != null ? _currentRow.Button : (_rows.Count > 0 ? _rows[0].Button : null);

            _buyButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = row,
                selectOnUp = row,
                selectOnDown = _backButton
            };
            _backButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = row,
                selectOnUp = _buyButton.gameObject.activeSelf ? _buyButton : row
            };
        }

        private void OnRowSelected(ShopRow row)
        {
            if (_currentRow != row) _message.text = "";
            _currentRow = row;
            UpdateDetail();
        }

        // Enter o clic sobre una fila: el cursor pasa al botón Comprar.
        private void OnRowSubmitted(ShopRow row)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_buyButton.gameObject);
        }

        private void BuyCurrent()
        {
            if (_currentRow == null) return;

            ShopItem item = _currentRow.Item;
            int cost = PlayerProgress.NextCost(item);
            PurchaseResult result = PlayerProgress.TryBuy(item);

            switch (result)
            {
                case PurchaseResult.Ok:
                    ShowMessage(item.MaxLevel > 1
                        ? $"{item.displayName} sube a nivel {PlayerProgress.GetLevel(item.id)}."
                        : $"{item.displayName} desbloqueado.", true);
                    break;
                case PurchaseResult.Initial:
                    ShowMessage("Ya viene desbloqueado desde el inicio.", false);
                    break;
                case PurchaseResult.AlreadyOwned:
                    ShowMessage("Ya lo tienes.", false);
                    break;
                case PurchaseResult.MaxLevel:
                    ShowMessage("Ya está al nivel máximo.", false);
                    break;
                case PurchaseResult.NotEnoughEssences:
                    ShowMessage($"Te faltan {cost - PlayerProgress.Essences} Esencias.", false);
                    break;
            }

            RefreshAll();
        }

        private void ShowMessage(string text, bool good)
        {
            _message.text = text;
            _message.color = good ? MessageGood : MessageBad;
        }

        private void RefreshAll()
        {
            if (_essencesText != null)
                _essencesText.text = PlayerProgress.Essences.ToString();

            foreach (ShopRow row in _rows)
                row.Refresh();

            UpdateDetail();
        }

        private void UpdateDetail()
        {
            if (_essencesText != null)
                _essencesText.text = PlayerProgress.Essences.ToString();

            if (_currentRow == null)
            {
                _detailName.text = "";
                _detailDescription.text = "";
                _detailStats.text = "";
                _detailCost.text = "";
                SetBuyVisible(false);
                UpdateSideNavigation();
                return;
            }

            ShopItem item = _currentRow.Item;
            _detailName.text = item.displayName;
            _detailDescription.text = item.description;
            _detailStats.text = item.stats;

            int level = PlayerProgress.GetLevel(item.id);
            int cost = PlayerProgress.NextCost(item);

            if (item.IsInitial)
                _detailCost.text = "Disponible desde el inicio";
            else if (cost < 0)
                _detailCost.text = item.MaxLevel > 1 ? $"Nivel {level}/{item.MaxLevel} (máximo)" : "Desbloqueado";
            else if (item.MaxLevel > 1)
                _detailCost.text = $"Nivel {level}/{item.MaxLevel} · Siguiente: {cost} Esencias";
            else
                _detailCost.text = $"Costo: {cost} Esencias";

            SetBuyVisible(cost >= 0);
            _buyButton.targetGraphic.color = PlayerProgress.CanBuy(item) == PurchaseResult.Ok
                ? Color.white
                : new Color(1f, 1f, 1f, 0.4f);

            UpdateSideNavigation();
        }

        // Si no se puede comprar más, se oculta Comprar (y el cursor no se queda en un botón invisible).
        private void SetBuyVisible(bool visible)
        {
            if (_buyButton.gameObject.activeSelf == visible) return;

            EventSystem eventSystem = EventSystem.current;
            bool wasSelected = eventSystem != null && eventSystem.currentSelectedGameObject == _buyButton.gameObject;
            _buyButton.gameObject.SetActive(visible);

            if (!visible && wasSelected && _currentRow != null)
                eventSystem.SetSelectedGameObject(_currentRow.gameObject);
        }
    }
}
