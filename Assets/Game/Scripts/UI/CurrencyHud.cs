using Game.Progress;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Contador de monedas en pantalla: Cristales de Sangre (de la run) y Esencias de los Caídos (permanentes).
    /// Va en la raíz del prefab "HudMonedas". Al cambiar una cantidad, el número parpadea un momento con el color
    /// de su moneda.
    /// </summary>
    public class CurrencyHud : MonoBehaviour
    {
        [SerializeField] private GameObject _crystalsGroup;
        [SerializeField] private TMP_Text _crystalsText;
        [SerializeField] private GameObject _essencesGroup;
        [SerializeField] private TMP_Text _essencesText;

        [Tooltip("En el Hub no hay Cristales (se pierden al morir y no se gastan allí): desactívalo para ocultarlos.")]
        [SerializeField] private bool _showCrystals = true;
        [SerializeField] private float _flashTime = 0.25f;

        private int _lastCrystals = -1;
        private int _lastEssences = -1;
        private float _crystalsFlash;
        private float _essencesFlash;

        private bool _colocado;

        private void OnEnable()
        {
            if (!_colocado) ColocarComoMaqueta();
            RunState.Changed += Refresh;
            PlayerProgress.Changed += Refresh;
            _lastCrystals = _lastEssences = -1;
            Refresh();
        }

        private void OnDisable()
        {
            RunState.Changed -= Refresh;
            PlayerProgress.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (_crystalsGroup != null) _crystalsGroup.SetActive(_showCrystals);

            int crystals = RunState.Crystals;
            if (crystals != _lastCrystals)
            {
                if (_lastCrystals >= 0 && crystals > _lastCrystals) _crystalsFlash = _flashTime;
                _lastCrystals = crystals;
                if (_crystalsText != null) _crystalsText.text = crystals.ToString();
            }

            int essences = PlayerProgress.Essences;
            if (essences != _lastEssences)
            {
                if (_lastEssences >= 0 && essences > _lastEssences) _essencesFlash = _flashTime;
                _lastEssences = essences;
                if (_essencesText != null) _essencesText.text = essences.ToString();
            }
            ColocarEsencias();
        }

        // ------------------------------------------------------------------ colocación (hud_maqueta_480x270)

        /// <summary>
        /// Como la maqueta: debajo de las barras, sin marco. Cristal en (6, 27) y la cantidad en hueso; luego la
        /// esencia y su cantidad en morado, 7 px después del número de cristales.
        /// </summary>
        private void ColocarComoMaqueta()
        {
            _colocado = true;
            Grupo(_crystalsGroup, 6, 17);
            Grupo(_essencesGroup, 40, 50);
        }

        // El grupo en (0, 0) y sus hijos en coordenadas del lienzo: icono a su tamaño, cantidad a la izquierda.
        private static void Grupo(GameObject grupo, float xIcono, float xTexto)
        {
            if (grupo == null) return;
            ((RectTransform)grupo.transform).anchoredPosition = Vector2.zero;
            foreach (Transform hijo in grupo.transform)
            {
                var r = (RectTransform)hijo;
                if (hijo.name == "Marco") hijo.gameObject.SetActive(false);
                else if (hijo.name == "Icono")
                {
                    UnityEngine.UI.Image img = hijo.GetComponent<UnityEngine.UI.Image>();
                    if (img != null && img.sprite != null) r.sizeDelta = img.sprite.rect.size;
                    r.anchoredPosition = new Vector2(xIcono, -27);
                }
                else if (hijo.TryGetComponent(out TMP_Text t))
                {
                    t.alignment = TextAlignmentOptions.TopLeft;
                    r.anchoredPosition = new Vector2(xTexto, -26); // mayúsculas en y = 28
                    r.sizeDelta = new Vector2(40, 9);
                }
            }
        }

        // Las esencias van detrás del número de cristales (o al principio si no se muestran).
        private void ColocarEsencias()
        {
            if (_essencesGroup == null) return;
            float x = 6f;
            if (_showCrystals && _crystalsText != null)
                x = 17f + Mathf.Ceil(_crystalsText.GetPreferredValues(_crystalsText.text).x) + 7f;
            ((RectTransform)_essencesGroup.transform).anchoredPosition = new Vector2(Mathf.Round(x - 40f), 0f);
        }

        private void Update()
        {
            // Time.unscaledDeltaTime: también se ve bien si una tienda pausa el juego.
            float dt = Time.unscaledDeltaTime;
            _crystalsFlash = Mathf.Max(0f, _crystalsFlash - dt);
            _essencesFlash = Mathf.Max(0f, _essencesFlash - dt);

            if (_crystalsText != null) _crystalsText.color = _crystalsFlash > 0f ? UiColors.Blood : UiColors.Bone;
            if (_essencesText != null) _essencesText.color = _essencesFlash > 0f ? UiColors.Bone : UiColors.Essence;
        }
    }
}
