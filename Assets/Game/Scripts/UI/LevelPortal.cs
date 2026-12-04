using Game.Progress;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Puerta o arco que lleva a otra escena: con el jugador dentro se ve el indicador "E" y al pulsar E se carga la escena.
    /// Ponlo en un objeto con un Collider2D (se marca como Trigger solo). La escena debe estar en Build Settings.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelPortal : MonoBehaviour
    {
        [Tooltip("Nombre EXACTO de la escena a cargar (debe estar en Build Profiles > Scene List).")]
        [SerializeField] private string _sceneName = "Zona 1";

        [Tooltip("Empieza una run nueva al cruzar (sin Cristales ni pociones, equipo inicial). Actívalo en la salida del Hub.")]
        [SerializeField] private bool _startsNewRun = true;

        [Tooltip("Indicador \"E\" (indicador_interactuar) que flota sobre la puerta.")]
        [SerializeField] private GameObject _indicator;

        [SerializeField] private string _playerTag = "Player";

        private int _playersInside;
        private bool _loading;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (_indicator != null) _indicator.SetActive(false);
        }

        private void Update()
        {
            bool canUse = _playersInside > 0 && !_loading && !PauseMenu.IsPaused && !UiModal.BlocksInput;

            if (_indicator != null && _indicator.activeSelf != canUse)
                _indicator.SetActive(canUse);

            if (canUse && UiInput.Action)
            {
                _loading = true;
                if (_startsNewRun) RunState.ResetRun();
                Time.timeScale = 1f;
                SceneManager.LoadScene(_sceneName);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsPlayer(other)) _playersInside++;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsPlayer(other)) _playersInside = Mathf.Max(0, _playersInside - 1);
        }

        private bool IsPlayer(Collider2D other)
        {
            if (other.CompareTag(_playerTag)) return true;
            return other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(_playerTag);
        }
    }
}
