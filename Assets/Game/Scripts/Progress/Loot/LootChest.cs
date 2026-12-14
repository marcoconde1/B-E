using Game.UI;
using UnityEngine;

namespace Game.Loot
{
    /// <summary>
    /// Cofre: con el jugador cerca sale el indicador "E" y al pulsar E se abre (objeto_cofre_abierto) y suelta
    /// Cristales de Sangre. Se abre una vez por run (al volver a entrar a la zona la escena se recarga y vuelve a estar cerrado).
    /// Necesita un Collider2D (se marca como Trigger solo) que marque el área desde la que se puede abrir.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LootChest : MonoBehaviour
    {
        [SerializeField] private int _crystals = 20;
        [SerializeField] private int _crystalsPerPiece = 5;
        [SerializeField] private CurrencyPickup _crystalPrefab;

        [Header("Arte")]
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Sprite _closed;
        [SerializeField] private Sprite _open;
        [Tooltip("Indicador \"E\" (indicador_interactuar).")]
        [SerializeField] private GameObject _indicator;
        [SerializeField] private float _spawnHeight = 0.6f;

        [SerializeField] private string _playerTag = "Player";

        private int _playersInside;
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            IndicadorE.Igualar(_indicator);
            GetComponent<Collider2D>().isTrigger = true;
            if (_renderer == null) _renderer = GetComponentInChildren<SpriteRenderer>();
            if (_renderer != null && _closed != null) _renderer.sprite = _closed;
            if (_indicator != null) _indicator.SetActive(false);
        }

        private void Update()
        {
            bool canOpen = !IsOpen && _playersInside > 0 && !PauseMenu.IsPaused && !UiModal.BlocksInput;

            if (_indicator != null && _indicator.activeSelf != canOpen)
                _indicator.SetActive(canOpen);

            if (canOpen && UiInput.Action) Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (_renderer != null && _open != null) _renderer.sprite = _open;
            if (_indicator != null) _indicator.SetActive(false);

            CurrencyPickup.Spawn(_crystalPrefab, transform.position + Vector3.up * _spawnHeight,
                _crystals, _crystalsPerPiece, Currency.Cristales);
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
