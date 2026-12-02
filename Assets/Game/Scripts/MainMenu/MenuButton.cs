using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Va en cada botón del menú (Play, Options, Exit).
    /// - Al pasar el ratón, el botón pasa a estar "seleccionado" (así ratón y teclado/mando no marcan dos botones a la vez).
    /// - Al seleccionarse, mueve el cristal (cursor) a su izquierda.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class MenuButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [Tooltip("El objeto Cursor (menu_cursor_cristal). Debe estar en el mismo padre que los botones.")]
        [SerializeField] private RectTransform _cursor;

        [Tooltip("Posición del cristal respecto a la esquina superior izquierda del botón, en píxeles del juego.")]
        [SerializeField] private Vector2 _cursorOffset = new Vector2(-11f, -3f);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (_cursor == null) return;

            RectTransform rect = (RectTransform)transform;
            _cursor.anchoredPosition = rect.anchoredPosition + _cursorOffset;
        }
    }
}
