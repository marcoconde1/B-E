using System.Collections.Generic;
using Game.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Mercader Errante: se compran pociones, armas y armaduras con Cristales de Sangre durante la run.
    /// Las armas y armaduras solo se pueden comprar si están desbloqueadas en los Altares.
    /// Va en la raíz del prefab "MenuMercader". Se abre con un ShopTrigger. E comprar, Q salir.
    /// </summary>
    public class MerchantMenu : ShopPanel
    {
        [SerializeField] private MerchantCatalog _catalog;
        [Tooltip("Para saber qué armas y armaduras están desbloqueadas.")]
        [SerializeField] private ShopCatalog _shopCatalog;

        [Header("Lista")]
        [SerializeField] private ShopRow _rowTemplate;
        [SerializeField] private RectTransform _listContent;
        [SerializeField] private float _rowPitch = 22f;
        [SerializeField] private int _visibleRows = 6;
        [SerializeField] private GameObject _moreAbove;
        [SerializeField] private GameObject _moreBelow;

        [Header("Detalle")]
        [SerializeField] private Image _detailIcon;
        [SerializeField] private TMP_Text _detailName;
        [SerializeField] private TMP_Text _detailDescription;
        [SerializeField] private TMP_Text _detailInfo;
        [SerializeField] private GameObject _detailPriceRow;
        [SerializeField] private TMP_Text _detailPrice;
        [SerializeField] private GameObject _buyHint;

        [Header("Pie")]
        [SerializeField] private TMP_Text _crystalsText;

        private readonly List<ShopRow> _rows = new List<ShopRow>();
        private ShopRow _current;
        private int _firstVisible;
        private Vector2 _contentOrigin;

        protected override GameObject DefaultSelection =>
            _current != null ? _current.gameObject : (_rows.Count > 0 ? _rows[0].gameObject : null);

        protected override void Awake()
        {
            base.Awake();
            if (_rowTemplate != null) _rowTemplate.gameObject.SetActive(false);
            if (_listContent != null) _contentOrigin = _listContent.anchoredPosition;
        }

        private void OnEnable()
        {
            RunState.Changed += Refresh;
            PlayerProgress.Changed += Refresh;
        }

        private void OnDisable()
        {
            RunState.Changed -= Refresh;
            PlayerProgress.Changed -= Refresh;
        }

        protected override void OnOpened()
        {
            if (_catalog == null)
            {
                Debug.LogError("MerchantMenu: falta asignar el CatalogoMercader.");
                Close();
                return;
            }

            BuildRows();
            _current = null;
            _firstVisible = 0;
            Refresh();
            Select(DefaultSelection);
        }

        private void BuildRows()
        {
            foreach (ShopRow row in _rows) Destroy(row.gameObject);
            _rows.Clear();

            foreach (MerchantItem item in _catalog.ForSale())
            {
                ShopRow row = Instantiate(_rowTemplate, _listContent);
                row.name = "Fila_" + item.id;
                row.gameObject.SetActive(true);
                row.Data = item;
                row.SetIcon(item.icon);
                row.SetTexts(item.displayName);
                row.Selected += OnRowSelected;
                row.Button.onClick.AddListener(() => Buy(row));

                RectTransform rect = (RectTransform)row.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -_rowPitch * _rows.Count);
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = _rows[(i - 1 + _rows.Count) % _rows.Count].Button,
                    selectOnDown = _rows[(i + 1) % _rows.Count].Button
                };
            }
        }

        private void OnRowSelected(ShopRow row)
        {
            if (_current != row) ClearMessage();
            _current = row;
            ScrollTo(_rows.IndexOf(row));
            UpdateDetail();
        }

        private void ScrollTo(int index)
        {
            if (index < 0 || _listContent == null) return;

            int visible = Mathf.Max(1, _visibleRows);
            if (index < _firstVisible) _firstVisible = index;
            else if (index >= _firstVisible + visible) _firstVisible = index - visible + 1;

            _listContent.anchoredPosition = _contentOrigin + new Vector2(0f, _firstVisible * _rowPitch);
            if (_moreAbove != null) _moreAbove.SetActive(_firstVisible > 0);
            if (_moreBelow != null) _moreBelow.SetActive(_firstVisible + visible < _rows.Count);
        }

        private bool IsUnlocked(MerchantItem item) =>
            item.kind == MerchantItemKind.Pocion || PlayerProgress.IsUnlocked(item.id, _shopCatalog);

        private void Buy(ShopRow row)
        {
            if (!(row.Data is MerchantItem item)) return;

            if (!IsUnlocked(item))
            {
                ShowMessage("Desbloquéalo antes en los Altares.", false);
                return;
            }

            if (item.kind == MerchantItemKind.Pocion && RunState.TotalPotions >= RunState.MaxPotions)
            {
                ShowMessage($"No puedes llevar más de {RunState.MaxPotions} pociones.", false);
                return;
            }

            if (IsEquipped(item))
            {
                ShowMessage(item.kind == MerchantItemKind.Arma ? "Ya llevas esta arma." : "Ya lo llevas equipado.", false);
                return;
            }

            if (item.kind == MerchantItemKind.Arma && WeaponPickup.CompraEnSuelo(item.id))
            {
                ShowMessage("Ya está en el suelo: ve a recogerla.", false);
                return;
            }

            if (!RunState.TrySpend(item.price))
            {
                ShowMessage($"Te faltan {item.price - RunState.Crystals} Cristales.", false);
                return;
            }

            switch (item.kind)
            {
                case MerchantItemKind.Pocion: RunState.AddPotion(item.id); break;
                case MerchantItemKind.Arma: SoltarArma(item); break;
                default: RunState.EquipArmor(item.id, item.maxHits); break;
            }
            ShowMessage(item.kind != MerchantItemKind.Arma ? $"Compraste {item.displayName}."
                : RunState.HasFreeWeaponSlot ? $"Compraste {item.displayName}. Está en el suelo: pasa por encima."
                : $"Compraste {item.displayName}. Pulsa E encima para cambiarla.", true);
        }

        // El Mercader deja el arma en el suelo delante del jugador; se equipa al pasar por encima.
        private static void SoltarArma(MerchantItem item)
        {
            // El arma tal cual (el mismo arte que en la mano), no el icono de la tienda.
            var jugador = FindAnyObjectByType<_Scripts.Player.PlayerAttack>();
            Sprite sprite = jugador != null ? jugador.SpriteDeArma(item.id) : null;
            WeaponPickup.SoltarCompra(item.id, item.maxHits, sprite);
        }

        private static bool IsEquipped(MerchantItem item) =>
            (item.kind == MerchantItemKind.Arma && RunState.HasWeapon(item.id)) ||
            (item.kind == MerchantItemKind.Armadura && RunState.ArmorId == item.id);

        private void Refresh()
        {
            if (!IsOpen) return;

            if (_crystalsText != null) _crystalsText.text = RunState.Crystals.ToString();

            foreach (ShopRow row in _rows)
            {
                if (!(row.Data is MerchantItem item)) continue;
                bool unlocked = IsUnlocked(item);
                row.SetLocked(!unlocked);
                row.SetPrice(unlocked ? item.price.ToString() : null,
                    item.price <= RunState.Crystals ? UiColors.Bone : UiColors.NoMoney);
            }

            UpdateDetail();
        }

        private void UpdateDetail()
        {
            MerchantItem item = _current != null ? _current.Data as MerchantItem : null;

            if (_detailIcon != null)
            {
                _detailIcon.sprite = item?.icon;
                _detailIcon.enabled = item?.icon != null;
            }
            if (_detailName != null) _detailName.text = item?.displayName ?? "";
            if (_detailDescription != null) _detailDescription.text = item?.description ?? "";

            bool unlocked = item != null && IsUnlocked(item);
            if (_detailInfo != null) _detailInfo.text = item == null ? "" : Info(item, unlocked);
            if (_detailPriceRow != null) _detailPriceRow.SetActive(unlocked);
            if (_detailPrice != null && item != null)
            {
                _detailPrice.text = item.price.ToString();
                _detailPrice.color = item.price <= RunState.Crystals ? UiColors.Bone : UiColors.NoMoney;
            }
            if (_buyHint != null) _buyHint.SetActive(unlocked);
        }

        private string Info(MerchantItem item, bool unlocked)
        {
            if (!unlocked) return "Bloqueado: desbloquéalo en los Altares.";

            switch (item.kind)
            {
                case MerchantItemKind.Pocion:
                    return $"Llevas {RunState.TotalPotions}/{RunState.MaxPotions} pociones";
                case MerchantItemKind.Arma:
                    return IsEquipped(item) ? "Ya la llevas"
                        : RunState.HasFreeWeaponSlot ? $"{item.maxHits} hits, segunda arma"
                        : $"{item.maxHits} hits, cambia la de la mano";
                default:
                    return IsEquipped(item) ? "La llevas equipada" : $"{item.maxHits} hits, sustituye tu armadura";
            }
        }
    }
}
