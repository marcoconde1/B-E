using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Casilla de Opciones con los 4 sprites del arte: vacía / marcada, normal / hover (seleccionada).
    /// Va en el mismo objeto que el Toggle.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class SpriteToggle : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image _box;
        [SerializeField] private Sprite _offNormal;
        [SerializeField] private Sprite _offHover;
        [SerializeField] private Sprite _onNormal;
        [SerializeField] private Sprite _onHover;

        private Toggle _toggle;
        private bool _selected;

        private void Awake()
        {
            _toggle = GetComponent<Toggle>();
            _toggle.onValueChanged.AddListener(_ => Apply());
        }

        private void OnEnable()
        {
            EventSystem eventSystem = EventSystem.current;
            _selected = eventSystem != null && eventSystem.currentSelectedGameObject == gameObject;
            Apply();
        }

        // SetIsOnWithoutNotify no lanza onValueChanged: el LateUpdate lo mantiene al día.
        private void LateUpdate() => Apply();

        public void OnSelect(BaseEventData eventData)
        {
            _selected = true;
            Apply();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _selected = false;
            Apply();
        }

        private void Apply()
        {
            if (_box == null || _toggle == null) return;
            Sprite sprite = _toggle.isOn
                ? (_selected ? _onHover : _onNormal)
                : (_selected ? _offHover : _offNormal);
            if (sprite != null && _box.sprite != sprite) _box.sprite = sprite;
        }
    }
}
