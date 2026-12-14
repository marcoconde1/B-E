using Game.Progress;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Menú de pausa (maqueta_pausa): Continuar, Opciones, Abandonar run y Salir.
    /// Esc, P o Start (mando) pausa y reanuda. No se abre mientras hay una tienda u Opciones abiertas.
    /// Va en la raíz del prefab "MenuPausa", que trae dentro su propio MenuOpciones.
    /// Basta con arrastrar el prefab a cualquier escena de juego.
    /// Otros scripts pueden consultar PauseMenu.IsPaused (por ejemplo para no leer controles en pausa).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _optionsButton;
        [Tooltip("\"Abandonar run\": pierde la run actual y vuelve al menú principal.")]
        [SerializeField] private Button _mainMenuButton;
        [Tooltip("\"Salir\": cierra el juego.")]
        [SerializeField] private Button _quitButton;
        [SerializeField] private OptionsMenu _optionsMenu;

        [Tooltip("Nombre EXACTO de la escena del menú principal.")]
        [SerializeField] private string _mainMenuScene = "MainMenu";

        public static bool IsPaused { get; private set; }

        /// <summary>Texto del diálogo de "Abandonar run" (maqueta_confirmacion).</summary>
        public const string TextoAbandonar = "PERDERÁS TODOS LOS CRISTALES,\nLAS POCIONES Y LAS MEJORAS\nTEMPORALES DE ESTA RUN.";

        private void Awake()
        {
            EnsureEventSystem();

            _resumeButton.onClick.AddListener(Resume);
            _optionsButton.onClick.AddListener(OpenOptions);
            _mainMenuButton.onClick.AddListener(GoToMainMenu);
            if (_quitButton != null) _quitButton.onClick.AddListener(Quit);

            if (_optionsMenu != null)
                _optionsMenu.Closed += OnOptionsClosed;

            _panel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_optionsMenu != null)
                _optionsMenu.Closed -= OnOptionsClosed;

            // Por si se cambia de escena estando en pausa.
            if (IsPaused)
            {
                Time.timeScale = 1f;
                IsPaused = false;
            }
        }

        private void Update()
        {
            // Mientras están abiertas las opciones (o se acaban de cerrar con Esc) no hacemos nada.
            if (_optionsMenu != null && (_optionsMenu.IsOpen || _optionsMenu.ClosedOnFrame == Time.frameCount))
                return;

            // Ni con una tienda abierta (o recién cerrada con Esc).
            if (UiModal.BlocksInput) return;

            bool pausePressed = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) ||
                                Input.GetKeyDown(KeyCode.JoystickButton7);

            if (pausePressed)
            {
                if (IsPaused) { Game.Audio.Sonido.MenuVolver(); Resume(); }
                else { Game.Audio.Sonido.MenuAceptar(); Pause(); }
                return;
            }

            // Mantener siempre un botón seleccionado mientras está en pausa.
            if (IsPaused && _panel.activeSelf && EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == null)
            {
                EventSystem.current.SetSelectedGameObject(_resumeButton.gameObject);
            }
        }

        public void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            _panel.SetActive(true);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_resumeButton.gameObject);
        }

        public void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            _panel.SetActive(false);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void OpenOptions()
        {
            _panel.SetActive(false);
            _optionsMenu.Open(_optionsButton.gameObject);
        }

        private void OnOptionsClosed()
        {
            if (IsPaused)
                _panel.SetActive(true);
        }

        // "Abandonar run": primero pregunta (se pierden los Cristales, las pociones y las mejoras de la run).
        private void GoToMainMenu()
        {
            _panel.SetActive(false);
            Pantallas.Confirmar("¿ABANDONAR LA RUN?", TextoAbandonar, AbandonRun, () =>
            {
                if (!IsPaused) return;
                _panel.SetActive(true);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_mainMenuButton.gameObject);
            });
        }

        private void AbandonRun()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            RunState.ResetRun();
            Pantallas.CargarEscena(_mainMenuScene);
        }

        private void Quit()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Si la escena no tiene EventSystem (por ejemplo Zona 1), crea uno para que funcionen los botones.</summary>
        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
