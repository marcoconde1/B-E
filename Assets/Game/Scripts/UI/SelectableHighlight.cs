using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Resalta una fila (por ejemplo "Música" en Opciones) cuando su deslizador o casilla está seleccionado:
    /// pinta de rojo sus textos y muestra el fondo / las esquinas de selección. Al pasar el ratón también la selecciona.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class SelectableHighlight : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [SerializeField] private Graphic[] _targets;
        [SerializeField] private Color _normalColor = new Color32(0xec, 0xe0, 0xcc, 0xff);
        [SerializeField] private Color _selectedColor = new Color32(0xe2, 0x41, 0x4f, 0xff);

        [Tooltip("Objetos que solo se ven con la fila seleccionada (fondo tienda_fila_seleccionada, esquinas del cursor...).")]
        [SerializeField] private GameObject[] _showWhenSelected;

        [Tooltip("Imágenes que cambian a su sprite \"hover\" (por ejemplo la perilla del deslizador).")]
        [SerializeField] private Image[] _hoverImages;
        [SerializeField] private Sprite[] _normalSprites;
        [SerializeField] private Sprite[] _hoverSprites;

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
            if (_targets != null)
            {
                foreach (Graphic target in _targets)
                {
                    if (target != null)
                        target.color = selected ? _selectedColor : _normalColor;
                }
            }

            if (_showWhenSelected != null)
            {
                foreach (GameObject go in _showWhenSelected)
                {
                    if (go != null) go.SetActive(selected);
                }
            }

            if (_hoverImages != null)
            {
                for (int i = 0; i < _hoverImages.Length; i++)
                {
                    Sprite[] source = selected ? _hoverSprites : _normalSprites;
                    if (_hoverImages[i] != null && source != null && i < source.Length && source[i] != null)
                        _hoverImages[i].sprite = source[i];
                }
            }
        }
    }
}
