using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Pinta de rojo los textos de una fila (por ejemplo "Música") cuando su deslizador o casilla
    /// está seleccionado. Al pasar el ratón por encima también lo selecciona.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class SelectableHighlight : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [SerializeField] private Graphic[] _targets;
        [SerializeField] private Color _normalColor = new Color32(0xec, 0xe0, 0xcc, 0xff);
        [SerializeField] private Color _selectedColor = new Color32(0xe2, 0x41, 0x4f, 0xff);

        public void SetTargets(Graphic[] targets)
        {
            _targets = targets;
        }

        private void OnEnable()
        {
            EventSystem eventSystem = EventSystem.current;
            Apply(eventSystem != null && eventSystem.currentSelectedGameObject == gameObject);
        }

        public void OnSelect(BaseEventData eventData) => Apply(true);

        public void OnDeselect(BaseEventData eventData) => Apply(false);

        public void OnPointerEnter(PointerEventData eventData)
        {
            Selectable selectable = GetComponent<Selectable>();
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        private void Apply(bool selected)
        {
            if (_targets == null) return;

            foreach (Graphic target in _targets)
            {
                if (target != null)
                    target.color = selected ? _selectedColor : _normalColor;
            }
        }
    }
}
