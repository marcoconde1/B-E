using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Menú de opciones reutilizable (menú principal y pausa). Teclas: W / S fila, A / D valor, E cambiar, Q volver.
    /// Va en la raíz del prefab "MenuOpciones", que siempre está activa; lo que se muestra u oculta es el hijo "Panel".
    ///
    /// Uso desde otro script:
    ///   optionsMenu.Open(botonQueVuelveASeleccionarse);
    ///   optionsMenu.Closed += ...;   // aviso al cerrar
    /// </summary>
    public class OptionsMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;

        [Header("Controles")]
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Toggle _fullscreenToggle;
        [SerializeField] private Button _backButton;

        [Header("Textos de porcentaje (opcionales)")]
        [SerializeField] private TMP_Text _masterValue;
        [SerializeField] private TMP_Text _musicValue;
        [SerializeField] private TMP_Text _sfxValue;

        /// <summary>Se lanza al cerrar el menú.</summary>
        public event Action Closed;

        public bool IsOpen => _panel != null && _panel.activeSelf;

        /// <summary>Frame en el que se cerró: sirve para que la pausa no lea el mismo Esc dos veces.</summary>
        public int ClosedOnFrame { get; private set; } = -1;

        private const int Steps = 10; // los deslizadores van de 0 a 10 (de 10 % en 10 %)

        private GameObject _returnSelection;
        private int _openedOnFrame = -1;

        private void Awake()
        {
            SetupSlider(_masterSlider, GameSettings.SetMasterVolume, _masterValue);
            SetupSlider(_musicSlider, GameSettings.SetMusicVolume, _musicValue);
            SetupSlider(_sfxSlider, GameSettings.SetSfxVolume, _sfxValue);

            if (_fullscreenToggle != null)
                _fullscreenToggle.onValueChanged.AddListener(GameSettings.SetFullscreen);

            if (_backButton != null)
            {
                // El atajo "Q VOLVER" de la esquina: se pulsa con Q / Esc o con el ratón.
                _backButton.onClick.AddListener(Close);
                _backButton.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            CrearBotonControles();

            if (_panel != null)
                _panel.SetActive(false);
        }

        /// <summary>
        /// "C CONTROLES" entre "E Cambiar" y "Q Volver" (copia del atajo de volver): abre la pantalla para cambiar
        /// las teclas y los botones del mando. Con el mando se abre con Y.
        /// </summary>
        private void CrearBotonControles()
        {
            if (_backButton == null || _backButton.transform.parent.Find("Btn_Controles") != null) return;
            GameObject go = Instantiate(_backButton.gameObject, _backButton.transform.parent);
            go.name = "Btn_Controles";
            var r = (RectTransform)go.transform;
            var atras = (RectTransform)_backButton.transform;
            r.anchoredPosition = atras.anchoredPosition - new Vector2(100f, 0f);
            r.sizeDelta = new Vector2(12 + 6 * "Controles".Length, r.sizeDelta.y);
            foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name == "Letra") t.text = "C";
                else if (t.name == "Texto")
                {
                    t.text = "Controles";
                    t.rectTransform.sizeDelta = new Vector2(6 * "Controles".Length, t.rectTransform.sizeDelta.y);
                }
            }
            TeclaSegunMando.CambiarLetra(go, "C");
            Button b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(AbrirControles);
        }

        private void AbrirControles()
        {
            if (!IsOpen || Pantallas.Abierta) return;
            Game.Audio.Sonido.MenuAceptar();
            GameObject seleccion = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Pantallas.PantallaControles(() => Select(seleccion != null ? seleccion : (_masterSlider != null ? _masterSlider.gameObject : null)));
        }

        /// <param name="returnSelection">Lo que se vuelve a seleccionar al cerrar (por ejemplo el botón Opciones).</param>
        public void Open(GameObject returnSelection = null)
        {
            EventSystem eventSystem = EventSystem.current;
            _returnSelection = returnSelection != null
                ? returnSelection
                : (eventSystem != null ? eventSystem.currentSelectedGameObject : null);

            if (IsOpen) return;

            RefreshValues();
            _panel.SetActive(true);
            UiModal.Push();
            _openedOnFrame = Time.frameCount;
            Select(_masterSlider != null ? _masterSlider.gameObject : null);
        }

        public void Close()
        {
            if (!IsOpen) return;

            _panel.SetActive(false);
            UiModal.Pop();
            GameSettings.Save();
            ClosedOnFrame = Time.frameCount;

            // Primero avisamos (la pausa vuelve a mostrar su panel) y luego seleccionamos el botón de vuelta.
            Closed?.Invoke();
            Select(_returnSelection);
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedOnFrame) return;
            // La pantalla de controles está encima (o se acaba de cerrar con la misma tecla): no leer nada.
            if (Pantallas.Abierta || Time.frameCount == Pantallas.CerradaEnFrame) return;

            if (Input.GetKeyDown(KeyCode.C) || Controles.MenuAlt)
            {
                AbrirControles();
                return;
            }

            if (UiInput.Back)
            {
                Game.Audio.Sonido.MenuVolver();
                Close();
                return;
            }

            // E cambia la opción seleccionada (las casillas; los deslizadores se mueven con A / D o las flechas).
            if (UiInput.Action && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                Toggle toggle = EventSystem.current.currentSelectedGameObject.GetComponent<Toggle>();
                if (toggle != null && toggle.IsInteractable()) toggle.isOn = !toggle.isOn;
            }

            // Si se pierde la selección (clic en el fondo), volvemos a la primera fila.
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == null)
                Select(_masterSlider != null ? _masterSlider.gameObject : null);
        }

        private void RefreshValues()
        {
            SetSliderSilently(_masterSlider, GameSettings.MasterVolume, _masterValue);
            SetSliderSilently(_musicSlider, GameSettings.MusicVolume, _musicValue);
            SetSliderSilently(_sfxSlider, GameSettings.SfxVolume, _sfxValue);

            if (_fullscreenToggle != null)
                _fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        }

        private void OnDestroy()
        {
            if (IsOpen) UiModal.Pop();
        }

        private static void SetupSlider(Slider slider, Action<float> apply, TMP_Text label)
        {
            if (slider == null) return;

            slider.minValue = 0;
            slider.maxValue = Steps;
            slider.wholeNumbers = true;
            slider.onValueChanged.AddListener(value =>
            {
                apply(value / Steps);
                UpdateLabel(label, value);
            });
        }

        private static void SetSliderSilently(Slider slider, float normalized, TMP_Text label)
        {
            if (slider == null) return;

            float value = Mathf.Round(normalized * Steps);
            slider.SetValueWithoutNotify(value);
            UpdateLabel(label, value);
        }

        private static void UpdateLabel(TMP_Text label, float value)
        {
            if (label != null)
                label.text = Mathf.RoundToInt(value * 100f / Steps) + "%";
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target);
        }
    }
}
