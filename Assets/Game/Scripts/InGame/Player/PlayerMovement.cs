using Game.Audio;
using System.Collections;
using UnityEngine;

namespace _Scripts.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float _speed = 3f;
        [SerializeField] private float _sneakSpeed = 1.5f;
        [Tooltip("Velocidad al caminar mientras cargas un ataque (fracción de la normal). La animación de andar va igual de lenta.")]
        [SerializeField, Range(0.1f, 1f)] private float _velocidadCargando = 0.4f;
        [Tooltip("Segundos entre pasos al caminar (agachado no suenan: es el modo silencioso).")]
        [SerializeField] private float _intervaloPasos = 0.3f;
        [SerializeField] private float _jumpForce = 12f;
        [SerializeField] [Range(0f, 1f)] private float _jumpCutMultiplier = 0.45f;
        [SerializeField] private Animator _animator;

        [Header("Dash Settings")]
        [SerializeField] private KeyCode _dashKey = KeyCode.C;
        [SerializeField] private float _dashSpeed = 14f;
        [SerializeField] private float _dashDuration = 0.18f;
        [SerializeField] private float _dashCooldown = 0.6f;

        [Header("Ground Check")]
        [SerializeField] private Transform _groundCheck;
        [SerializeField] private LayerMask _groundLayer;
        [SerializeField] private float _groundCheckRadius = 0.15f;

        [Header("Agacharse (modo silencioso)")]
        [Tooltip("Collider del cuerpo; si está vacío se usa el CapsuleCollider2D del jugador.")]
        [SerializeField] private CapsuleCollider2D _bodyCollider;
        [Tooltip("Altura del collider agachado respecto a la de pie (los pies no se mueven).")]
        [SerializeField] [Range(0.3f, 1f)] private float _crouchHeightRatio = 0.65f;

        [Header("Noise Settings")]
        [SerializeField] private float _walkNoiseRadius = 2.5f;
        [SerializeField] private float _dashNoiseRadius = 3.5f;
        [Tooltip("Ruido de un ataque (lo oyen el Oyente y el Mago aunque estés quieto).")]
        [SerializeField] private float _attackNoiseRadius = 3f;
        private float _baseNoise;
        private float _extraNoise;
        private float _extraNoiseUntil;

        /// <summary>Radio de ruido actual: andar o dash, o un ruido puntual como atacar (MakeNoise).</summary>
        public float CurrentNoiseRadius => Mathf.Max(_baseNoise, Time.time < _extraNoiseUntil ? _extraNoise : 0f);

        /// <summary>Hace ruido durante unos segundos (por ejemplo, al atacar). Sin radio usa el de ataque.</summary>
        public void MakeNoise(float radius = -1f, float duration = 0.4f)
        {
            float r = radius > 0f ? radius : _attackNoiseRadius;
            if (Time.time >= _extraNoiseUntil || r > _extraNoise) _extraNoise = r;
            _extraNoiseUntil = Mathf.Max(_extraNoiseUntil, Time.time + duration);
        }

        /// <summary>Multiplica la velocidad al andar (armaduras: Manto +10 %, Coraza -10 %).</summary>
        public float SpeedMultiplier => Game.Progress.EquipmentStats.CurrentArmor.Speed;

        /// <summary>1 si mira a la derecha, -1 si mira a la izquierda.</summary>
        public float Facing => Mathf.Sign(transform.localScale.x);

        public bool IsDashing => _isDashing;

        /// <summary>Agachado: en modo silencioso (Shift) sobre el suelo, o sin sitio para ponerse de pie.</summary>
        public bool IsCrouching { get; private set; }

        private Rigidbody2D _rigidbody;
        private PlayerHealth _playerHealth;
        private Vector3 _initialLocalScale;
        private Vector2 _movement;
        private bool _isGrounded;
        private bool _jumpPressed;
        private bool _jumpReleased;
        private bool _isSneaking;
        private float _pasoTimer;
        private bool _hasWalkSpeedParam;
#if UNITY_EDITOR
        /// <summary>Solo para los menús de prueba: simula mantener pulsada una dirección (-1, 0, 1).</summary>
        public static float PruebaAndar;
