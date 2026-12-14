using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Game.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Controla el menú principal: qué botón empieza seleccionado y qué hace cada botón.
    /// Ponlo en un objeto vacío llamado "MenuController".
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Tooltip("Nombre EXACTO de la escena con la que empieza una partida nueva (la Historia) (debe estar en Build Profiles > Scene List).")]
        [SerializeField] private string _gameSceneName = "Hub";

        [Tooltip("Escena a la que lleva Continuar una partida que ya existe (se salta la historia).")]
        [SerializeField] private string _hubSceneName = "Hub";

        [Tooltip("Botón que aparece seleccionado al abrir el menú (Jugar).")]
        [SerializeField] private GameObject _firstSelected;

        [Header("Opciones")]
        [Tooltip("El prefab MenuOpciones que pusiste en la escena.")]
        [SerializeField] private OptionsMenu _optionsMenu;

        [Tooltip("El botón Opciones: vuelve a quedar seleccionado al cerrar las opciones.")]
        [SerializeField] private GameObject _optionsButton;

        [Header("Créditos")]
        [Tooltip("El objeto PanelCreditos (con el script CreditsPanel).")]
        [SerializeField] private CreditsPanel _creditsPanel;

        [Tooltip("El botón Créditos: vuelve a quedar seleccionado al cerrar los créditos.")]
        [SerializeField] private GameObject _creditsButton;

        private GameObject _lastSelected;

        private void Awake()
        {
            // Si al regenerar los prefabs se pierde la referencia, buscamos las opciones en la escena.
            if (_optionsMenu == null) _optionsMenu = FindAnyObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        }

        private void Start()
        {
            if (_creditsPanel != null)
            {
                _creditsPanel.gameObject.SetActive(false);
                _creditsPanel.Closed += OnCreditsClosed;
            }

            Select(_firstSelected);
        }

        private void OnDestroy()
        {
            if (_creditsPanel != null)
                _creditsPanel.Closed -= OnCreditsClosed;
        }

        private void Update()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return;

            // Mientras se ven los créditos o las opciones no tocamos la selección de los botones.
            if (_creditsPanel != null && _creditsPanel.gameObject.activeSelf) return;
            if (Pantallas.Abierta) return;
            if (_optionsMenu != null && _optionsMenu.IsOpen) return;

            // Si el jugador hace clic en el fondo se pierde la selección:
            // la recuperamos para que siempre haya un botón marcado con el cristal.
            if (eventSystem.currentSelectedGameObject == null)
                Select(_lastSelected != null ? _lastSelected : _firstSelected);
            else
                _lastSelected = eventSystem.currentSelectedGameObject;
        }

        private void Select(GameObject target)
        {
            if (target != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target);
        }

        // ---- Funciones para el OnClick() de cada botón ----

        /// <summary>Jugar: abre la pantalla de partidas (tres ranuras: continuar, nueva o borrar).</summary>
        public void Play()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Pantallas.Partidas(Jugar, () => Select(_lastSelected != null ? _lastSelected : _firstSelected));
        }

        private void Jugar(int ranura, bool nueva)
        {
            if (nueva) Game.Progress.PlayerProgress.NuevaPartida(ranura);
            else Game.Progress.PlayerProgress.Usar(ranura);
            Game.Progress.RunState.ResetRun(); // la run empieza limpia al entrar en una partida
            // Partida nueva: con la historia; continuar: directo al Hub.
            bool hub = !nueva && Application.CanStreamedLevelBeLoaded(_hubSceneName);
            Pantallas.CargarEscena(hub ? _hubSceneName : _gameSceneName);
        }

        public void Options()
        {
            if (_optionsMenu != null)
                _optionsMenu.Open(_optionsButton);
            else
                Debug.LogWarning("Falta asignar el MenuOpciones en el MenuController.");
        }

        public void Credits()
        {
            if (_creditsPanel == null)
            {
                Debug.LogWarning("Falta asignar el PanelCreditos en el MenuController.");
                return;
            }

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);

            _creditsPanel.Open();
        }

        public void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnCreditsClosed()
        {
            Select(_creditsButton != null ? _creditsButton : _firstSelected);
        }
    }
}
