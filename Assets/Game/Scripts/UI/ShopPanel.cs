using Game.Audio;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Base de las tres tiendas (Altares, Mercader, Forja): abrir y cerrar, pausar el juego,
    /// tecla Q / Esc para salir, mantener siempre algo seleccionado y la línea de mensajes.
    /// </summary>
    public abstract class ShopPanel : MonoBehaviour
    {
        [SerializeField] protected GameObject _panel;

        [Tooltip("El atajo \"Q SALIR\" de la esquina: también se puede pulsar con el ratón.")]
        [SerializeField] protected Button _closeButton;

        [SerializeField] protected TMP_Text _message;

        [Tooltip("Detiene el juego (Time.timeScale = 0) mientras está abierta. Desactívalo en el menú principal.")]
        [SerializeField] protected bool _pauseGame = true;

        public event Action Closed;

        /// <summary>Si detiene el juego al abrirse. Se puede cambiar antes de Open() (por ejemplo los Altares del Hub).</summary>
        public bool PauseGame
        {
            get => _pauseGame;
            set { if (!IsOpen) _pauseGame = value; }
        }

        public bool IsOpen => _panel != null && _panel.activeSelf;

        /// <summary>Frame en el que se cerró, para que nadie lea el mismo Esc / Q dos veces.</summary>
        public int ClosedOnFrame { get; private set; } = -1;

        protected int OpenedOnFrame { get; private set; } = -1;

        private GameObject _returnSelection;
        private float _previousTimeScale = 1f;

        protected virtual void Awake()
        {
            if (_closeButton != null)
                _closeButton.onClick.AddListener(Close);

            if (_panel != null)
                _panel.SetActive(false);
        }

        protected virtual void OnDestroy()
        {
            if (!IsOpen) return;
            UiModal.Pop();
            if (_pauseGame) Time.timeScale = 1f;
        }

        public void Open(GameObject returnSelection = null)
        {
            if (IsOpen || _panel == null) return;

            EventSystem eventSystem = EventSystem.current;
            _returnSelection = returnSelection != null
                ? returnSelection
                : (eventSystem != null ? eventSystem.currentSelectedGameObject : null);

            _panel.SetActive(true);
            OpenedOnFrame = Time.frameCount;
            UiModal.Push();

            // Solo en Play: fuera de Play el valor se guardaría en los ajustes del proyecto.
            if (_pauseGame && Application.isPlaying)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            ClearMessage();
            OnOpened();
        }

        public void Close()
        {
            if (!IsOpen) return;

            _panel.SetActive(false);
            UiModal.Pop();
            if (_pauseGame && Application.isPlaying) Time.timeScale = _previousTimeScale;

            ClosedOnFrame = Time.frameCount;
            OnClosed();
            Closed?.Invoke();
            Select(_returnSelection);
        }

        protected virtual void Update()
        {
            if (!IsOpen || Time.frameCount == OpenedOnFrame) return;

            if (UiInput.Back)
            {
                Sonido.MenuVolver();
                Close();
                return;
            }

            if (UiInput.Action) OnActionKey();
            HandleInput();

            EventSystem eventSystem = EventSystem.current;
            if (IsOpen && eventSystem != null && eventSystem.currentSelectedGameObject == null)
                Select(DefaultSelection);
        }

        /// <summary>Al abrir: rellenar la tienda y seleccionar el primer elemento.</summary>
        protected abstract void OnOpened();

        protected virtual void OnClosed() { }

        /// <summary>
        /// Tecla E: pulsa el botón seleccionado (lo mismo que Enter o el botón A del mando).
        /// </summary>
        protected virtual void OnActionKey()
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            if (selected == null || !selected.transform.IsChildOf(_panel.transform)) return;

            Button button = selected.GetComponent<Button>();
            if (button != null && button.IsInteractable()) button.onClick.Invoke();
        }

        /// <summary>Teclas propias de cada tienda (A / D, R...).</summary>
        protected virtual void HandleInput() { }

        /// <summary>Lo que se selecciona si se pierde la selección (clic en el fondo).</summary>
        protected abstract GameObject DefaultSelection { get; }

        protected void ShowMessage(string text, bool good)
        {
            if (good) Sonido.Efecto(Sonido.Sfx.Compra);
            if (_message == null) return;
            _message.text = text;
            _message.color = good ? UiColors.Essence : UiColors.Blood;
        }

        protected void ClearMessage()
        {
            if (_message != null) _message.text = "";
        }

        protected static void Select(GameObject target)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target);
        }
    }
}