#endif
        private PlayerAttack _ataque;

        /// <summary>Cargando un ataque (espada o arco): anda lento.</summary>
        private bool Cargando => _ataque != null && _ataque.IsCharging;
        private bool _isDashing;
        private bool _canDash = true;
        private float _dashCooldownTimer;
        private float _originalGravity;
        private bool _hasDashParam;
        private float _controlLockTimer;
        private Vector2 _standSize;
        private Vector2 _standOffset;
        private bool _hasCrouchParam;

        void Start()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _playerHealth = GetComponent<PlayerHealth>();
            _initialLocalScale = transform.localScale;
            _originalGravity = _rigidbody.gravityScale;
            _hasDashParam = HasAnimatorParameter("isDashing");
            _hasCrouchParam = HasAnimatorParameter("isCrouching");
            _hasWalkSpeedParam = HasAnimatorParameter("walkSpeed");
            _ataque = GetComponent<PlayerAttack>();
            if (_bodyCollider == null) _bodyCollider = GetComponent<CapsuleCollider2D>();
            if (_bodyCollider != null)
            {
                _standSize = _bodyCollider.size;
                _standOffset = _bodyCollider.offset;
            }
        }

        void Update()
        {
            if (_dashCooldownTimer > 0f)
            {
                _dashCooldownTimer -= Time.deltaTime;
            }

            if (_isDashing) return;

            // A/D, flechas y mando (eje "Horizontal" del Input Manager).
            _movement.x = Input.GetAxisRaw("Horizontal");
#if UNITY_EDITOR
            if (PruebaAndar != 0f) _movement.x = PruebaAndar; // menús de prueba del editor
#endif
            _isSneaking = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (Input.GetButtonDown("Jump"))
            {
                _jumpPressed = true;
            }

            if (Input.GetButtonUp("Jump"))
            {
                _jumpReleased = true;
            }

            if (Input.GetKeyDown(_dashKey) && _canDash && _dashCooldownTimer <= 0f)
            {
                if (_playerHealth == null || !_playerHealth.IsKnockedBack)
                {
                    StartCoroutine(PerformDash());
                }
            }
        }

        private void FixedUpdate()
        {
            _isGrounded = Physics2D.OverlapCircle(_groundCheck.position, _groundCheckRadius, _groundLayer);
            UpdateCrouch();

            if (_isGrounded && !_isDashing)
            {
                _canDash = true;
            }

            if (_isDashing)
            {
                _baseNoise = _dashNoiseRadius;
                return;
            }

            Movement(_movement);
        }

        /// <summary>
        /// Empuja al jugador (golpes de los jefes, tirón de la cadena...). Durante "lockSeconds" el input
        /// no pisa la velocidad horizontal, así el empujón se nota.
        /// </summary>
        public void Push(Vector2 velocity, float lockSeconds = 0.35f)
        {
            if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.linearVelocity = velocity;
            LockControl(lockSeconds);
        }

        /// <summary>Quita el control del movimiento durante unos segundos (sin cambiar la velocidad).</summary>
        public void LockControl(float seconds)
        {
            _controlLockTimer = Mathf.Max(_controlLockTimer, seconds);
        }

        public bool ControlLocked => _controlLockTimer > 0f;

        void Movement(Vector2 movement)
        {
            if (_playerHealth != null && _playerHealth.IsKnockedBack) return;

            // Empujón de un jefe (Push / LockControl): el jugador no controla el movimiento durante un momento.
            if (_controlLockTimer > 0f)
            {
                _controlLockTimer -= Time.fixedDeltaTime;
                movement = Vector2.zero;
                _jumpPressed = false;
                return;
            }

            bool silencioso = _isSneaking || IsCrouching;
            float lento = Cargando ? _velocidadCargando : 1f;
            float currentSpeed = (silencioso ? _sneakSpeed : _speed) * SpeedMultiplier * lento;
            _rigidbody.linearVelocity = new Vector2(movement.x * currentSpeed, _rigidbody.linearVelocity.y);

            if (_jumpPressed && _isGrounded && _rigidbody.linearVelocity.y <= 0.1f)
            {
                _rigidbody.linearVelocity = new Vector2(_rigidbody.linearVelocity.x, _jumpForce);
                Sonido.Salto();
            }
            _jumpPressed = false;

            if (_jumpReleased && _rigidbody.linearVelocity.y > 0f)
            {
                _rigidbody.linearVelocity = new Vector2(_rigidbody.linearVelocity.x, _rigidbody.linearVelocity.y * _jumpCutMultiplier);
            }
            _jumpReleased = false;

            if (Mathf.Abs(movement.x) > 0.01f && _isGrounded && !silencioso)
            {
                _baseNoise = _walkNoiseRadius;
                _pasoTimer -= Time.fixedDeltaTime;
                if (_pasoTimer <= 0f)
                {
                    Sonido.Paso();
                    _pasoTimer = _intervaloPasos / Mathf.Max(0.3f, SpeedMultiplier * lento);
                }
            }
            else
            {
                _baseNoise = 0f;
                _pasoTimer = 0.08f; // al arrancar, el primer paso casi enseguida
            }

            _animator.SetBool("walking", movement.x != 0);
            if (_hasWalkSpeedParam) _animator.SetFloat("walkSpeed", Cargando ? _velocidadCargando : 1f);
            _animator.SetBool("isGrounded", _isGrounded);

            if (movement.x != 0)
            {
                transform.localScale = new Vector3(_initialLocalScale.x * movement.x, _initialLocalScale.y, _initialLocalScale.z);
            }
        }

        /// <summary>
        /// Modo silencioso = agachado: el collider baja a _crouchHeightRatio de su altura (con la base en los pies)
        /// y el Animator pasa a "isCrouching". Al soltar Shift solo se levanta si no hay techo encima.
        /// </summary>
        private void UpdateCrouch()
        {
            bool agachar = _isSneaking && _isGrounded && !_isDashing;
            if (!agachar && IsCrouching && _isGrounded && !CanStandUp()) agachar = true;
            if (agachar == IsCrouching) return;

            IsCrouching = agachar;
            if (_bodyCollider != null)
            {
                if (agachar)
                {
                    float alto = _standSize.y * _crouchHeightRatio;
                    float base_ = _standOffset.y - _standSize.y * 0.5f;
                    _bodyCollider.size = new Vector2(_standSize.x, alto);
                    _bodyCollider.offset = new Vector2(_standOffset.x, base_ + alto * 0.5f);
                }
                else
                {
                    _bodyCollider.size = _standSize;
                    _bodyCollider.offset = _standOffset;
                }
            }
            if (_hasCrouchParam) _animator.SetBool("isCrouching", agachar);
        }

        /// <summary>¿Cabe de pie? Mira el hueco entre la cabeza agachada y la de pie.</summary>
        private bool CanStandUp()
        {
            if (_bodyCollider == null) return true;
            float base_ = _standOffset.y - _standSize.y * 0.5f;
            float altoAgachado = _standSize.y * _crouchHeightRatio;
            float hueco = _standSize.y - altoAgachado;
            Vector2 centroLocal = new Vector2(_standOffset.x, base_ + altoAgachado + hueco * 0.5f);
            Vector2 centro = transform.TransformPoint(centroLocal);
            Vector3 escala = transform.lossyScale;   // el jugador puede estar escalado (prefab a 0,6)
            Vector2 tamano = new Vector2(_standSize.x * 0.9f * Mathf.Abs(escala.x), hueco * 0.95f * Mathf.Abs(escala.y));
            return Physics2D.OverlapBox(centro, tamano, 0f, _groundLayer) == null;
        }

        private IEnumerator PerformDash()
        {
            _isDashing = true;
            _canDash = false;
            Sonido.Efecto(Sonido.Sfx.Dash);
            _dashCooldownTimer = _dashCooldown;
            _jumpPressed = false;

            if (_hasDashParam)
            {
                _animator.SetBool("isDashing", true);
            }

            _rigidbody.gravityScale = 0f;
            float facingDir = Mathf.Sign(transform.localScale.x);
            _rigidbody.linearVelocity = new Vector2(facingDir * _dashSpeed, 0f);

            float elapsed = 0f;
            while (elapsed < _dashDuration)
            {
                if (_playerHealth != null && _playerHealth.IsKnockedBack)
                {
                    break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            _rigidbody.gravityScale = _originalGravity;
            if (_playerHealth == null || !_playerHealth.IsKnockedBack)
            {
                _rigidbody.linearVelocity = new Vector2(0f, _rigidbody.linearVelocity.y);
            }

            if (_hasDashParam)
            {
                _animator.SetBool("isDashing", false);
            }

            _isDashing = false;
        }

        private bool HasAnimatorParameter(string paramName)
        {
            if (_animator == null) return false;
            foreach (AnimatorControllerParameter param in _animator.parameters)
            {
                if (param.name == paramName) return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, CurrentNoiseRadius);

            if (_groundCheck != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(_groundCheck.position, _groundCheckRadius);
            }
        }
    }
}