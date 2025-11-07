using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace GDD3400.Labyrinth
{
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Player Settings")]
        [SerializeField] private float _moveSpeed = 10;
        [SerializeField] private float _dashDistance = 2.5f;
        [SerializeField] private float _dashCooldown = 1.5f;
        [SerializeField] private float _freezeDuration = 3f;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI _collectiblesCountText;

        [Header("Connections")]
        [SerializeField] private Transform _graphicsRoot;

        private Rigidbody _rigidbody;
        private InputAction _moveAction;
        private InputAction _dashAction;
        private Vector3 _moveVector;
        private bool _performDash;
        private bool _isDashing;
        private bool _isActive = true;
        private float _frozenTimeRemaining = 0f;
        private int _collectiblesHeld = 0;

        public bool IsDashing { get; private set; }
        private bool _canDamageEnemy = false;

        public bool IsActive
        {
            get => _isActive;
            set => _isActive = value;
        }

        public int CollectiblesHeld
        {
            get => _collectiblesHeld;
            set
            {
                _collectiblesHeld = value;
                UpdateCollectiblesText();
            }
        }

        private void Awake()
        {
            // asigns member variables
            _rigidbody = GetComponent<Rigidbody>();
            _moveAction = InputSystem.actions.FindAction("Move");
            _dashAction = InputSystem.actions.FindAction("Dash");
        }

        private void Start()
        {
            // initializes collectibles text
            UpdateCollectiblesText();
        }

        private void UpdateCollectiblesText()
        {
            if (_collectiblesCountText != null)
            {
                _collectiblesCountText.text = "Player Collectibles: " + _collectiblesHeld;
            }
        }

        private void Update()
        {
            // handles frozen state
            if (_frozenTimeRemaining > 0)
            {
                _frozenTimeRemaining -= Time.deltaTime;
                if (_frozenTimeRemaining <= 0)
                {
                    Unfreeze();
                }
                return;
            }

            if (!_isActive) return;

            // stores current input move vector, remap from X/Y to X/Z
            _moveVector.x = _moveAction.ReadValue<Vector2>().x;
            _moveVector.z = _moveAction.ReadValue<Vector2>().y;

            // faces the player toward the movement direction
            if (_moveVector.magnitude > 0f)
                transform.forward = Vector3.Lerp(transform.forward, _moveVector, 0.2f);

            // if the dash is available and pressed this frame, perform the dash
            if (!_isDashing && _dashAction.WasPressedThisFrame())
                PerformDash();
        }

        private void FixedUpdate()
        {
            if (!_isActive || _frozenTimeRemaining > 0)
            {
                // applies drag when frozen
                if (_frozenTimeRemaining > 0)
                {
                    _rigidbody.linearVelocity *= 0.9f;
                }
                return;
            }

            // applies the movement force
            _rigidbody.AddForce(_moveVector * _moveSpeed * 4f, ForceMode.Force);

            // adds the dash force
            if (_performDash)
            {
                _rigidbody.AddForce(transform.forward * _dashDistance * 5f, ForceMode.Impulse);
                _performDash = false;
            }
        }

        private void PerformDash()
        {
            _performDash = true;
            IsDashing = true;
            _canDamageEnemy = true;

            // calls reset after the cooldown
            Invoke("ResetDash", _dashCooldown);

            // disables enemy damage after a short period (dash attack window)
            Invoke("DisableDamage", 0.2f);
        }

        private void DisableDamage()
        {
            _canDamageEnemy = false;
        }

        private void ResetDash()
        {
            IsDashing = false;
            _rigidbody.linearVelocity = _moveVector * _moveSpeed;
        }

        // replaces the OnCollisionEnter method:
        private void OnCollisionEnter(Collision collision)
        {
            // ignores collisions when frozen
            if (_frozenTimeRemaining > 0) return;

            // checks if we collided with the enemy
            if (collision.gameObject.CompareTag("Enemy"))
            {
                Debug.Log("PlayerController: Collided with enemy");

                EnemyAgent enemy = collision.gameObject.GetComponent<EnemyAgent>();

                if (enemy != null && enemy.IsActive)
                {
                    // only freezes enemy if we're dashing
                    if (IsDashing && _canDamageEnemy)
                    {
                        Debug.Log("PlayerController: Dashing into enemy");

                        // if enemy has collectibles, steals one
                        if (enemy.CollectiblesHeld > 0)
                        {
                            Debug.Log($"PlayerController: Stealing collectible from enemy (had {enemy.CollectiblesHeld})");
                            if (enemy.StealCollectible())
                            {
                                CollectiblesHeld++;
                            }
                        }

                        // freezes the enemy
                        Debug.Log($"PlayerController: Freezing enemy for {_freezeDuration} seconds");
                        enemy.Freeze(_freezeDuration);
                    }
                }
            }
        }

        public void Freeze(float duration)
        {
            _frozenTimeRemaining = duration;
            _isActive = false;

            // visual indication of frozen state
            if (_graphicsRoot != null)
            {
                Renderer[] renderers = _graphicsRoot.GetComponentsInChildren<Renderer>();
                foreach (Renderer renderer in renderers)
                {
                    renderer.material.color = Color.blue;
                }
            }
            else
            {
                GetComponent<Renderer>().material.color = Color.blue;
            }
        }

        private void Unfreeze()
        {
            _isActive = true;

            // resets visual indication
            if (_graphicsRoot != null)
            {
                Renderer[] renderers = _graphicsRoot.GetComponentsInChildren<Renderer>();
                foreach (Renderer renderer in renderers)
                {
                    renderer.material.color = Color.white;
                }
            }
            else
            {
                GetComponent<Renderer>().material.color = Color.white;
            }
        }

        public void AddCollectible()
        {
            CollectiblesHeld++;
        }
    }
}