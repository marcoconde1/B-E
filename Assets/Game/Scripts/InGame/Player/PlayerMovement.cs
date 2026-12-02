using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace _Scripts.Player
{
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float _speed = 3f;
        [SerializeField] private float _sneakSpeed = 1.5f;
        [SerializeField] private float _jumpForce = 10f;
        [SerializeField] private Animator _animator;

        [Header("Ground Check")]
        [SerializeField] private Transform _groundCheck;
        [SerializeField] private LayerMask _groundLayer;
        [SerializeField] private float _groundCheckRadius = 0.15f;

        [Header("ruido")]
        [SerializeField] private float _walkNoiseRadius = 2.5f;
        public float CurrentNoiseRadius { get; private set; }

        private Rigidbody2D _rigidbody;
        private Vector3 _initialLocalScale;
        private Vector2 _movement;
        private bool _isGrounded;
        private bool _jumpPressed;
        private bool _isSneaking;

        void Start()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _initialLocalScale = transform.localScale;
        }

        void Update()
        {
            _movement.x = Input.GetAxisRaw("Horizontal");
            _isSneaking = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (Input.GetButtonDown("Jump"))
            {
                _jumpPressed = true;
            }
        }

        private void FixedUpdate()
        {
            _isGrounded = Physics2D.OverlapCircle(_groundCheck.position, _groundCheckRadius, _groundLayer);
            Movement(_movement);
        }

        void Movement(Vector2 movement)
        {
            float currentSpeed = _isSneaking ? _sneakSpeed : _speed;
            _rigidbody.linearVelocity = new Vector2(movement.x * currentSpeed, _rigidbody.linearVelocity.y);

            if (_jumpPressed && _isGrounded && _rigidbody.linearVelocity.y <= 0.1f)
            {
                _rigidbody.linearVelocity = new Vector2(_rigidbody.linearVelocity.x, _jumpForce);
            }
            _jumpPressed = false;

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