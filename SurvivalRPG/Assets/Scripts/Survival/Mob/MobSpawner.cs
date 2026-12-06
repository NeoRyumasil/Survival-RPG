using System;
using System.Collections;
using System.Collections.Generic;
using Game.Survival.Cycle;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Survival.Mob
{
    [Serializable]
    public struct MobSpawnEntry
    {
        [Tooltip("Optional label for easier identification in the Inspector.")]
        public string Label;

        [Tooltip("Mob prefab to spawn.")]
        public GameObject MobPrefab;

        [Tooltip("Base spawn weight before applying phase multipliers.")]
        [Min(0f)] public float BaseWeight;

        [Tooltip("Spawn weight multiplier during Day (0 disables spawning).")]
        [Min(0f)] public float DayMultiplier;

        [Tooltip("Spawn weight multiplier during Dusk (0 disables spawning).")]
        [Min(0f)] public float DuskMultiplier;

        [Tooltip("Spawn weight multiplier during Night (0 disables spawning, e.g. for Bees).")]
        [Min(0f)] public float NightMultiplier;

        [Tooltip("Automatically despawns active instances of this mob when entering a phase where its effective weight is 0.")]
        public bool DespawnWhenRateIsZero;

        public static MobSpawnEntry CreateDefault()
        {
            return new MobSpawnEntry
            {
                Label = string.Empty,
                MobPrefab = null,
                BaseWeight = 1f,
                DayMultiplier = 1f,
                DuskMultiplier = 1.5f,
                NightMultiplier = 2.5f,
                DespawnWhenRateIsZero = true
            };
        }

        public float GetEffectiveWeight(TimeOfDay phase)
        {
            if (MobPrefab == null || BaseWeight <= 0f)
            {
                return 0f;
            }

            float phaseMultiplier = phase switch
            {
                TimeOfDay.Day => DayMultiplier,
                TimeOfDay.Dusk => DuskMultiplier,
                TimeOfDay.Night => NightMultiplier,
                _ => 0f
            };

            return phaseMultiplier <= 0f ? 0f : BaseWeight * phaseMultiplier;
        }
    }

    public class MobSpawner : MonoBehaviour
    {
        private struct ActiveMobRecord
        {
            public GameObject Instance;
            public MobSpawnEntry Entry;

            public ActiveMobRecord(GameObject instance, MobSpawnEntry entry)
            {
                Instance = instance;
                Entry = entry;
            }
        }

        private const float MinSpawnInterval = 0.1f;
        private const float DayRateMultiplier = 1f;
        private const float DuskRateMultiplier = 1.5f;
        private const float NightRateMultiplier = 2.5f;
        private const float SpawnPointGizmoRadius = 0.25f;

        [Header("References")]
        [Tooltip("DayCycleManager providing current TimeOfDay phase, TimeMultiplier, and pause state.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Predefined world positions where mobs can spawn.")]
        [SerializeField] private Transform[] _spawnPoints;

        [Header("Spawn Settings")]
        [Tooltip("Weighted list of mob prefabs eligible to spawn across day/dusk/night phases.")]
        [SerializeField] private List<MobSpawnEntry> _mobEntries = new List<MobSpawnEntry>();

        [Tooltip("Base interval in seconds between spawn attempts at 1x rate.")]
        [SerializeField, Min(MinSpawnInterval)] private float _baseSpawnInterval = 8f;

        [Tooltip("Maximum number of spawned mobs allowed to be active simultaneously.")]
        [SerializeField, Min(1)] private int _maxActiveMobs = 8;

        [Tooltip("Immediately spawns 1 mob on Start for easier testing.")]
        [SerializeField] private bool _spawnOnStart = true;

        [Tooltip("Automatically despawns all active mobs and resets spawner state when a new day begins.")]
        [SerializeField] private bool _despawnAllOnNewDay = true;

        private readonly List<ActiveMobRecord> _activeMobs = new List<ActiveMobRecord>();
        private readonly List<Transform> _spawnPointBag = new List<Transform>();
        private float _spawnTimer = 0f;
        private bool _isReadyToSpawn;

        private void Reset()
        {
            if (_mobEntries == null || _mobEntries.Count == 0)
            {
                _mobEntries = new List<MobSpawnEntry> { MobSpawnEntry.CreateDefault() };
            }
        }

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }
        }

        private void OnEnable()
        {
            if (_dayCycleManager != null)
            {
                _dayCycleManager.OnPhaseChanged += HandlePhaseChanged;
                _dayCycleManager.OnDayChanged += HandleDayChanged;
            }
        }

        private void OnDisable()
        {
            if (_dayCycleManager != null)
            {
                _dayCycleManager.OnPhaseChanged -= HandlePhaseChanged;
                _dayCycleManager.OnDayChanged -= HandleDayChanged;
            }
        }

        private void OnValidate()
        {
            _baseSpawnInterval = Mathf.Max(MinSpawnInterval, _baseSpawnInterval);
            _maxActiveMobs = Mathf.Max(1, _maxActiveMobs);
        }

        private void Start()
        {
            _spawnTimer = 0f;
            _isReadyToSpawn = false;
            StartCoroutine(InitialSpawnRoutine());
        }

        private IEnumerator InitialSpawnRoutine()
        {
            yield return new WaitForFixedUpdate();

            while (Time.timeScale <= 0f || (_dayCycleManager != null && _dayCycleManager.IsPaused))
            {
                yield return null;
            }

            Physics2D.SyncTransforms();
            _isReadyToSpawn = true;

            if (_spawnOnStart && _dayCycleManager != null && !_dayCycleManager.IsPaused && Time.timeScale > 0f)
            {
                TrySpawnMob(_dayCycleManager.CurrentPhase);
            }
        }

        private void Update()
        {
            if (!_isReadyToSpawn || Time.timeScale <= 0f || _dayCycleManager == null || _dayCycleManager.IsPaused || !HasValidConfiguration())
            {
                return;
            }

            CleanupActiveMobs();
            if (_activeMobs.Count >= _maxActiveMobs)
            {
                return;
            }

            TimeOfDay currentPhase = _dayCycleManager.CurrentPhase;
            float phaseRateMultiplier = GetPhaseRateMultiplier(currentPhase);
            float scaledDelta = Time.deltaTime * _dayCycleManager.TimeMultiplier * phaseRateMultiplier;

            if (scaledDelta <= 0f)
            {
                return;
            }

            _spawnTimer += scaledDelta;

            if (_spawnTimer >= _baseSpawnInterval)
            {
                _spawnTimer = 0f;
                TrySpawnMob(currentPhase);
            }
        }

        private bool HasValidConfiguration()
        {
            return _spawnPoints != null
                && _spawnPoints.Length > 0
                && _mobEntries != null
                && _mobEntries.Count > 0;
        }

        private void CleanupActiveMobs()
        {
            for (int i = _activeMobs.Count - 1; i >= 0; i--)
            {
                if (_activeMobs[i].Instance == null)
                {
                    _activeMobs.RemoveAt(i);
                }
            }
        }

        public void DespawnAllMobs()
        {
            for (int i = 0; i < _activeMobs.Count; i++)
            {
                if (_activeMobs[i].Instance != null)
                {
                    Destroy(_activeMobs[i].Instance);
                }
            }

            _activeMobs.Clear();
            _spawnTimer = 0f;
            _spawnPointBag.Clear();
        }

        private void HandleDayChanged(int newDay)
        {
            if (!_despawnAllOnNewDay)
            {
                return;
            }

            DespawnAllMobs();

            if (_spawnOnStart && _dayCycleManager != null && !_dayCycleManager.IsPaused)
            {
                TrySpawnMob(_dayCycleManager.CurrentPhase);
            }
        }

        private void HandlePhaseChanged(TimeOfDay newPhase)
        {
            for (int i = _activeMobs.Count - 1; i >= 0; i--)
            {
                ActiveMobRecord record = _activeMobs[i];

                if (record.Instance == null)
                {
                    _activeMobs.RemoveAt(i);
                    continue;
                }

                if (record.Entry.DespawnWhenRateIsZero && record.Entry.GetEffectiveWeight(newPhase) <= 0f)
                {
                    Destroy(record.Instance);
                    _activeMobs.RemoveAt(i);
                }
            }
        }

        private void TrySpawnMob(TimeOfDay currentPhase)
        {
            if (!HasValidConfiguration())
            {
                return;
            }

            CleanupActiveMobs();
            if (_activeMobs.Count >= _maxActiveMobs)
            {
                return;
            }

            if (!TrySelectWeightedEntry(currentPhase, out MobSpawnEntry selectedEntry))
            {
                return;
            }

            Transform spawnPoint = GetNextSpawnPoint();
            if (spawnPoint == null)
            {
                return;
            }

            GameObject spawnedMob = Instantiate(selectedEntry.MobPrefab, spawnPoint.position, Quaternion.identity);
            _activeMobs.Add(new ActiveMobRecord(spawnedMob, selectedEntry));
        }

        private bool TrySelectWeightedEntry(TimeOfDay phase, out MobSpawnEntry selectedEntry)
        {
            selectedEntry = default;
            float totalWeight = 0f;

            for (int i = 0; i < _mobEntries.Count; i++)
            {
                totalWeight += _mobEntries[i].GetEffectiveWeight(phase);
            }

            if (totalWeight <= 0f)
            {
                return false;
            }

            float roll = Random.Range(0f, totalWeight);
            float cumulative = 0f;
            int lastValidIndex = -1;

            for (int i = 0; i < _mobEntries.Count; i++)
            {
                float weight = _mobEntries[i].GetEffectiveWeight(phase);
                if (weight <= 0f)
                {
                    continue;
                }

                lastValidIndex = i;
                cumulative += weight;

                if (roll <= cumulative)
                {
                    selectedEntry = _mobEntries[i];
                    return true;
                }
            }

            if (lastValidIndex >= 0)
            {
                selectedEntry = _mobEntries[lastValidIndex];
                return true;
            }

            return false;
        }

        private Transform GetNextSpawnPoint()
        {
            if (_spawnPoints == null || _spawnPoints.Length == 0)
            {
                return null;
            }

            while (_spawnPointBag.Count > 0)
            {
                int lastIndex = _spawnPointBag.Count - 1;
                Transform candidate = _spawnPointBag[lastIndex];
                _spawnPointBag.RemoveAt(lastIndex);

                if (candidate != null)
                {
                    return candidate;
                }
            }

            RefillAndShuffleSpawnPointBag();

            if (_spawnPointBag.Count == 0)
            {
                return null;
            }

            int index = _spawnPointBag.Count - 1;
            Transform nextPoint = _spawnPointBag[index];
            _spawnPointBag.RemoveAt(index);
            return nextPoint;
        }

        private void RefillAndShuffleSpawnPointBag()
        {
            _spawnPointBag.Clear();

            for (int i = 0; i < _spawnPoints.Length; i++)
            {
                if (_spawnPoints[i] != null)
                {
                    _spawnPointBag.Add(_spawnPoints[i]);
                }
            }

            for (int i = _spawnPointBag.Count - 1; i > 0; i--)
            {
                int swapIndex = Random.Range(0, i + 1);
                Transform temp = _spawnPointBag[i];
                _spawnPointBag[i] = _spawnPointBag[swapIndex];
                _spawnPointBag[swapIndex] = temp;
            }
        }

        private static float GetPhaseRateMultiplier(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Day => DayRateMultiplier,
                TimeOfDay.Dusk => DuskRateMultiplier,
                TimeOfDay.Night => NightRateMultiplier,
                _ => DayRateMultiplier
            };
        }

        private void OnDrawGizmos()
        {
            if (_spawnPoints == null)
            {
                return;
            }

            Gizmos.color = Color.green;
            for (int i = 0; i < _spawnPoints.Length; i++)
            {
                if (_spawnPoints[i] != null)
                {
                    Gizmos.DrawSphere(_spawnPoints[i].position, SpawnPointGizmoRadius);
                }
            }
        }
    }
}
