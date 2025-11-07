using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TMPro;

namespace GDD3400.Labyrinth
{
    public class LevelManager : MonoBehaviour
    {
        [Header("Level Settings")]
        [SerializeField] private float _diagonalTileCost = 1.41f;
        [SerializeField] private int _totalCollectiblesInLevel = 3;

        [Header("References")]
        [SerializeField] private PlayerController _player;
        [SerializeField] private EnemyAgent _enemy;
        [SerializeField] List<Collectable> _collectables = new List<Collectable>();
        [SerializeField] LevelExitHandler _levelExit;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI _levelCompleteText;
        [SerializeField] private TextMeshProUGUI _gameStatusText;

        private List<TileHandler> _tiles = new List<TileHandler>();
        private Dictionary<Vector2Int, PathNode> _nodeMap = new Dictionary<Vector2Int, PathNode>();
        private int _collectiblesCollected = 0;

        private void Awake()
        {
            InitializeTiles();

            // initializes exit
            if (_levelExit != null)
                _levelExit.Initialize(this);

            // initializes collectibles
            foreach (var collectable in _collectables)
            {
                collectable.Initialize(this);
            }

            // finds player and enemy if not assigned (emergency only)
            if (_player == null)
                _player = FindObjectOfType<PlayerController>();

            if (_enemy == null)
                _enemy = FindObjectOfType<EnemyAgent>();

            // updates UI
            UpdateGameStatusText();
        }

        private void InitializeTiles()
        {
            // collects all the tiles that are children of the level manager
            _tiles = GetComponentsInChildren<TileHandler>(false).ToList();

            // initializes all the tiles and generate a map of all the nodes
            foreach (var tile in _tiles)
            {
                // creates the node map for the tile
                tile.CreateNodeMap(_nodeMap);
            }

            Debug.Log("Level Contains: " + _nodeMap.Count + " nodes");

            // generates the connections between them
            foreach (var node in _nodeMap)
            {
                node.Value.GenerateConnections(_nodeMap, _diagonalTileCost);
            }
        }

        public PathNode GetNode(Vector2Int position)
        {
            if (_nodeMap.ContainsKey(position))
            {
                return _nodeMap[position];
            }
            return null;
        }

        public PathNode GetNode(Vector3 position)
        {
            int x = Mathf.RoundToInt(position.x / 2.0f) * 2;
            int z = Mathf.RoundToInt(position.z / 2.0f) * 2;

            // tries to get the node at the nearest 2,2 tile
            PathNode node = GetNode(new Vector2Int(x, z));
            if (node != null) return node;

            // if no node, searches the surrounding tiles
            List<PathNode> nodes = new List<PathNode>();
            for (int offsetX = -2; offsetX <= 2; offsetX += 2)
            {
                for (int offsetZ = -2; offsetZ <= 2; offsetZ += 2)
                {
                    node = GetNode(new Vector2Int(x + offsetX, z + offsetZ));
                    if (node != null) nodes.Add(node);
                }
            }

            // returns the closest node we find
            if (nodes.Count > 0)
                return nodes.OrderBy(n => Vector3.Distance(n.transform.position, position)).FirstOrDefault();

            // if we don't have a node, returns null
            return null;
        }

        public void CollectCollectable(Collectable collectable)
        {
            _collectables.Remove(collectable);
            _collectiblesCollected++;
            Destroy(collectable.gameObject);

            UpdateGameStatusText();
        }

        private void UpdateGameStatusText()
        {
            if (_gameStatusText != null)
            {
                // checks if either player or enemy has all collectibles
                bool playerHasAll = (_player != null && _player.CollectiblesHeld == _totalCollectiblesInLevel);
                bool enemyHasAll = (_enemy != null && _enemy.CollectiblesHeld == _totalCollectiblesInLevel);

                if (playerHasAll || enemyHasAll)
                {
                    _gameStatusText.text = "Get to the exit!";
                    Debug.Log($"LevelManager: Win condition met! Player has {_player.CollectiblesHeld}, Enemy has {_enemy.CollectiblesHeld}");
                }
                else
                {
                    int remainingToCollect = _totalCollectiblesInLevel - _collectiblesCollected;
                    if (remainingToCollect > 0)
                    {
                        _gameStatusText.text = "Collectibles Remaining: " + remainingToCollect;
                    }
                    else
                    {
                        // if all collectibles are collected but split between player and enemy
                        _gameStatusText.text = "Steal collectibles from your opponent!";
                        Debug.Log($"LevelManager: Collectibles split! Player has {_player.CollectiblesHeld}, Enemy has {_enemy.CollectiblesHeld}");
                    }
                }
            }

            if (_levelCompleteText != null)
            {
                _levelCompleteText.text = "";
            }
        }

        public void PlayerReachedExit()
        {
            // checks if player has all collectibles
            if (_player != null && _player.CollectiblesHeld == _totalCollectiblesInLevel)
            {
                if (_levelCompleteText != null)
                {
                    _levelCompleteText.text = "Player wins!";
                }

                // disables player and enemy movement
                if (_player != null) _player.IsActive = false;
                if (_enemy != null) _enemy.IsActive = false;

                Debug.Log("LevelManager: Player won the game!");
            }
            else
            {
                if (_gameStatusText != null)
                {
                    _gameStatusText.text = "You need all collectibles to win!";
                }

                Debug.Log($"LevelManager: Player at exit but only has {_player.CollectiblesHeld}/{_totalCollectiblesInLevel} collectibles");
            }
        }

        public void EnemyReachedExit()
        {
            // checks if enemy has all collectibles
            if (_enemy != null && _enemy.CollectiblesHeld == _totalCollectiblesInLevel)
            {
                if (_levelCompleteText != null)
                {
                    _levelCompleteText.text = "Enemy wins!";
                }

                // disables player and enemy movement
                if (_player != null) _player.IsActive = false;
                if (_enemy != null) _enemy.IsActive = false;

                Debug.Log("LevelManager: Enemy won the game!");
            }
            else
            {
                Debug.Log($"LevelManager: Enemy at exit but only has {_enemy.CollectiblesHeld}/{_totalCollectiblesInLevel} collectibles");
            }
        }

        public bool AreAllCollectiblesCollected()
        {
            return _collectables.Count == 0;
        }

        public bool HasSomeoneCollectedAllCollectibles()
        {
            bool playerHasAll = (_player != null && _player.CollectiblesHeld == _totalCollectiblesInLevel);
            bool enemyHasAll = (_enemy != null && _enemy.CollectiblesHeld == _totalCollectiblesInLevel);

            return playerHasAll || enemyHasAll;
        }

        public int GetTotalCollectiblesInLevel()
        {
            return _totalCollectiblesInLevel;
        }
    }
}