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

        private void OnEnable()
        {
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
        }

        private void Update()
        {
            // Time.unscaledDeltaTime: también se ve bien si una tienda pausa el juego.
            float dt = Time.unscaledDeltaTime;
            _crystalsFlash = Mathf.Max(0f, _crystalsFlash - dt);
            _essencesFlash = Mathf.Max(0f, _essencesFlash - dt);

            if (_crystalsText != null) _crystalsText.color = _crystalsFlash > 0f ? UiColors.Blood : UiColors.Bone;
            if (_essencesText != null) _essencesText.color = _essencesFlash > 0f ? UiColors.Essence : UiColors.Bone;
        }
    }
}
