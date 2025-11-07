using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace GDD3400.Labyrinth
{
    [RequireComponent(typeof(Rigidbody))]
    public class EnemyAgent : MonoBehaviour
    {
        #region Variables
        [Header("References")]
        [SerializeField] private LevelManager _levelManager;
        [SerializeField] private TextMeshProUGUI _collectiblesCountText;

        [Header("Movement Settings")]
        [SerializeField] private float _turnRate = 10f;
        [SerializeField] private float _maxSpeed = 5f;
        [SerializeField] private float _sightDistance = 25f;
        [SerializeField] private float _stoppingDistance = 1.5f;
        [SerializeField] private float _leavingPathDistance = 2f;
        [SerializeField] private float _minimumPathDistance = 6f;
        [SerializeField] private float _freezeDuration = 3f;
        [SerializeField] private float _fieldOfViewAngle = 120f;

        [Header("Debug")]
        [SerializeField] private bool _debugShowPath = true;
        [SerializeField] private bool _debugShowSight = true;
        [SerializeField] private bool _verboseDebug = true;

        private Vector3 _lastPosition;
        private float _stuckTimer = 0f;
        private float _stuckThreshold = 5f;

        // state machine
        private enum EnemyState
        {
            SearchingCollectibles,
            ChasingPlayer,
            HeadingToExit,
            Frozen
        }

        private EnemyState _currentState = EnemyState.SearchingCollectibles;
        private string _lastStateDebug = "";

        // movement variables
        private Vector3 _velocity;
        private Vector3 _floatingTarget;
        private Vector3 _destinationTarget;
        private List<PathNode> _path;
        private Rigidbody _rb;
        private LayerMask _wallLayer;
        private LayerMask _playerLayer;

        // game state variables
        private bool _isActive = true;
        private int _collectiblesHeld = 0;
        private float _frozenTimeRemaining = 0f;
        private Transform _playerTransform;
        private List<Collectable> _visibleCollectibles = new List<Collectable>();
        private Transform _exitTransform;
        private bool _playerVisible = false;
        private float _pathfindingCooldown = 0f;
        private float _pathfindingInterval = 0.5f;
        private float _debugUpdateTimer = 0f;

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
                Debug.Log($"Enemy collectibles changed to: {_collectiblesHeld}");
            }
        }
        #endregion

        #region Initialization
        public void Awake()
        {
            Debug.Log("EnemyAgent: Awake called");

            // grabs and stores the rigidbody component
            _rb = GetComponent<Rigidbody>();
            if (_rb == null)
            {
                Debug.LogError("EnemyAgent: No Rigidbody component found!");
                _rb = gameObject.AddComponent<Rigidbody>();
            }

            // configures rigidbody for proper movement
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            // grabs and stores the wall layer
            _wallLayer = LayerMask.GetMask("Walls");
            _playerLayer = LayerMask.GetMask("Player");

            Debug.Log($"EnemyAgent: Initialized with wall layer: {_wallLayer.value}, player layer: {_playerLayer.value}");
        }

        public void Start()
        {
            Debug.Log("EnemyAgent: Start called");

            // if we didn't manually set the level manager, find it
            if (_levelManager == null)
            {
                _levelManager = FindObjectOfType<LevelManager>();
                Debug.Log("EnemyAgent: Found LevelManager via FindObjectOfType");
            }

            // if we still don't have a level manager, throw an error
            if (_levelManager == null)
            {
                Debug.LogError("EnemyAgent: Unable To Find Level Manager");
            }

            // finds the player
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                _playerTransform = playerObj.transform;
                Debug.Log($"EnemyAgent: Found player at position {_playerTransform.position}");
            }
            else
            {
                Debug.LogError("EnemyAgent: No GameObject with Player tag found!");
            }

            // finds the exit
            GameObject exitObj = GameObject.FindGameObjectWithTag("Exit");
            if (exitObj != null)
            {
                _exitTransform = exitObj.transform;
                Debug.Log($"EnemyAgent: Found exit at position {_exitTransform.position}");
            }
            else
            {
                Debug.LogError("EnemyAgent: No GameObject with Exit tag found!");
            }

            // intializes collectibles text
            UpdateCollectiblesText();

            // starts searching for collectibles
            Debug.Log("EnemyAgent: Starting initial collectible search");
            FindNewCollectibleTarget();

            // logs initial state
            LogState();
        }

        private void UpdateCollectiblesText()
        {
            if (_collectiblesCountText != null)
            {
                _collectiblesCountText.text = "Enemy Collectibles: " + _collectiblesHeld;
                Debug.Log($"EnemyAgent: Updated collectibles text to: {_collectiblesCountText.text}");
            }
            else
            {
                Debug.LogWarning("EnemyAgent: _collectiblesCountText is null!");
            }
        }

        private void LogState()
        {
            string stateInfo = $"State: {_currentState}, " + $"Position: {transform.position}, " + $"Velocity: {_velocity}, " + $"Target: {_floatingTarget}, " + $"Player visible: {_playerVisible}, " + $"Collectibles held: {_collectiblesHeld}";

            // only logs if state changed or on timer
            if (stateInfo != _lastStateDebug || _debugUpdateTimer <= 0)
            {
                Debug.Log($"EnemyAgent: {stateInfo}");
                _lastStateDebug = stateInfo;
                _debugUpdateTimer = 1.0f;
            }
        }
        #endregion

        #region Update Logic
        public void Update()
        {
            if (!_isActive)
            {
                if (_verboseDebug)
                {
                    Debug.Log("EnemyAgent: Not active, skipping Update");
                }

                return;
            }

            _debugUpdateTimer -= Time.deltaTime;

            // handles frozen state
            if (_currentState == EnemyState.Frozen)
            {
                _frozenTimeRemaining -= Time.deltaTime;
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Frozen, time remaining: {_frozenTimeRemaining}");
                }

                if (_frozenTimeRemaining <= 0)
                {
                    Debug.Log("EnemyAgent: Unfreezing");
                    Unfreeze();
                }

                return;
            }

            // updates pathfinding cooldown
            _pathfindingCooldown -= Time.deltaTime;

            // detects player and collectibles
            Perception();

            // state machine logic
            StateMachine();

            // debug visualization
            if (_debugShowSight)
            {
                Debug.DrawRay(transform.position, transform.forward * _sightDistance, _playerVisible ? Color.red : Color.yellow);
            }

            // logs state periodically
            // this way, if something goes wrong it's obvious where the issue is
            if (_verboseDebug)
            {
                LogState();
            }

            // checks if the enemy is stuck
            if (_currentState != EnemyState.Frozen)
            {
                float distanceMoved = Vector3.Distance(transform.position, _lastPosition);
                if (distanceMoved < 0.1f)
                {
                    _stuckTimer += Time.deltaTime;
                    if (_verboseDebug) Debug.Log($"EnemyAgent: Possibly stuck, timer: {_stuckTimer}");

                    if (_stuckTimer > _stuckThreshold)
                    {
                        Debug.LogWarning("EnemyAgent: The guy is stuck! Resetting to searching state");
                        _currentState = EnemyState.SearchingCollectibles;
                        _stuckTimer = 0f;
                        FindNewCollectibleTarget();
                    }
                }
                else
                {
                    _stuckTimer = 0f;
                }
            }

            _lastPosition = transform.position;
        }

        private void Perception()
        {
            // checks if player is visible
            bool wasPlayerVisible = _playerVisible;
            _playerVisible = CanSeePlayer();

            if (_playerVisible != wasPlayerVisible)
            {
                Debug.Log($"EnemyAgent: Player visibility changed to: {_playerVisible}");
            }

            // updates visible collectibles list
            UpdateVisibleCollectibles();
        }

        private void StateMachine()
        {
            EnemyState previousState = _currentState;

            switch (_currentState)
            {
                case EnemyState.SearchingCollectibles:
                    HandleSearchingState();
                    break;

                case EnemyState.ChasingPlayer:
                    HandleChasingState();
                    break;

                case EnemyState.HeadingToExit:
                    HandleExitState();
                    break;
            }

            // logs state changes
            if (previousState != _currentState)
            {
                Debug.Log($"EnemyAgent: State changed from {previousState} to {_currentState}");
            }
        }

        private void HandleSearchingState()
        {
            // if the player is visible, switches to chasing
            if (_playerVisible)
            {
                Debug.Log("EnemyAgent: Player spotted, switching to chase state");
                _currentState = EnemyState.ChasingPlayer;

                return;
            }

            // if the enemy has all collectibles, it heads to exit
            if (_collectiblesHeld == _levelManager.GetTotalCollectiblesInLevel())
            {
                Debug.Log("EnemyAgent: I have all collectibles, heading to exit");
                _currentState = EnemyState.HeadingToExit;
                SetDestinationTarget(_exitTransform.position);

                return;
            }

            if (_path != null && _path.Count > 0)
            {
                float distToDestination = Vector3.Distance(transform.position, _destinationTarget);
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Distance to destination: {distToDestination}");
                }

                if (distToDestination < _stoppingDistance)
                {
                    Debug.Log("EnemyAgent: Reached destination, finding new target");
                    FindNewCollectibleTarget();
                }
                else
                {
                    if (_verboseDebug)
                    {
                        Debug.Log("EnemyAgent: Following path to collectible");
                    }

                    PathFollowing();
                }
            }
            else
            {
                Debug.Log("EnemyAgent: No path, finding new target");
                FindNewCollectibleTarget();
            }
        }

        private void HandleChasingState()
        {
            // checks if player is frozen
            PlayerController playerController = _playerTransform.GetComponent<PlayerController>();
            if (playerController != null && !playerController.IsActive)
            {
                Debug.Log("EnemyAgent: Player is frozen, returning to search");
                _currentState = EnemyState.SearchingCollectibles;
                FindNewCollectibleTarget();

                return;
            }

            // if player is not visible anymore, goes back to searching
            if (!_playerVisible)
            {
                Debug.Log("EnemyAgent: Lost sight of player, returning to search");
                _currentState = EnemyState.SearchingCollectibles;
                FindNewCollectibleTarget();

                return;
            }

            // chases the player directly
            if (_pathfindingCooldown <= 0)
            {
                Debug.Log($"EnemyAgent: Updating path to player at {_playerTransform.position}");
                SetDestinationTarget(_playerTransform.position);
                _pathfindingCooldown = _pathfindingInterval;
            }

            // follows the path to the player
            if (_path != null && _path.Count > 0)
            {
                if (_verboseDebug) Debug.Log("EnemyAgent: Following path to player");

                PathFollowing();
            }
            else
            {
                Debug.LogWarning("EnemyAgent: No path to player!");
            }
        }

        private void HandleExitState()
        {
            float distToExit = Vector3.Distance(transform.position, _exitTransform.position);
            if (_playerVisible && distToExit > _stoppingDistance * 3)
            {
                Debug.Log("EnemyAgent: Spotted player while heading to exit, switching to chase");
                _currentState = EnemyState.ChasingPlayer;

                return;
            }

            if (distToExit < _stoppingDistance)
            {
                Debug.Log("EnemyAgent: Reached exit, winning game");
                _levelManager.EnemyReachedExit();

                return;
            }

            if (_pathfindingCooldown <= 0)
            {
                Debug.Log("EnemyAgent: Updating path to exit");
                SetDestinationTarget(_exitTransform.position);
                _pathfindingCooldown = _pathfindingInterval;
            }

            if (_path != null && _path.Count > 0)
            {
                if (_verboseDebug)
                {
                    Debug.Log("EnemyAgent: Following path to exit");
                }

                PathFollowing();
            }
        }
        #endregion

        #region Perception Methods
        private bool CanSeePlayer()
        {
            if (_playerTransform == null)
            {
                Debug.LogWarning("EnemyAgent: CanSeePlayer called but _playerTransform is null");

                return false;
            }

            // checks if player is frozen - don't chase frozen players
            PlayerController playerController = _playerTransform.GetComponent<PlayerController>();
            if (playerController != null && !playerController.IsActive)
            {
                if (_verboseDebug)
                {
                    Debug.Log("EnemyAgent: Player is frozen, ignoring");
                }

                return false;
            }

            Vector3 directionToPlayer = _playerTransform.position - transform.position;
            float distanceToPlayer = directionToPlayer.magnitude;

            // checks if player is within sight distance
            if (distanceToPlayer > _sightDistance)
            {
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Player too far ({distanceToPlayer} > {_sightDistance})");
                }

                return false;
            }

            // checks if player is within field of view
            float angleToPlayer = Vector3.Angle(transform.forward, directionToPlayer);
            if (angleToPlayer > _fieldOfViewAngle / 2)
            {
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Player outside FOV ({angleToPlayer} > {_fieldOfViewAngle / 2})");
                }

                return false;
            }

            // checks if there's a wall between enemy and player
            RaycastHit hit;
            if (Physics.Raycast(transform.position, directionToPlayer.normalized, out hit, distanceToPlayer, _wallLayer))
            {
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Wall blocking view to player (hit: {hit.collider.name})");
                }

                return false;
            }

            if (_verboseDebug)
            {
                Debug.Log("EnemyAgent: Player is visible");
            }

            return true;
        }

        private void UpdateVisibleCollectibles()
        {
            _visibleCollectibles.Clear();

            // only finds collectibles that are in the scene and active
            Collectable[] allCollectibles = FindObjectsOfType<Collectable>(false);
            if (_verboseDebug)
            {
                Debug.Log($"EnemyAgent: Found {allCollectibles.Length} collectibles in scene");
            }

            foreach (Collectable collectible in allCollectibles)
            {
                Vector3 directionToCollectible = collectible.transform.position - transform.position;
                float distanceToCollectible = directionToCollectible.magnitude;

                // checks if collectible is within sight distance
                if (distanceToCollectible > _sightDistance)
                {
                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Collectible too far ({distanceToCollectible} > {_sightDistance})");
                    }

                    continue;
                }

                // checks if collectible is within field of view
                float angleToCollectible = Vector3.Angle(transform.forward, directionToCollectible);
                if (angleToCollectible > _fieldOfViewAngle / 2)
                {
                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Collectible outside FOV ({angleToCollectible} > {_fieldOfViewAngle / 2})");
                    }

                    continue;
                }

                // checks if there's a wall between enemy and collectible
                RaycastHit hit;
                if (Physics.Raycast(transform.position, directionToCollectible.normalized, out hit, distanceToCollectible, _wallLayer))
                {
                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Wall blocking view to collectible (hit: {hit.collider.name})");
                    }

                    continue;
                }

                _visibleCollectibles.Add(collectible);
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Collectible at {collectible.transform.position} is visible");
                }
            }

            if (_verboseDebug)
            {
                Debug.Log($"EnemyAgent: {_visibleCollectibles.Count} collectibles are visible");
            }
        }

        private void FindNewCollectibleTarget()
        {
            Debug.Log("EnemyAgent: Finding new collectible target");

            // first checks if there are any visible collectibles
            if (_visibleCollectibles.Count > 0)
            {
                // finds the closest visible collectible
                Collectable closestCollectible = _visibleCollectibles[0];
                float closestDistance = Vector3.Distance(transform.position, closestCollectible.transform.position);

                for (int i = 1; i < _visibleCollectibles.Count; i++)
                {
                    float distance = Vector3.Distance(transform.position, _visibleCollectibles[i].transform.position);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestCollectible = _visibleCollectibles[i];
                    }
                }

                Debug.Log($"EnemyAgent: Targeting visible collectible at {closestCollectible.transform.position}");
                SetDestinationTarget(closestCollectible.transform.position);
                return;
            }

            // if no visible collectibles, wander randomly
            Vector3 randomDirection = new Vector3(UnityEngine.Random.Range(-1f, 1f), 0, UnityEngine.Random.Range(-1f, 1f)).normalized;

            // gets a random distance between 5 and 15 units
            float randomDistance = UnityEngine.Random.Range(5f, 15f);
            Vector3 randomTarget = transform.position + randomDirection * randomDistance;

            // makes sure the target is within the maze (uses level manager to find a valid node)
            PathNode targetNode = _levelManager.GetNode(randomTarget);
            if (targetNode != null)
            {
                randomTarget = targetNode.transform.position;
            }

            Debug.Log($"EnemyAgent: No visible collectibles, wandering to {randomTarget}");

            SetDestinationTarget(randomTarget);
        }
        #endregion

        #region Path Following
        private void PathFollowing()
        {
            if (_path == null || _path.Count == 0)
            {
                Debug.LogWarning("EnemyAgent: PathFollowing called with null or empty path");

                return;
            }

            int closestNodeIndex = GetClosestNode();
            if (closestNodeIndex < 0)
            {
                Debug.LogWarning("EnemyAgent: GetClosestNode returned invalid index");

                return;
            }

            int nextNodeIndex = closestNodeIndex + 1;

            PathNode targetNode = null;
            if (nextNodeIndex < _path.Count)
            {
                targetNode = _path[nextNodeIndex];
            }
            else if (closestNodeIndex < _path.Count)
            {
                targetNode = _path[closestNodeIndex];
            }

            if (targetNode != null)
            {
                _floatingTarget = targetNode.transform.position;

                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Following path to node at {_floatingTarget}");
                }
            }
            else
            {
                Debug.LogWarning("EnemyAgent: No valid target node found in path");
            }
        }

        public void SetDestinationTarget(Vector3 destination)
        {
            Debug.Log($"EnemyAgent: Setting destination target to {destination}");
            _destinationTarget = destination;

            // if the straight line distance is greater than our minimum required, uses pathfinding
            float distToDestination = Vector3.Distance(transform.position, destination);
            if (distToDestination > _minimumPathDistance)
            {
                PathNode startNode = _levelManager.GetNode(transform.position);
                PathNode endNode = _levelManager.GetNode(destination);

                if (startNode != null && endNode != null)
                {
                    Debug.Log($"EnemyAgent: Pathfinding from {startNode.transform.position} to {endNode.transform.position}");
                    _path = Pathfinder.FindPath(startNode, endNode);

                    if (_path != null)
                    {
                        Debug.Log($"EnemyAgent: Path found with {_path.Count} nodes");

                        if (_debugShowPath)
                        {
                            StartCoroutine(DrawPathDebugLines(_path));
                        }
                    }
                    else
                    {
                        Debug.LogWarning("EnemyAgent: Pathfinder returned null path");
                        _floatingTarget = destination;
                    }
                }
                else
                {
                    Debug.LogWarning($"EnemyAgent: Could not find valid nodes for pathfinding. StartNode: {(startNode != null ? "valid" : "null")}, EndNode: {(endNode != null ? "valid" : "null")}");
                    // if we can't find valid nodes, it moves directly to destination
                    _floatingTarget = destination;
                    _path = null;
                }
            }
            // for short distances, moves directly to destination
            else
            {
                Debug.Log($"EnemyAgent: Destination is close ({distToDestination} < {_minimumPathDistance}), moving directly");
                _floatingTarget = destination;
                _path = null;
            }
        }

        private int GetClosestNode()
        {
            if (_path == null || _path.Count == 0)
            {
                Debug.LogWarning("EnemyAgent: GetClosestNode called with null or empty path");

                return -1;
            }

            int closestNodeIndex = 0;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < _path.Count; i++)
            {
                if (_path[i] == null)
                {
                    Debug.LogWarning($"EnemyAgent: Path node at index {i} is null");

                    continue;
                }

                float distance = Vector3.Distance(transform.position, _path[i].transform.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestNodeIndex = i;
                }
            }

            if (_verboseDebug)
            {
                Debug.Log($"EnemyAgent: Closest node is at index {closestNodeIndex} with distance {closestDistance}");
            }

            return closestNodeIndex;
        }
        #endregion

        #region Movement and Physics
        private void FixedUpdate()
        {
            if (!_isActive)
            {
                if (_verboseDebug)
                {
                    Debug.Log("EnemyAgent: Not active, skipping FixedUpdate");
                }

                return;
            }

            if (_currentState == EnemyState.Frozen)
            {
                // applies drag when frozen
                _rb.linearVelocity *= 0.9f;

                return;
            }

            if (_debugShowSight)
            {
                Debug.DrawLine(this.transform.position, _floatingTarget, Color.green);
            }

            // if we have a floating target and we are not close enough to it, the enemy moves towards it
            if (_floatingTarget != Vector3.zero)
            {
                float distToTarget = Vector3.Distance(transform.position, _floatingTarget);
                if (_verboseDebug)
                {
                    Debug.Log($"EnemyAgent: Distance to floating target: {distToTarget}");
                }

                if (distToTarget > _stoppingDistance)
                {
                    // calculates the direction to the target position
                    Vector3 direction = (_floatingTarget - transform.position).normalized;

                    // checks for walls and avoid them
                    AvoidWalls(ref direction);

                    // calculates the movement vector
                    _velocity = direction * _maxSpeed;

                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Moving with velocity {_velocity}");
                    }
                }
                // if we are close enough to the floating target, slow down
                else
                {
                    _velocity *= 0.95f;
                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Close to target, slowing down to {_velocity.magnitude}");
                    }
                }

                // calculates the desired rotation towards the movement vector
                if (_velocity.magnitude > 0.1f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(_velocity);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _turnRate);

                    if (_verboseDebug)
                    {
                        Debug.Log($"EnemyAgent: Rotating to {transform.rotation.eulerAngles}");
                    }
                }

                // applies velocity directly to transform for more reliable movement
                transform.position += _velocity * Time.fixedDeltaTime;

                // sets rigidbody velocity for physics interactions
                _rb.linearVelocity = _velocity;
            }
            else
            {
                Debug.LogWarning("EnemyAgent: No floating target set");
                _rb.linearVelocity = Vector3.zero;
            }

            // keeps enemy from being silly and going up
            Vector3 currentPos = transform.position;
            if (Mathf.Abs(currentPos.y - 1.0f) > 0f)
            {
                currentPos.y = 0f;
                transform.position = currentPos;
                _rb.linearVelocity = new Vector3(_rb.linearVelocity.x, 0, _rb.linearVelocity.z);

                Debug.LogWarning($"EnemyAgent: Y position corrected from {transform.position.y} to 0");
            }
        }

        private void AvoidWalls(ref Vector3 direction)
        {
            // casts rays in multiple directions to detect walls
            float rayLength = 2.0f;
            float avoidanceWeight = 0.5f;

            // forward ray
            RaycastHit hit;
            if (Physics.Raycast(transform.position, direction, out hit, rayLength, _wallLayer))
            {
                Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal).normalized;
                direction = Vector3.Lerp(direction, avoidDirection, avoidanceWeight);
                Debug.Log($"EnemyAgent: Wall detected ahead, adjusting direction to {direction}");
            }

            // side rays
            Vector3 rightDirection = Quaternion.Euler(0, 45, 0) * direction;
            if (Physics.Raycast(transform.position, rightDirection, out hit, rayLength * 0.75f, _wallLayer))
            {
                Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal).normalized;
                direction = Vector3.Lerp(direction, avoidDirection, avoidanceWeight * 0.7f);
                Debug.Log($"EnemyAgent: Wall detected to right, adjusting direction to {direction}");
            }

            Vector3 leftDirection = Quaternion.Euler(0, -45, 0) * direction;
            if (Physics.Raycast(transform.position, leftDirection, out hit, rayLength * 0.75f, _wallLayer))
            {
                Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal).normalized;
                direction = Vector3.Lerp(direction, avoidDirection, avoidanceWeight * 0.7f);
                Debug.Log($"EnemyAgent: Wall detected to left, adjusting direction to {direction}");
            }

            // normalizes the direction
            direction.Normalize();
        }
        #endregion

        #region Collision Handling
        private void OnCollisionEnter(Collision collision)
        {
            Debug.Log($"EnemyAgent: Collision with {collision.gameObject.name}, tag: {collision.gameObject.tag}");

            // ignores collisions when frozen
            if (_currentState == EnemyState.Frozen)
            {
                Debug.Log("EnemyAgent: Ignoring collision while frozen");

                return;
            }

            // checks if we collided with the player
            if (collision.gameObject.CompareTag("Player"))
            {
                Debug.Log("EnemyAgent: Collided with player");

                PlayerController playerController = collision.gameObject.GetComponent<PlayerController>();

                if (playerController != null && playerController.IsActive && !playerController.IsDashing)
                {
                    Debug.Log("EnemyAgent: Player controller is valid and active, and player is not dashing");

                    // if player has collectibles, steals one
                    if (playerController.CollectiblesHeld > 0)
                    {
                        Debug.Log($"EnemyAgent: Stealing collectible from player (had {playerController.CollectiblesHeld})");
                        playerController.CollectiblesHeld--;
                        CollectiblesHeld++;

                        // freezes the player
                        Debug.Log($"EnemyAgent: Freezing player for {_freezeDuration} seconds");
                        playerController.Freeze(_freezeDuration);

                        // after freezing player, switches to searching state
                        _currentState = EnemyState.SearchingCollectibles;
                        FindNewCollectibleTarget();

                        // if the enemy now have all collectibles, heads to exit
                        if (CollectiblesHeld == _levelManager.GetTotalCollectiblesInLevel())
                        {
                            Debug.Log("EnemyAgent: Now have all collectibles, heading to exit");
                            _currentState = EnemyState.HeadingToExit;
                            SetDestinationTarget(_exitTransform.position);
                        }
                    }
                    else
                    {
                        // just freezes the player if they have no collectibles
                        Debug.Log("EnemyAgent: Player has no collectibles, just freezing");
                        playerController.Freeze(_freezeDuration);

                        // after freezing player, switches to searching state
                        _currentState = EnemyState.SearchingCollectibles;
                        FindNewCollectibleTarget();
                    }
                }
                else
                {
                    Debug.LogWarning($"EnemyAgent: Player controller is null, inactive, or player is dashing");
                }
            }
        }

        public void Freeze(float duration)
        {
            Debug.Log($"EnemyAgent: Freezing for {duration} seconds");
            _currentState = EnemyState.Frozen;
            _frozenTimeRemaining = duration;
            _velocity = Vector3.zero;
            _rb.linearVelocity = Vector3.zero;

            // visual indication of frozen state
            Renderer renderer = GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = Color.blue;
                Debug.Log("EnemyAgent: Changed color to blue for frozen state");
            }
            else
            {
                Debug.LogWarning("EnemyAgent: No renderer found to change color");

                // tries to find renderer in children
                renderer = GetComponentInChildren<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = Color.blue;
                    Debug.Log("EnemyAgent: Changed child renderer color to blue for frozen state");
                }
                else
                {
                    Debug.LogError("EnemyAgent: No renderer found in self or children!");
                }
            }
        }

        private void Unfreeze()
        {
            Debug.Log("EnemyAgent: Unfreezing");
            // resets to searching state
            _currentState = EnemyState.SearchingCollectibles;

            // resets visual indication
            Renderer renderer = GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = Color.white;
            }
            else
            {
                // tries to find renderer in children
                renderer = GetComponentInChildren<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = Color.white;
                }
            }

            // finds a new target
            FindNewCollectibleTarget();
        }

        public bool StealCollectible()
        {
            if (_collectiblesHeld > 0)
            {
                Debug.Log("EnemyAgent: Collectible stolen from enemy");
                _collectiblesHeld--;
                UpdateCollectiblesText();

                return true;
            }
            Debug.Log("EnemyAgent: No collectibles to steal");

            return false;
        }
        #endregion

        #region Debug
        private IEnumerator DrawPathDebugLines(List<PathNode> path)
        {
            if (path == null || path.Count < 2)
            {
                Debug.LogWarning("EnemyAgent: Cannot draw path, path is null or too short");

                yield break;
            }

            for (int i = 0; i < path.Count - 1; i++)
            {
                if (path[i] == null || path[i + 1] == null)
                {
                    Debug.LogWarning($"EnemyAgent: Cannot draw path segment {i}, node is null");

                    continue;
                }

                Debug.DrawLine(path[i].transform.position, path[i + 1].transform.position, Color.red, 0.5f);

                yield return new WaitForSeconds(0.01f);
            }
        }
    }

}
#endregion