using Game.Data.Shared;
using Game.Data.Shared.Mobs;
using Game.Survival.Audio;
using Game.Survival.Cycle;
using Game.Survival.Player.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Survival.Mob
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class MobController : MonoBehaviour
    {
        private enum MobState
        {
            Roam,
            Chase
        }

        private const string PlayerTag = "Player";
        private const float TargetReachedDistance = 0.2f;
        private const float TargetReachedDistanceSqr = TargetReachedDistance * TargetReachedDistance;
        private const float DirectionThresholdSqr = 0.0001f;
        private const float LoseAggroMultiplier = 1.3f;
        private const int RoamTargetMaxAttempts = 8;
        private const float StuckCheckInterval = 0.4f;
        private const float StuckMinMovementDistance = 0.08f;
        private const float StuckMinMovementSqr = StuckMinMovementDistance * StuckMinMovementDistance;
        private const float CollisionBounceCooldown = 0.35f;
        private const float BounceAngleSpreadDegrees = 45f;

        [Header("Data & Battle")]
        [Tooltip("Shared MobData ScriptableObject describing this mob.")]
        [SerializeField] private MobData _mobData;

        [Tooltip("Shared BattleContext ScriptableObject populated when triggering battle.")]
        [SerializeField] private BattleContext _battleContext;

        [Tooltip("Optional DayCycleManager to pause on encounter. Resolved automatically if unassigned.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Scene name to load when triggering battle.")]
        [SerializeField] private string _battleSceneName = "BattleScene";

        [Tooltip("When enabled, loads the battle scene immediately on contact with the player.")]
        [SerializeField] private bool _loadSceneOnTouch = false;

        [Header("Roam Settings")]
        [Tooltip("Maximum roam distance from the initial spawn point.")]
        [SerializeField, Min(0f)] private float _roamRadius = 3f;

        [Tooltip("Movement speed while roaming.")]
        [SerializeField, Min(0f)] private float _roamSpeed = 1.5f;

        [Tooltip("Seconds to wait after reaching a roam point before picking the next one.")]
        [SerializeField, Min(0f)] private float _roamWaitTime = 2f;

        [Tooltip("Maximum seconds spent trying to reach a single roam target before idling and picking a new one.")]
        [SerializeField, Min(0.5f)] private float _maxRoamDuration = 4f;

        [Tooltip("CircleCast radius used to validate roam paths against physical obstacles and shorelines.")]
        [SerializeField, Min(0.05f)] private float _roamObstacleCheckRadius = 0.35f;

        [Tooltip("Safe backoff distance from a hit obstacle surface along hit.normal.")]
        [SerializeField, Min(0.1f)] private float _obstacleBackoffDistance = 0.8f;

        [Header("Chase Settings")]
        [Tooltip("Radius within which the mob detects and begins chasing the player.")]
        [SerializeField, Min(0f)] private float _detectRadius = 4f;

        [Tooltip("Movement speed while chasing the player.")]
        [SerializeField, Min(0f)] private float _chaseSpeed = 3f;

        private readonly RaycastHit2D[] _castHits = new RaycastHit2D[8];
        private ContactFilter2D _solidContactFilter;

        private Rigidbody2D _rb;
        private Collider2D _ownCollider;
        private Transform _playerTransform;
        private Vector2 _spawnPoint;
        private Vector2 _roamTarget;
        private Vector2 _desiredVelocity;
        private Vector2 _lastStuckCheckPosition;
        private MobState _currentState = MobState.Roam;
        private float _roamWaitTimer;
        private float _roamElapsedTimer;
        private float _stuckCheckTimer;
        private float _nextCollisionBounceTime;
        private bool _isWaitingAtRoamPoint;
        private bool _hasTriggered;
        private bool _wasPaused;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _ownCollider = GetComponent<Collider2D>();

            _solidContactFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = false
            };

            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }
        }

        private void OnValidate()
        {
            _roamRadius = Mathf.Max(0f, _roamRadius);
            _roamSpeed = Mathf.Max(0f, _roamSpeed);
            _roamWaitTime = Mathf.Max(0f, _roamWaitTime);
            _maxRoamDuration = Mathf.Max(0.5f, _maxRoamDuration);
            _roamObstacleCheckRadius = Mathf.Max(0.05f, _roamObstacleCheckRadius);
            _obstacleBackoffDistance = Mathf.Max(0.1f, _obstacleBackoffDistance);
            _detectRadius = Mathf.Max(0f, _detectRadius);
            _chaseSpeed = Mathf.Max(0f, _chaseSpeed);
        }

        private void Start()
        {
            _spawnPoint = _rb.position;

            GameObject playerObject = GameObject.FindWithTag(PlayerTag);
            if (playerObject != null)
            {
                _playerTransform = playerObject.transform;
            }

            PickNextRoamTarget();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || IsGameplayPaused())
            {
                _wasPaused = true;
                _desiredVelocity = Vector2.zero;
                return;
            }

            if (_wasPaused)
            {
                _wasPaused = false;
                _stuckCheckTimer = 0f;
                _roamElapsedTimer = 0f;
                _lastStuckCheckPosition = _rb != null ? _rb.position : (Vector2)transform.position;
            }

            if (_hasTriggered)
            {
                _desiredVelocity = Vector2.zero;
                return;
            }

            UpdateStateTransitions();

            switch (_currentState)
            {
                case MobState.Roam:
                    UpdateRoam();
                    break;

                case MobState.Chase:
                    UpdateChase();
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (Time.timeScale <= 0f)
            {
                return;
            }

            if (_hasTriggered || IsGameplayPaused())
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            _rb.linearVelocity = _desiredVelocity;
        }

        private static bool IsGameplayPaused()
        {
            return Time.timeScale <= 0f
                || (InventoryController.Instance != null && InventoryController.Instance.IsOpen);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryTriggerBattle(other.gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryTriggerBattle(collision.gameObject);
            HandleRoamObstacleCollision(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleRoamObstacleCollision(collision);
        }

        private void UpdateStateTransitions()
        {
            if (_playerTransform == null)
            {
                return;
            }

            float sqrDistanceToPlayer = ((Vector2)_playerTransform.position - _rb.position).sqrMagnitude;

            if (_currentState == MobState.Roam)
            {
                if (sqrDistanceToPlayer <= _detectRadius * _detectRadius)
                {
                    _currentState = MobState.Chase;
                    _isWaitingAtRoamPoint = false;

                    if (_mobData != null && _mobData.Category == MobCategory.Sanity)
                    {
                        SurvivalAudioManager.Instance?.PlayRandomMonsterGrowl();
                    }
                }
            }
            else if (_currentState == MobState.Chase)
            {
                float loseAggroRadius = _detectRadius * LoseAggroMultiplier;
                if (sqrDistanceToPlayer > loseAggroRadius * loseAggroRadius)
                {
                    _currentState = MobState.Roam;
                    _isWaitingAtRoamPoint = false;
                    PickNextRoamTarget();
                }
            }
        }

        private void UpdateRoam()
        {
            if (_isWaitingAtRoamPoint)
            {
                _desiredVelocity = Vector2.zero;
                _roamWaitTimer -= Time.deltaTime;

                if (_roamWaitTimer <= 0f)
                {
                    _isWaitingAtRoamPoint = false;
                    PickNextRoamTarget();
                }

                return;
            }

            Vector2 toTarget = _roamTarget - _rb.position;
            if (toTarget.sqrMagnitude <= TargetReachedDistanceSqr)
            {
                EnterRoamWait();
                return;
            }

            _roamElapsedTimer += Time.deltaTime;
            if (_roamElapsedTimer >= _maxRoamDuration)
            {
                EnterRoamWait();
                return;
            }

            _stuckCheckTimer += Time.deltaTime;
            if (_stuckCheckTimer >= StuckCheckInterval)
            {
                float movedSqr = (_rb.position - _lastStuckCheckPosition).sqrMagnitude;
                _stuckCheckTimer = 0f;
                _lastStuckCheckPosition = _rb.position;

                if (movedSqr < StuckMinMovementSqr)
                {
                    Vector2 reverseDir = -toTarget;
                    if (reverseDir.sqrMagnitude <= DirectionThresholdSqr)
                    {
                        reverseDir = _spawnPoint - _rb.position;
                    }

                    Vector2? preferredDir = reverseDir.sqrMagnitude > DirectionThresholdSqr
                        ? reverseDir.normalized
                        : (Vector2?)null;

                    PickNextRoamTarget(preferredDir);
                    toTarget = _roamTarget - _rb.position;
                    if (toTarget.sqrMagnitude <= TargetReachedDistanceSqr)
                    {
                        EnterRoamWait();
                        return;
                    }
                }
            }

            _desiredVelocity = toTarget.normalized * _roamSpeed;
        }

        private void EnterRoamWait()
        {
            _desiredVelocity = Vector2.zero;
            _isWaitingAtRoamPoint = true;
            _roamWaitTimer = _roamWaitTime;
            _roamElapsedTimer = 0f;
            _stuckCheckTimer = 0f;
        }

        private void UpdateChase()
        {
            if (_playerTransform == null)
            {
                _currentState = MobState.Roam;
                _desiredVelocity = Vector2.zero;
                PickNextRoamTarget();
                return;
            }

            Vector2 toPlayer = (Vector2)_playerTransform.position - _rb.position;
            _desiredVelocity = toPlayer.sqrMagnitude > DirectionThresholdSqr
                ? toPlayer.normalized * _chaseSpeed
                : Vector2.zero;
        }

        private void PickNextRoamTarget(Vector2? preferredDirection = null)
        {
            Vector2 currentPos = _rb != null ? _rb.position : (Vector2)transform.position;
            _roamElapsedTimer = 0f;
            _stuckCheckTimer = 0f;
            _lastStuckCheckPosition = currentPos;

            bool hasSafeFallback = false;
            Vector2 bestSafeFallback = _spawnPoint;
            float bestFallbackDistSqr = 0f;

            for (int attempt = 0; attempt < RoamTargetMaxAttempts; attempt++)
            {
                Vector2 candidate;

                if (preferredDirection.HasValue && attempt < 4)
                {
                    float spread = attempt == 0 ? 0f : Random.Range(-BounceAngleSpreadDegrees, BounceAngleSpreadDegrees);
                    Vector2 dir = RotateVector2(preferredDirection.Value.normalized, spread);
                    float stepDist = Random.Range(Mathf.Max(TargetReachedDistance * 2f, _roamRadius * 0.45f), Mathf.Max(TargetReachedDistance * 2f, _roamRadius));
                    candidate = currentPos + dir * stepDist;

                    // Keep redirected roam target loosely anchored near spawn radius
                    Vector2 fromSpawn = candidate - _spawnPoint;
                    if (_roamRadius > 0f && fromSpawn.sqrMagnitude > _roamRadius * _roamRadius)
                    {
                        candidate = _spawnPoint + fromSpawn.normalized * _roamRadius;
                    }
                }
                else
                {
                    candidate = _spawnPoint + Random.insideUnitCircle * _roamRadius;
                }

                Vector2 toCandidate = candidate - currentPos;
                float distance = toCandidate.magnitude;
                if (distance <= TargetReachedDistance)
                {
                    continue;
                }

                Vector2 direction = toCandidate / distance;
                if (!TryFindBlockingHit(currentPos, direction, distance, out RaycastHit2D blockingHit))
                {
                    _roamTarget = candidate;
                    return;
                }

                Vector2 backedOffPoint = blockingHit.point + blockingHit.normal * _obstacleBackoffDistance;
                float safeDistSqr = (backedOffPoint - currentPos).sqrMagnitude;
                if (safeDistSqr > TargetReachedDistanceSqr && safeDistSqr > bestFallbackDistSqr)
                {
                    hasSafeFallback = true;
                    bestSafeFallback = backedOffPoint;
                    bestFallbackDistSqr = safeDistSqr;
                }
            }

            _roamTarget = hasSafeFallback ? bestSafeFallback : _spawnPoint;
        }

        private bool TryFindBlockingHit(Vector2 origin, Vector2 direction, float distance, out RaycastHit2D nearestHit)
        {
            nearestHit = default;
            int hitCount = Physics2D.CircleCast(origin, _roamObstacleCheckRadius, direction, _solidContactFilter, _castHits, distance);
            bool found = false;
            float minDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = _castHits[i];
                Collider2D col = hit.collider;

                if (col == null || col == _ownCollider || col.transform.IsChildOf(transform) || col.CompareTag(PlayerTag))
                {
                    continue;
                }

                if (hit.distance < minDistance)
                {
                    minDistance = hit.distance;
                    nearestHit = hit;
                    found = true;
                }
            }

            return found;
        }

        private void HandleRoamObstacleCollision(Collision2D collision)
        {
            if (_hasTriggered || _currentState != MobState.Roam || _isWaitingAtRoamPoint)
            {
                return;
            }

            if (collision == null || collision.gameObject.CompareTag(PlayerTag) || collision.contactCount <= 0)
            {
                return;
            }

            if (Time.time < _nextCollisionBounceTime)
            {
                return;
            }

            Vector2 contactNormal = collision.GetContact(0).normal;
            if (contactNormal.sqrMagnitude <= DirectionThresholdSqr)
            {
                return;
            }

            _nextCollisionBounceTime = Time.time + CollisionBounceCooldown;

            float randomAngle = Random.Range(-BounceAngleSpreadDegrees, BounceAngleSpreadDegrees);
            Vector2 bounceDirection = RotateVector2(contactNormal.normalized, randomAngle);
            PickNextRoamTarget(bounceDirection);
        }

        private static Vector2 RotateVector2(Vector2 vector, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
        }

        private void TryTriggerBattle(GameObject other)
        {
            if (_hasTriggered || IsGameplayPaused() || other == null || !other.CompareTag(PlayerTag))
            {
                return;
            }

            _hasTriggered = true;
            _desiredVelocity = Vector2.zero;

            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }

            _dayCycleManager?.Pause();
            SurvivalAudioManager.Instance?.PlayRandomMonsterGrowl();

            if (_battleContext != null)
            {
                _battleContext.SetEncounter(_mobData, other.transform.position);
            }

            string mobName = _mobData != null ? _mobData.MobName : name;
            Debug.Log($"[Battle Trigger] Encountered {mobName}!");

            if (_loadSceneOnTouch && !string.IsNullOrWhiteSpace(_battleSceneName))
            {
                SceneManager.LoadSceneAsync(_battleSceneName);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 roamCenter = Application.isPlaying ? (Vector3)_spawnPoint : transform.position;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(roamCenter, _roamRadius);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _detectRadius);
        }
    }
}
