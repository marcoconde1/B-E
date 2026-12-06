using System.Collections;
using UnityEngine;

namespace _Scripts.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float _speed = 3f;
        [SerializeField] private float _sneakSpeed = 1.5f;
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

        [Header("Noise Settings")]
        [SerializeField] private float _walkNoiseRadius = 2.5f;
        [SerializeField] private float _dashNoiseRadius = 3.5f;
        public float CurrentNoiseRadius { get; private set; }

        /// <summary>Multiplica la velocidad al andar (armaduras: Manto +10 %, Coraza -10 %).</summary>
        public float SpeedMultiplier => Game.Progress.EquipmentStats.CurrentArmor.Speed;

        /// <summary>1 si mira a la derecha, -1 si mira a la izquierda.</summary>
        public float Facing => Mathf.Sign(transform.localScale.x);

        public bool IsDashing => _isDashing;

        private Rigidbody2D _rigidbody;
        private PlayerHealth _playerHealth;
        private Vector3 _initialLocalScale;
        private Vector2 _movement;
        private bool _isGrounded;
        private bool _jumpPressed;
        private bool _jumpReleased;
        private bool _isSneaking;
        private bool _isDashing;
        private bool _canDash = true;
        private float _dashCooldownTimer;
        private float _originalGravity;
        private bool _hasDashParam;
        private float _controlLockTimer;

        void Start()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _playerHealth = GetComponent<PlayerHealth>();
            _initialLocalScale = transform.localScale;
            _originalGravity = _rigidbody.gravityScale;
            _hasDashParam = HasAnimatorParameter("isDashing");
        }

        void Update()
        {
            if (_dashCooldownTimer > 0f)
            {
                _dashCooldownTimer -= Time.deltaTime;
            }

            if (_isDashing) return;

            _movement.x = Input.GetAxisRaw("Horizontal");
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

            if (_isGrounded && !_isDashing)
            {
                _canDash = true;
            }

            if (_isDashing)
            {
                CurrentNoiseRadius = _dashNoiseRadius;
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

            float currentSpeed = (_isSneaking ? _sneakSpeed : _speed) * SpeedMultiplier;
            _rigidbody.linearVelocity = new Vector2(movement.x * currentSpeed, _rigidbody.linearVelocity.y);

            if (_jumpPressed && _isGrounded && _rigidbody.linearVelocity.y <= 0.1f)
            {
                _rigidbody.linearVelocity = new Vector2(_rigidbody.linearVelocity.x, _jumpForce);
            }
            _jumpPressed = false;

            if (_jumpReleased && _rigidbody.linearVelocity.y > 0f)
            {
                _rigidbody.linearVelocity = new Vector2(_rigidbody.linearVelocity.x, _rigidbody.linearVelocity.y * _jumpCutMultiplier);
            }
            _jumpReleased = false;

            if (Mathf.Abs(movement.x) > 0.01f && _isGrounded && !_isSneaking)
            {
                CurrentNoiseRadius = _walkNoiseRadius;
            }
            else
            {
                CurrentNoiseRadius = 0f;
            }

            _animator.SetBool("walking", movement.x != 0);
            _animator.SetBool("isGrounded", _isGrounded);

            if (movement.x != 0)
            {
                transform.localScale = new Vector3(_initialLocalScale.x * movement.x, _initialLocalScale.y, _initialLocalScale.z);
            }
        }

        private IEnumerator PerformDash()
        {
            _isDashing = true;
            _canDash = false;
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