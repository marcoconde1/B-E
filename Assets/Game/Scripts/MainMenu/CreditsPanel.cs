using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Panel de créditos: el texto sube solo de abajo hacia arriba, de 1 en 1 píxel.
    /// - Mantener Espacio, Enter o clic izquierdo: va más rápido.
    /// - Esc, Retroceso, clic derecho o botón B del mando: vuelve al menú.
    /// - Al terminar el texto, vuelve al menú solo.
    /// Va en el objeto PanelCreditos (que empieza desactivado).
    /// </summary>
    public class CreditsPanel : MonoBehaviour
    {
        [Tooltip("Zona visible del texto (el objeto con RectMask2D).")]
        [SerializeField] private RectTransform _viewport;

        [Tooltip("El texto de los créditos (hijo del viewport, ancla y pivote arriba al centro).")]
        [SerializeField] private RectTransform _content;

        [Tooltip("Velocidad de subida en píxeles del juego por segundo.")]
        [SerializeField] private float _pixelsPerSecond = 14f;

        [Tooltip("Multiplicador de velocidad al mantener Espacio / Enter / clic.")]
        [SerializeField] private float _fastMultiplier = 4f;

        /// <summary>Se lanza al cerrar el panel (lo usa el MainMenuController para volver a seleccionar el botón).</summary>
        public event Action Closed;

        private float _offset;
        private bool _ignoreInputThisFrame;

        public void Open()
        {
            // Los créditos son los de la maqueta (Pantallas): este panel ya no se muestra.
            Game.UI.Pantallas.Creditos(Close);
            return;
#pragma warning disable CS0162

            gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);

            _offset = 0f;
            _ignoreInputThisFrame = true; // para que el Enter/clic que abrió el panel no cuente
            ApplyPosition();
#pragma warning restore CS0162
        }

        public void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void Update()
        {
            if (_ignoreInputThisFrame)
            {
                _ignoreInputThisFrame = false;
                return;
            }

            if (Input.GetButtonDown("Cancel") || Input.GetKeyDown(KeyCode.Backspace) || Input.GetMouseButtonDown(1) || Controles.MenuVolver)
            {
                Close();
                return;
            }

            bool fast = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0);
            _offset += _pixelsPerSecond * (fast ? _fastMultiplier : 1f) * Time.unscaledDeltaTime;

            // Cuando el final del texto sale por arriba, se cierra solo.
            float total = _viewport.rect.height + _content.rect.height;
            if (_offset >= total)
            {
                Close();
                return;
            }

            ApplyPosition();
        }

        private void ApplyPosition()
        {
            // Empieza con el texto justo debajo de la zona visible y sube.
            float y = -_viewport.rect.height + Mathf.Floor(_offset);
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, y);
        }
    }
}
