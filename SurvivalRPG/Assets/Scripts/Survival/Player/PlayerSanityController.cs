using Game.Data.Shared.Player;
using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Player
{
    public class PlayerSanityController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Shared PlayerAttribute ScriptableObject holding runtime HP and Sanity.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Tooltip("DayCycleManager providing current TimeOfDay phase and pause state.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Header("Sanity Drain (Per Minute)")]
        [Tooltip("Sanity points drained per real-time minute during Dusk (default: 5/min).")]
        [SerializeField, Min(0f)] private float _duskDrainPerMinute = 5f;

        [Tooltip("Sanity points drained per real-time minute during Night (default: 7/min).")]
        [SerializeField, Min(0f)] private float _nightDrainPerMinute = 7f;

        [Header("Initialization")]
        [Tooltip("Resets PlayerAttribute HP and Sanity to Max on Start (useful for TestScene runs).")]
        [SerializeField] private bool _resetAttributesOnStart = true;

        private float _drainTimer = 0f;

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }
        }

        private void OnValidate()
        {
            _duskDrainPerMinute = Mathf.Max(0f, _duskDrainPerMinute);
            _nightDrainPerMinute = Mathf.Max(0f, _nightDrainPerMinute);
        }

        private void Start()
        {
            _drainTimer = 0f;

            if (_resetAttributesOnStart && _playerAttribute != null)
            {
                _playerAttribute.ResetAttributes();
            }
        }

        private void Update()
        {
            if (_playerAttribute == null || _dayCycleManager == null || _dayCycleManager.IsPaused)
            {
                return;
            }

            TimeOfDay currentPhase = _dayCycleManager.CurrentPhase;
            if (currentPhase == TimeOfDay.Day)
            {
                _drainTimer = 0f;
                return;
            }

            if (_playerAttribute.CurrentSanity <= 0f)
            {
                _drainTimer = 0f;
                return;
            }

            float scaledDeltaTime = Time.deltaTime * _dayCycleManager.TimeMultiplier;
            if (scaledDeltaTime <= 0f)
            {
                return;
            }

            _drainTimer += scaledDeltaTime;

            float drainPerMinute = GetDrainRatePerMinute(currentPhase);
            while (_drainTimer >= 1f)
            {
                _drainTimer -= 1f;

                if (drainPerMinute > 0f && _playerAttribute.CurrentSanity > 0f)
                {
                    _playerAttribute.ModifySanity(-(drainPerMinute / 60f));
                }
            }
        }

        private float GetDrainRatePerMinute(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Dusk => _duskDrainPerMinute,
                TimeOfDay.Night => _nightDrainPerMinute,
                _ => 0f
            };
        }
    }
}
