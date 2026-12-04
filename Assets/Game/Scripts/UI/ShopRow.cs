using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Un elemento seleccionable de las tiendas: sirve tanto para las filas de lista (Mercader, Forja)
    /// como para las celdas de 20 × 20 de los Altares. Todas las partes son opcionales.
    /// Al seleccionarse cambia el fondo (tienda_fila_seleccionada) y muestra las esquinas del cursor.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ShopRow : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [Header("Fondo")]
        [SerializeField] private Image _background;
        [SerializeField] private Sprite _normalSprite;
        [SerializeField] private Sprite _selectedSprite;
        [SerializeField] private Sprite _lockedSprite;

        [Tooltip("Esquinas de hud_cursor_seleccion: solo se ven con la fila seleccionada.")]
        [SerializeField] private GameObject _selectionMarker;

        [Header("Contenido")]
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;
        [SerializeField] private TMP_Text _price;
        [SerializeField] private Image _priceIcon;
        [SerializeField] private GameObject _lock;
        [SerializeField] private Image _badge;

        [Tooltip("Pinta el título de rojo al seleccionar (filas de Opciones).")]
        [SerializeField] private bool _redTitleWhenSelected;

        public event Action<ShopRow> Selected;

        public Button Button => GetComponent<Button>();
        public bool IsSelected { get; private set; }
        public bool IsLocked { get; private set; }

        /// <summary>Lo que representa la fila (un ShopItem, un MerchantItem, un índice...).</summary>
        public object Data { get; set; }

        private bool _hasPrice;

        private void OnEnable() => ApplyVisuals();

        public void SetIcon(Sprite sprite)
        {
            if (_icon == null) return;
            _icon.sprite = sprite;
            _icon.enabled = sprite != null;
        }

        public void SetTexts(string title, string subtitle = null)
        {
            if (_title != null) _title.text = title ?? "";
            if (_subtitle != null) _subtitle.text = subtitle ?? "";
        }

        /// <param name="text">Vacío o null oculta el precio y su icono.</param>
        public void SetPrice(string text, Color color)
        {
            bool visible = !string.IsNullOrEmpty(text);
            if (_price != null)
            {
                _price.text = visible ? text : "";
                _price.color = color;
            }
            if (_priceIcon != null) _priceIcon.enabled = visible;
            _hasPrice = visible;
            if (_lock != null) _lock.SetActive(IsLocked && !_hasPrice);
        }

        public void SetLocked(bool locked)
        {
            IsLocked = locked;
            // El candado solo se ve si no hay precio (en la Forja una acción "no disponible" sigue mostrando su precio).
            if (_lock != null) _lock.SetActive(locked && !_hasPrice);
            ApplyVisuals();
        }

        public void SetBadge(Sprite sprite)
        {
            if (_badge == null) return;
            _badge.sprite = sprite;
            _badge.enabled = sprite != null;
        }

        public void OnSelect(BaseEventData eventData)
        {
            IsSelected = true;
            ApplyVisuals();
            Selected?.Invoke(this);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            IsSelected = false;
            ApplyVisuals();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Button.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        private void ApplyVisuals()
        {
            if (_background != null)
            {
                Sprite sprite = IsSelected && _selectedSprite != null ? _selectedSprite
                    : IsLocked && _lockedSprite != null ? _lockedSprite
                    : _normalSprite != null ? _normalSprite : _background.sprite;
                _background.sprite = sprite;
            }

            if (_selectionMarker != null) _selectionMarker.SetActive(IsSelected);

            if (_title != null)
                _title.color = IsSelected && _redTitleWhenSelected ? UiColors.Blood
                    : IsLocked ? UiColors.Metal : UiColors.Bone;

            if (_icon != null)
                _icon.color = IsLocked ? new Color(0.45f, 0.45f, 0.45f, 1f) : Color.white;
        }
    }
}
