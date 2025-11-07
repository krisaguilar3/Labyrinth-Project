using UnityEngine;

namespace GDD3400.Labyrinth
{
    public class LevelExitHandler : MonoBehaviour
    {
        [SerializeField] private LevelManager _levelManager;

        public void Initialize(LevelManager levelManager)
        {
            if (levelManager == null)
            {
                _levelManager = levelManager;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _levelManager.PlayerReachedExit();
            }
            else if (other.CompareTag("Enemy"))
            {
                _levelManager.EnemyReachedExit();
            }
        }
    }
}