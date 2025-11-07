using UnityEngine;

namespace GDD3400.Labyrinth
{
    public class Collectable : MonoBehaviour
    {
        private LevelManager _levelManager;

        public void Initialize(LevelManager levelManager)
        {
            _levelManager = levelManager;
        }

        public void OnTriggerEnter(Collider collision)
        {
            if (collision.gameObject.CompareTag("Player"))
            {
                PlayerController player = collision.gameObject.GetComponent<PlayerController>();
                if (player != null)
                {
                    player.AddCollectible();
                    _levelManager.CollectCollectable(this);
                }
            }
            else if (collision.gameObject.CompareTag("Enemy"))
            {
                EnemyAgent enemy = collision.gameObject.GetComponent<EnemyAgent>();
                if (enemy != null)
                {
                    enemy.CollectiblesHeld++;
                    _levelManager.CollectCollectable(this);
                }
            }
        }
    }
}