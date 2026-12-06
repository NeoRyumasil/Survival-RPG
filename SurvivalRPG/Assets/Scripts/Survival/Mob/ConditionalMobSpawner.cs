using System.Collections;
using System.Collections.Generic;
using Game.Data.Shared.Player;
using Game.Survival.Audio;
using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Mob
{
    public enum SpawnConditionType
    {
        Always = 0,
        DayPhase = 1,
        SanityAtOrBelow = 2
    }

    public enum SpawnOriginType
    {
        AroundSpawner = 0,
        AroundPlayer = 1
    }

    public class ConditionalMobSpawner : MonoBehaviour
    {
        private const string PlayerTag = "Player";
        private const float MinSpawnInterval = 0.1f;
        private const float ZeroSanityEpsilon = 0.001f;

        [Header("Target Mob")]
        [Tooltip("Mob prefab managed by this spawner (1 spawner prefab = 1 mob type).")]
        [SerializeField] private GameObject _mobPrefab;

        [Tooltip("Maximum number of active instances spawned by this spawner simultaneously.")]
        [SerializeField, Min(0)] private int _maxActiveMobs = 2;

        [Tooltip("Interval in seconds between spawn attempts while the condition is met.")]
        [SerializeField, Min(MinSpawnInterval)] private float _spawnInterval = 10f;

        [Tooltip("Optional parent Transform in the Hierarchy to keep spawned mobs organized.")]
        [SerializeField] private Transform _mobContainer;

        [Header("Spawn Condition")]
        [Tooltip("Condition governing when this spawner is allowed to spawn mobs.")]
        [SerializeField] private SpawnConditionType _conditionType = SpawnConditionType.DayPhase;

        [Tooltip("When enabled, automatically destroys all active mobs spawned by this spawner when the condition is no longer met.")]
        [SerializeField] private bool _despawnWhenConditionInvalid = true;

        [Tooltip("Allow spawning during Day (used when Condition Type is DayPhase).")]
        [SerializeField] private bool _allowDay = false;

        [Tooltip("Allow spawning during Dusk (used when Condition Type is DayPhase).")]
        [SerializeField] private bool _allowDusk = true;

        [Tooltip("Allow spawning during Night (used when Condition Type is DayPhase).")]
        [SerializeField] private bool _allowNight = true;

        [Tooltip("Normalized Sanity ratio threshold (0-1) for SanityAtOrBelow (e.g., 0.2 for LurkWeaver, 0 for NightWalker).")]
        [SerializeField, Range(0f, 1f)] private float _sanityRatioThreshold = 0.2f;

        [Header("Spawn Location & Validation")]
        [Tooltip("Whether spawn positions are sampled around this spawner or around the player.")]
        [SerializeField] private SpawnOriginType _originType = SpawnOriginType.AroundPlayer;

        [Tooltip("Minimum spawn distance from the chosen origin (can be 0 when AroundSpawner).")]
        [SerializeField, Min(0f)] private float _minSpawnRadius = 6f;

        [Tooltip("Maximum spawn distance from the chosen origin.")]
        [SerializeField, Min(0f)] private float _maxSpawnRadius = 11f;

        [Tooltip("Clearance radius tested against Blocked Layers to prevent spawning inside obstacles.")]
        [SerializeField, Min(0f)] private float _spawnClearanceRadius = 0.6f;

        [Tooltip("Physics layers considered blocked (trees, obstacles, walls, water boundaries).")]
        [SerializeField] private LayerMask _blockedLayers;

        [Tooltip("Optional walkable zone colliders (e.g., Grass or Void). When assigned, spawn points must overlap at least one zone.")]
        [SerializeField] private Collider2D[] _walkableZones;

        [Tooltip("Maximum random sampling attempts per spawn tick before waiting for the next interval.")]
        [SerializeField, Min(1)] private int _maxSpawnAttempts = 12;

        [Header("Optional References (Auto-Resolved if Empty)")]
        [Tooltip("Player Transform used when Origin Type is AroundPlayer. Auto-found via Player tag if empty.")]
        [SerializeField] private Transform _playerTransform;

        [Tooltip("Shared PlayerAttribute used when Condition Type is SanityAtOrBelow.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Tooltip("DayCycleManager used for pause state and DayPhase checks. Auto-found if empty.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        private readonly List<GameObject> _activeMobs = new List<GameObject>();
        private float _spawnTimer;
        private bool _isSubscribed;
        private bool _isReadyToSpawn;

        public int ActiveMobCount => _activeMobs.Count;

        private void Awake()
        {
            ResolveMissingReferences();
        }

        private void Start()
        {
            ResolveMissingReferences();
            _spawnTimer = 0f;
            _isReadyToSpawn = false;
            StartCoroutine(InitializeSpawnerRoutine());
        }

        private IEnumerator InitializeSpawnerRoutine()
        {
            yield return new WaitForFixedUpdate();

            while (Time.timeScale <= 0f || (_dayCycleManager != null && _dayCycleManager.IsPaused))
            {
                yield return null;
            }

            Physics2D.SyncTransforms();
            _isReadyToSpawn = true;
        }

        private void OnValidate()
        {
            _maxActiveMobs = Mathf.Max(0, _maxActiveMobs);
            _spawnInterval = Mathf.Max(MinSpawnInterval, _spawnInterval);
            _sanityRatioThreshold = Mathf.Clamp01(_sanityRatioThreshold);
            _minSpawnRadius = Mathf.Max(0f, _minSpawnRadius);
            _maxSpawnRadius = Mathf.Max(_minSpawnRadius, _maxSpawnRadius);
            _spawnClearanceRadius = Mathf.Max(0f, _spawnClearanceRadius);
            _maxSpawnAttempts = Mathf.Max(1, _maxSpawnAttempts);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (!_isReadyToSpawn || Time.timeScale <= 0f || (_dayCycleManager != null && _dayCycleManager.IsPaused))
            {
                return;
            }

            CleanupNullEntries();

            if (!IsConditionMet())
            {
                if (_despawnWhenConditionInvalid && _activeMobs.Count > 0)
                {
                    DespawnAllMobs();
                }

                _spawnTimer = 0f;
                return;
            }

            if (_mobPrefab == null || _activeMobs.Count >= _maxActiveMobs)
            {
                return;
            }

            float delta = GetTickDeltaTime();
            if (delta <= 0f)
            {
                return;
            }

            _spawnTimer += delta;

            if (_spawnTimer >= _spawnInterval)
            {
                _spawnTimer = 0f;
                TrySpawnMob();
            }
        }

        public bool IsConditionMet()
        {
            switch (_conditionType)
            {
                case SpawnConditionType.Always:
                    return true;

                case SpawnConditionType.DayPhase:
                    if (_dayCycleManager == null)
                    {
                        return false;
                    }

                    return _dayCycleManager.CurrentPhase switch
                    {
                        TimeOfDay.Day => _allowDay,
                        TimeOfDay.Dusk => _allowDusk,
                        TimeOfDay.Night => _allowNight,
                        _ => false
                    };

                case SpawnConditionType.SanityAtOrBelow:
                    if (_playerAttribute == null || _playerAttribute.MaxSanity <= 0f)
                    {
                        return false;
                    }

                    float ratio = _playerAttribute.CurrentSanity / _playerAttribute.MaxSanity;
                    float threshold = _sanityRatioThreshold <= 0f ? ZeroSanityEpsilon : _sanityRatioThreshold;
                    return ratio <= threshold;

                default:
                    return false;
            }
        }

        public bool TryGetValidSpawnPosition(out Vector2 result)
        {
            result = Vector2.zero;

            if (!TryGetOriginPosition(out Vector2 origin))
            {
                return false;
            }

            bool requireWalkableZone = HasAnyWalkableZone();

            for (int attempt = 0; attempt < _maxSpawnAttempts; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(_minSpawnRadius, _maxSpawnRadius);
                Vector2 candidate = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;

                if (_spawnClearanceRadius > 0f &&
                    Physics2D.OverlapCircle(candidate, _spawnClearanceRadius, _blockedLayers) != null)
                {
                    continue;
                }

                if (requireWalkableZone && !IsInsideAnyWalkableZone(candidate))
                {
                    continue;
                }

                result = candidate;
                return true;
            }

            return false;
        }

        public void DespawnAllMobs()
        {
            for (int i = _activeMobs.Count - 1; i >= 0; i--)
            {
                if (_activeMobs[i] != null)
                {
                    Destroy(_activeMobs[i]);
                }
            }

            _activeMobs.Clear();
            _spawnTimer = 0f;
        }

        private void ResolveMissingReferences()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_playerTransform == null)
            {
                GameObject playerObject = GameObject.FindWithTag(PlayerTag);
                if (playerObject != null)
                {
                    _playerTransform = playerObject.transform;
                }
            }
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed || _dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnPhaseChanged += HandlePhaseChanged;
            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_dayCycleManager != null)
            {
                _dayCycleManager.OnPhaseChanged -= HandlePhaseChanged;
            }

            _isSubscribed = false;
        }

        private void HandlePhaseChanged(TimeOfDay newPhase)
        {
            if (_conditionType != SpawnConditionType.DayPhase)
            {
                return;
            }

            if (!IsConditionMet())
            {
                if (_despawnWhenConditionInvalid && _activeMobs.Count > 0)
                {
                    DespawnAllMobs();
                }

                _spawnTimer = 0f;
            }
        }

        private float GetTickDeltaTime()
        {
            if (_conditionType == SpawnConditionType.DayPhase && _dayCycleManager != null)
            {
                return Time.deltaTime * _dayCycleManager.TimeMultiplier;
            }

            return Time.deltaTime;
        }

        private void TrySpawnMob()
        {
            if (_mobPrefab == null || !TryGetValidSpawnPosition(out Vector2 validPos))
            {
                return;
            }

            Vector3 worldPos = new Vector3(validPos.x, validPos.y, 0f);
            GameObject spawned = Instantiate(_mobPrefab, worldPos, Quaternion.identity, _mobContainer);
            _activeMobs.Add(spawned);

            if (_conditionType == SpawnConditionType.SanityAtOrBelow)
            {
                SurvivalAudioManager.Instance?.PlayRandomMonsterGrowl();
            }
        }

        private bool TryGetOriginPosition(out Vector2 origin)
        {
            if (_originType == SpawnOriginType.AroundPlayer)
            {
                if (_playerTransform == null)
                {
                    origin = Vector2.zero;
                    return false;
                }

                origin = _playerTransform.position;
                return true;
            }

            origin = transform.position;
            return true;
        }

        private bool HasAnyWalkableZone()
        {
            if (_walkableZones == null)
            {
                return false;
            }

            for (int i = 0; i < _walkableZones.Length; i++)
            {
                if (_walkableZones[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsInsideAnyWalkableZone(Vector2 point)
        {
            for (int i = 0; i < _walkableZones.Length; i++)
            {
                Collider2D zone = _walkableZones[i];
                if (zone != null && zone.OverlapPoint(point))
                {
                    return true;
                }
            }

            return false;
        }

        private void CleanupNullEntries()
        {
            for (int i = _activeMobs.Count - 1; i >= 0; i--)
            {
                if (_activeMobs[i] == null)
                {
                    _activeMobs.RemoveAt(i);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = _originType == SpawnOriginType.AroundPlayer && _playerTransform != null
                ? _playerTransform.position
                : transform.position;

            if (_minSpawnRadius > 0f)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(center, _minSpawnRadius);
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, _maxSpawnRadius);
        }
    }
}
