using Game.Audio;
using System;
using System.Collections.Generic;
using Game.Progress;
using Game.UI;
using UnityEngine;

namespace Game.Loot
{
    public enum Currency
    {
        Cristales,
        Esencias
    }

    /// <summary>
    /// Moneda que se recoge pasando por encima: Cristal de Sangre (run) o Esencia de los Caídos (permanente).
    ///
    /// - Cristal: sale disparado, cae hasta el suelo (capa Ground) y alterna objeto_cristal_sangre_1/2 cada 0,3 s.
    /// - Esencia: flota ±1 px y alterna objeto_esencia_1/2 cada 0,3 s (guía de UI).
    ///
    /// Al acercarte (Radio imán) la pieza va sola hacia el jugador y se suma al tocarlo. "Recoger con E" sigue
    /// disponible pero ya no se usa: los Cristales también se recogen solos.
    ///
    /// No necesita Rigidbody ni capas propias: mide la distancia al collider del jugador (etiqueta "Player").
    /// Para soltar monedas desde código: CurrencyPickup.Spawn(prefab, posición, total, porPieza).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CurrencyPickup : MonoBehaviour
    {
        [SerializeField] private Currency _currency = Currency.Cristales;
        [Tooltip("Cuánto da esta pieza al recogerla.")]
        [SerializeField] private int _amount = 5;

        [Header("Animación (guía de UI: 2 fotogramas cada 0,3 s)")]
        [SerializeField] private Sprite[] _frames;
        [SerializeField] private float _frameTime = 0.3f;
        [Tooltip("Flotar ±1 px cuando está quieta (la Esencia).")]
        [SerializeField] private bool _bob;
        [SerializeField] private float _bobPixels = 1f;
        [SerializeField] private float _bobPeriod = 1.2f;

        [Header("Caída")]
        [Tooltip("Cae hasta el suelo (Cristal). Si es false se queda donde aparece (Esencia).")]
        [SerializeField] private bool _falls = true;
        [SerializeField] private float _gravity = 30f;
        [SerializeField] private LayerMask _groundMask;
        [Tooltip("Distancia del pivote al borde de abajo del sprite.")]
        [SerializeField] private float _groundOffset = 0.15f;

        [Header("Recoger")]
        [Tooltip("Segundos tras aparecer en los que no se puede recoger (deja ver el botín).")]
        [SerializeField] private float _pickupDelay = 0.35f;
        [SerializeField] private float _pickupRadius = 0.4f;
        [Tooltip("A esta distancia la moneda va sola hacia el jugador. 0 = desactivado.")]
        [SerializeField] private float _magnetRadius = 1.5f;
        [SerializeField] private float _magnetSpeed = 9f;
        [SerializeField] private string _playerTag = "Player";

        [Header("Recoger con E")]
        [Tooltip("Hay que pulsar E para recogerla (Cristales). Si está apagado se recoge sola al pasar (Esencias).")]
        [SerializeField] private bool _requiresAction;
        [Tooltip("Distancia al jugador desde la que se puede pulsar E.")]
        [SerializeField] private float _actionRadius = 0.9f;
        [Tooltip("Indicador \"E\" (indicador_interactuar). Solo se ve sobre la pieza más cercana.")]
        [SerializeField] private GameObject _indicator;

        private static readonly List<CurrencyPickup> All = new List<CurrencyPickup>();
        private static CurrencyPickup _closest;
        private static int _closestFrame = -1;

        /// <summary>Se lanza al recoger cualquier moneda (para sonidos o textos flotantes).</summary>
        public static event Action<Currency, int, Vector3> Collected;

        public Currency Currency => _currency;
        public int Amount { get => _amount; set => _amount = Mathf.Max(1, value); }

        private SpriteRenderer _renderer;
        private Transform _player;
        private Collider2D _playerCollider;
        private Vector2 _velocity;
        private bool _landed;
        private float _age;
        private float _bobTime;
        private Vector3 _restPosition;
        private bool _magnet;

        // ------------------------------------------------------------------ soltar

        /// <summary>
        /// Suelta "total" en piezas de "perPiece" (la última se queda con el resto) con un pequeño salto.
        /// Si no hay prefab, suma la moneda directamente para no perderla.
        /// </summary>
        public static void Spawn(CurrencyPickup prefab, Vector3 position, int total, int perPiece, Currency fallback)
        {
            if (total <= 0) return;
            if (prefab == null)
            {
                Give(fallback, total);
                return;
            }

            perPiece = Mathf.Max(1, perPiece);
            int pieces = Mathf.CeilToInt(total / (float)perPiece);
            int left = total;
            for (int i = 0; i < pieces; i++)
            {
                int value = Mathf.Min(perPiece, left);
                left -= value;

                float spread = pieces == 1 ? 0f : Mathf.Lerp(-1f, 1f, i / (float)(pieces - 1));
                // Las que flotan (Esencias) no caen: se reparten en fila para que no se tapen.
                Vector3 at = prefab._falls ? position : position + new Vector3(spread * 0.4f * (pieces - 1), 0f, 0f);

                CurrencyPickup piece = Instantiate(prefab, at, Quaternion.identity);
                piece.Amount = value;
                piece.Launch(new Vector2(spread * 2.5f + UnityEngine.Random.Range(-0.4f, 0.4f),
                    UnityEngine.Random.Range(5f, 7f)));
            }
        }

        public void Launch(Vector2 velocity)
        {
            _velocity = velocity;
            _landed = !_falls;
        }

        private static void Give(Currency currency, int amount)
        {
            if (currency == Currency.Cristales) RunState.AddCrystals(amount);
            else PlayerProgress.AddEssences(amount);
            if (currency == Currency.Cristales) Sonido.Cristal();
            else Sonido.Efecto(Sonido.Sfx.Esencia);
        }

        // ------------------------------------------------------------------ ciclo

        private void Awake()
        {
            IndicadorE.Igualar(_indicator);
            _renderer = GetComponent<SpriteRenderer>();
            if (_groundMask.value == 0) _groundMask = LayerMask.GetMask("Ground");
            _landed = !_falls;
            _restPosition = transform.position;
            if (_indicator != null) _indicator.SetActive(false);
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag(_playerTag);
            if (player != null)
            {
                _player = player.transform;
                _playerCollider = player.GetComponent<Collider2D>();
            }
            _restPosition = transform.position;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            Animate();

            if (_magnet) MoveToPlayer(dt);
            else if (!_landed) Fall(dt);
            else Bob(dt);

            TryCollect();
        }

        private void Animate()
        {
            if (_frames == null || _frames.Length == 0 || _frameTime <= 0f) return;
            int frame = (int)(_age / _frameTime) % _frames.Length;
            if (_frames[frame] != null) _renderer.sprite = _frames[frame];
        }

        private void Fall(float dt)
        {
            _velocity.y -= _gravity * dt;
            Vector2 position = transform.position;
            Vector2 step = _velocity * dt;

            // Paredes: se para en horizontal.
            if (Mathf.Abs(step.x) > 0f &&
                Physics2D.Raycast(position, new Vector2(Mathf.Sign(step.x), 0f), Mathf.Abs(step.x) + _groundOffset, _groundMask))
            {
                _velocity.x = 0f;
                step.x = 0f;
            }

            // Suelo: solo al caer.
            if (_velocity.y <= 0f)
            {
                RaycastHit2D hit = Physics2D.Raycast(position, Vector2.down, -step.y + _groundOffset, _groundMask);
                if (hit.collider != null)
                {
                    transform.position = new Vector3(position.x + step.x, hit.point.y + _groundOffset, transform.position.z);
                    _velocity = Vector2.zero;
                    _landed = true;
                    _restPosition = transform.position;
                    return;
                }
            }

            transform.position += (Vector3)step;
            _restPosition = transform.position;
        }

        private void Bob(float dt)
        {
            if (!_bob) return;
            _bobTime += dt;
            // Sube y baja de píxel en píxel para respetar la norma pixel art.
            float offset = Mathf.Round(Mathf.Sin(_bobTime * Mathf.PI * 2f / _bobPeriod) * _bobPixels) * PixelArt.Unidad;
            transform.position = _restPosition + new Vector3(0f, offset, 0f);
        }

        private void MoveToPlayer(float dt)
        {
            if (_player == null) return;
            transform.position = Vector3.MoveTowards(transform.position, PlayerCenter(), _magnetSpeed * dt);
        }

        private Vector3 PlayerCenter() =>
            _playerCollider != null ? (Vector3)_playerCollider.bounds.center : _player.position;

        private float DistanceToPlayer()
        {
            Vector2 position = transform.position;
            if (_playerCollider != null && _playerCollider.enabled)
                return Vector2.Distance(position, _playerCollider.ClosestPoint(position));
            return Vector2.Distance(position, _player.position);
        }

        private static bool CanAct => !PauseMenu.IsPaused && !UiModal.BlocksInput;

        private bool WaitsForAction => _requiresAction && !_magnet && _player != null && _age >= _pickupDelay;

        /// <summary>La pieza que espera E más cercana al jugador y a su alcance (se calcula una vez por fotograma).</summary>
        private static CurrencyPickup Closest()
        {
            if (_closestFrame == Time.frameCount) return _closest;
            _closestFrame = Time.frameCount;
            _closest = null;
            float best = float.MaxValue;
            foreach (CurrencyPickup pickup in All)
            {
                if (!pickup.WaitsForAction) continue;
                float distance = pickup.DistanceToPlayer();
                if (distance > pickup._actionRadius || distance >= best) continue;
                best = distance;
                _closest = pickup;
            }
            return _closest;
        }

        private void SetIndicator(bool visible)
        {
            if (_indicator != null && _indicator.activeSelf != visible) _indicator.SetActive(visible);
        }

        private void TryCollect()
        {
            if (_player == null || _age < _pickupDelay)
            {
                SetIndicator(false);
                return;
            }

            float distance = DistanceToPlayer();

            if (WaitsForAction)
            {
                bool inReach = distance <= _actionRadius && CanAct;
                SetIndicator(inReach && Closest() == this);
                // Una pulsación de E atrae todas las piezas a tu alcance; se suman al llegar al jugador.
                if (inReach && UiInput.Action)
                {
                    _magnet = true;
                    SetIndicator(false);
                }
                return;
            }
            SetIndicator(false);
            if (!_magnet && _magnetRadius > 0f && distance <= _magnetRadius) _magnet = true;
            if (distance > _pickupRadius) return;

            Give(_currency, _amount);
            Collected?.Invoke(_currency, _amount, transform.position);
            Pantallas.Numero(transform.position, _amount,
                _currency == Currency.Cristales ? Pantallas.TipoNumero.Cristales : Pantallas.TipoNumero.Esencias);
            Destroy(gameObject);
        }
    }
}
