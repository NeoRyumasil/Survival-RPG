using Game.Data.Shared.Player;
using Game.Survival.Audio;
using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Player
{
    public class PlayerSanityController : MonoBehaviour
    {
        private static bool s_sessionInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_sessionInitialized = false;
        }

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
        [Tooltip("Resets PlayerAttribute HP and Sanity to Max once on initial session start.")]
        [SerializeField] private bool _resetAttributesOnStart = true;

        [Header("Low Sanity Audio")]
        [Tooltip("Normalized Sanity ratio threshold (0-1) that triggers a low-sanity SFX stinger.")]
        [SerializeField, Range(0f, 1f)] private float _lowSanityAudioThreshold = 0.2f;

        [Tooltip("Minimum cooldown in seconds between low-sanity SFX triggers to prevent spam.")]
        [SerializeField, Min(1f)] private float _lowSanitySfxCooldown = 15f;

        private float _drainTimer = 0f;
        private bool _wasInLowSanity;
        private float _nextLowSanitySfxTime;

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
            _lowSanityAudioThreshold = Mathf.Clamp01(_lowSanityAudioThreshold);
            _lowSanitySfxCooldown = Mathf.Max(1f, _lowSanitySfxCooldown);
        }

        private void OnEnable()
        {
            if (_playerAttribute != null)
            {
                _playerAttribute.OnSanityChanged += HandleSanityChanged;
            }
        }

        private void OnDisable()
        {
            if (_playerAttribute != null)
            {
                _playerAttribute.OnSanityChanged -= HandleSanityChanged;
            }
        }

        private void Start()
        {
            _drainTimer = 0f;

            if (_resetAttributesOnStart && _playerAttribute != null && !s_sessionInitialized)
            {
                s_sessionInitialized = true;
                _playerAttribute.ResetAttributes();
            }

            SyncInitialLowSanityState();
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

        private void SyncInitialLowSanityState()
        {
            if (_playerAttribute == null || _playerAttribute.MaxSanity <= 0f)
            {
                _wasInLowSanity = false;
                return;
            }

            float ratio = _playerAttribute.CurrentSanity / _playerAttribute.MaxSanity;
            _wasInLowSanity = ratio <= _lowSanityAudioThreshold;
        }

        private void HandleSanityChanged(float current, float max)
        {
            float ratio = max > 0f ? current / max : 0f;
            bool isLowSanity = ratio <= _lowSanityAudioThreshold;

            if (isLowSanity && !_wasInLowSanity && Time.unscaledTime >= _nextLowSanitySfxTime)
            {
                SurvivalAudioManager.Instance?.PlayRandomLowSanitySfx();
                _nextLowSanitySfxTime = Time.unscaledTime + _lowSanitySfxCooldown;
            }

            _wasInLowSanity = isLowSanity;
        }
    }
}