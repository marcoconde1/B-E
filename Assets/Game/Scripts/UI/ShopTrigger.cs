using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Pon esto en el Mercader, la Forja o los Altares de un nivel / del Hub (con un Collider2D marcado como Trigger).
    /// Cuando el jugador está dentro se ve el indicador "E" encima y, al pulsar E, se abre la tienda.
    ///
    /// Montaje:
    ///   1. Arrastra el prefab MenuMercader (o MenuForja) a la escena.
    ///   2. Arrastra el prefab Tienda_Mercader (o Tienda_Forja) donde quieras y asígnale ese menú en "Tienda".
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ShopTrigger : MonoBehaviour
    {
        [Tooltip("El MenuMercader o MenuForja de la escena. Si se deja vacío se busca uno del tipo indicado.")]
        [SerializeField] private ShopPanel _shop;

        [Tooltip("Qué buscar si \"Tienda\" está vacío.")]
        [SerializeField] private Kind _kind = Kind.Mercader;

        [Tooltip("Indicador \"E\" (indicador_interactuar) que flota sobre el personaje.")]
        [SerializeField] private GameObject _indicator;

        [Tooltip("Pausa el juego mientras la tienda está abierta.")]
        [SerializeField] private bool _pauseGame = true;

        [SerializeField] private string _playerTag = "Player";

        public enum Kind { Mercader, Forja, Altares }

        private int _playersInside;

        private void Awake()
        {
            IndicadorE.Igualar(_indicator);
            GetComponent<Collider2D>().isTrigger = true;
            if (_indicator != null) _indicator.SetActive(false);
        }

        private void Start()
        {
            if (_shop != null) return;
            switch (_kind)
            {
                case Kind.Mercader: _shop = FindAnyObjectByType<MerchantMenu>(FindObjectsInactive.Include); break;
                case Kind.Forja: _shop = FindAnyObjectByType<ForgeMenu>(FindObjectsInactive.Include); break;
                default: _shop = FindAnyObjectByType<ShopMenu>(FindObjectsInactive.Include); break;
            }
            if (_shop == null)
                Debug.LogWarning($"ShopTrigger ({name}): no hay ningún menú de {_kind} en la escena.", this);
        }

        private void Update()
        {
            // Si hay un arma en el suelo bajo el jugador, la E es para recogerla (no abre la tienda).
            bool canOpen = _playersInside > 0 && _shop != null && !_shop.IsOpen &&
                           !PauseMenu.IsPaused && !UiModal.BlocksInput && !WeaponPickup.JugadorEncima;

            if (_indicator != null && _indicator.activeSelf != canOpen)
                _indicator.SetActive(canOpen);

            if (canOpen && UiInput.Action)
            {
                _shop.PauseGame = _pauseGame;
                _shop.Open();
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
