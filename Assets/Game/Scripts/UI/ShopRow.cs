using System;
using Game.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Una fila de la lista de la tienda: nombre a la izquierda y estado o costo a la derecha.
    /// La crea el ShopMenu a partir de la plantilla "PlantillaFila".
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ShopRow : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _state;
        [SerializeField] private Image _essenceIcon;

        private static readonly Color Bone = new Color32(0xec, 0xe0, 0xcc, 0xff);
        private static readonly Color BoneDark = new Color32(0x8a, 0x7f, 0x78, 0xff);
        private static readonly Color Blood = new Color32(0xe2, 0x41, 0x4f, 0xff);
        private static readonly Color BloodDark = new Color32(0xa3, 0x18, 0x2d, 0xff);

        public ShopItem Item { get; private set; }
        public Button Button => GetComponent<Button>();

        private Action<ShopRow> _onSelected;
        private bool _selected;

        public void Bind(ShopItem item, Action<ShopRow> onSelected, Action<ShopRow> onSubmit)
        {
            Item = item;
            _onSelected = onSelected;

            Button.onClick.RemoveAllListeners();
            Button.onClick.AddListener(() => onSubmit(this));

            _selected = false;
            Refresh();
        }

        public void Refresh()
        {
            if (Item == null) return;

            _name.text = Item.displayName;
            bool owned = PlayerProgress.IsOwned(Item);
            int cost = PlayerProgress.NextCost(Item);
            int level = PlayerProgress.GetLevel(Item.id);

            if (Item.IsInitial)
            {
                SetState("Inicial", BoneDark, false);
            }
            else if (cost < 0)
            {
                SetState(Item.MaxLevel > 1 ? "Nv máx" : "Tuyo", BoneDark, false);
            }
            else
            {
                string prefix = Item.MaxLevel > 1 ? $"Nv {level}/{Item.MaxLevel}  " : "";
                SetState(prefix + cost, cost <= PlayerProgress.Essences ? Bone : BloodDark, true);
            }

            _name.color = _selected ? Blood : (owned && cost < 0 ? BoneDark : Bone);
        }

        private void SetState(string text, Color color, bool showIcon)
        {
            _state.text = text;
            _state.color = color;
            if (_essenceIcon != null) _essenceIcon.enabled = showIcon;
        }

        public void OnSelect(BaseEventData eventData)
        {
            _selected = true;
            Refresh();
            _onSelected?.Invoke(this);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
