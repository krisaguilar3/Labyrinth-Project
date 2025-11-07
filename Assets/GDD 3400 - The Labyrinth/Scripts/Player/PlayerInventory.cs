using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GDD3400.Labyrinth
{
    public class PlayerInventory : MonoBehaviour
    {
        [SerializeField] private int _collectiblesHeld = 0;
        [SerializeField] private int _collectiblesRequired = 0;
        [SerializeField] private Transform _exitPoint;

        private PlayerController _playerController;
        private bool _isFrozen = false;

        public int CollectiblesHeld => _collectiblesHeld;

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();

            // Count total collectibles in the scene
            _collectiblesRequired = GameObject.FindGameObjectsWithTag("Collectible").Length;

            // Find exit point if not set
            if (_exitPoint == null)
            {
                GameObject exit = GameObject.FindGameObjectWithTag("Exit");
                if (exit != null) _exitPoint = exit.transform;
            }
        }

        private void Update()
        {
            // Check if player has all collectibles and is at the exit
            if (_collectiblesHeld == _collectiblesRequired && _exitPoint != null)
            {
                if (Vector3.Distance(transform.position, _exitPoint.position) < 2f)
                {
                    GameOver(false); // Player wins
                }
            }
        }

        public void GainCollectible()
        {
            _collectiblesHeld++;
            Debug.Log($"Player gained a collectible. Now has {_collectiblesHeld} collectibles.");

            // You might want to update UI here
        }

        public void LoseCollectible()
        {
            if (_collectiblesHeld > 0)
            {
                _collectiblesHeld--;
                Debug.Log($"Player lost a collectible. Now has {_collectiblesHeld} collectibles.");

                // You might want to update UI here
            }
        }

        public void Freeze(float duration)
        {
            if (!_isFrozen)
            {
                StartCoroutine(FreezeCoroutine(duration));
            }
        }

        private IEnumerator FreezeCoroutine(float duration)
        {
            _isFrozen = true;

            // Disable player controller
            if (_playerController != null)
            {
                _playerController.enabled = false;
            }

            // Visual indication of frozen state
            // You might want to add a visual effect or animation here

            yield return new WaitForSeconds(duration);

            // Re-enable player controller
            if (_playerController != null)
            {
                _playerController.enabled = true;
            }

            _isFrozen = false;
        }

        private void GameOver(bool enemyWon)
        {
            Debug.Log(enemyWon ? "Enemy won the game!" : "Player won the game!");

            // You would typically call a game manager here to handle the game over state
            // GameManager.Instance.GameOver(enemyWon);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Check if player entered a collectible
            if (other.CompareTag("Collectible"))
            {
                GainCollectible();
                Destroy(other.gameObject);
            }
        }
    }
}
