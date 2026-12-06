using Game.Data.Shared;
using Game.Data.Shared.Mobs;
using Game.Survival.Audio;
using Game.Survival.Cycle;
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
        private const float TargetReachedDistanceSqr = 0.04f;
        private const float DirectionThresholdSqr = 0.0001f;
        private const float LoseAggroMultiplier = 1.3f;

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

        [Header("Chase Settings")]
        [Tooltip("Radius within which the mob detects and begins chasing the player.")]
        [SerializeField, Min(0f)] private float _detectRadius = 4f;

        [Tooltip("Movement speed while chasing the player.")]
        [SerializeField, Min(0f)] private float _chaseSpeed = 3f;

        private Rigidbody2D _rb;
        private Transform _playerTransform;
        private Vector2 _spawnPoint;
        private Vector2 _roamTarget;
        private Vector2 _desiredVelocity;
        private MobState _currentState = MobState.Roam;
        private float _roamWaitTimer;
        private bool _isWaitingAtRoamPoint;
        private bool _hasTriggered;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();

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
            if (_hasTriggered)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            _rb.linearVelocity = _desiredVelocity;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryTriggerBattle(other.gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryTriggerBattle(collision.gameObject);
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
                _desiredVelocity = Vector2.zero;
                _isWaitingAtRoamPoint = true;
                _roamWaitTimer = _roamWaitTime;
                return;
            }

            _desiredVelocity = toTarget.normalized * _roamSpeed;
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

        private void PickNextRoamTarget()
        {
            _roamTarget = _spawnPoint + Random.insideUnitCircle * _roamRadius;
        }

        private void TryTriggerBattle(GameObject other)
        {
            if (_hasTriggered || other == null || !other.CompareTag(PlayerTag))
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
                SceneManager.LoadScene(_battleSceneName);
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
