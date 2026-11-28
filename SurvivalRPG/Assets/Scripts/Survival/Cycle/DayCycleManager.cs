using System;
using UnityEngine;

namespace Game.Survival.Cycle
{
    public class DayCycleManager : MonoBehaviour
    {
        private const float MinPhaseDuration = 1f;

        [Header("Phase Durations (Seconds)")]
        [Tooltip("Duration of the Day phase in real-time seconds (default: 240s = 4 minutes).")]
        [SerializeField, Min(MinPhaseDuration)] private float _dayDuration = 240f;

        [Tooltip("Duration of the Dusk phase in real-time seconds (default: 120s = 2 minutes).")]
        [SerializeField, Min(MinPhaseDuration)] private float _duskDuration = 120f;

        [Tooltip("Duration of the Night phase in real-time seconds (default: 120s = 2 minutes).")]
        [SerializeField, Min(MinPhaseDuration)] private float _nightDuration = 120f;

        [Header("Debug")]
        [Tooltip("Multiplier applied to cycle time progression for faster testing (default: 1x).")]
        [SerializeField, Min(0f)] private float _timeMultiplier = 1f;

        private float _elapsedDayTime;
        public event Action<TimeOfDay> OnPhaseChanged;
        public event Action<int> OnDayChanged;
        public TimeOfDay CurrentPhase { get; private set; } = TimeOfDay.Day;

        public int CurrentDay { get; private set; } = 1;
        public bool IsPaused { get; private set; }
        public float DayDuration => _dayDuration;
        public float DuskDuration => _duskDuration;
        public float NightDuration => _nightDuration;
        public float TotalDayDuration => _dayDuration + _duskDuration + _nightDuration;

        public float NormalizedDayProgress
        {
            get
            {
                float totalDuration = TotalDayDuration;
                return totalDuration > 0f ? Mathf.Clamp01(_elapsedDayTime / totalDuration) : 0f;
            }
        }

        public float TimeMultiplier
        {
            get => _timeMultiplier;
            set => _timeMultiplier = Mathf.Max(0f, value);
        }

        private void Awake()
        {
            ClampInspectorValues();
            CurrentDay = 1;
            CurrentPhase = TimeOfDay.Day;
            _elapsedDayTime = 0f;
            IsPaused = false;
        }

        private void OnValidate()
        {
            ClampInspectorValues();
        }

        private void Update()
        {
            if (IsPaused || _timeMultiplier <= 0f)
            {
                return;
            }

            AdvanceTime(Time.deltaTime * _timeMultiplier);
        }

        public void Pause()
        {
            IsPaused = true;
        }

        public void Resume()
        {
            IsPaused = false;
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
        }
        [ContextMenu("Skip to Next Phase")]
        public void SkipToNextPhase()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[DayCycleManager] 'Skip to Next Phase' can only be used in Play Mode.", this);
                return;
            }

            AdvanceToNextPhase();
        }

        private void AdvanceTime(float deltaSeconds)
        {
            if (deltaSeconds <= 0f || TotalDayDuration <= 0f)
            {
                return;
            }

            float remainingDelta = deltaSeconds;

            while (remainingDelta > 0f && !IsPaused)
            {
                float timeToPhaseEnd = Mathf.Max(0f, GetCurrentPhaseEndTime() - _elapsedDayTime);

                if (remainingDelta < timeToPhaseEnd)
                {
                    _elapsedDayTime += remainingDelta;
                    remainingDelta = 0f;
                }
                else
                {
                    remainingDelta -= timeToPhaseEnd;
                    AdvanceToNextPhase();
                }
            }
        }

        private void AdvanceToNextPhase()
        {
            switch (CurrentPhase)
            {
                case TimeOfDay.Day:
                    CurrentPhase = TimeOfDay.Dusk;
                    _elapsedDayTime = _dayDuration;
                    OnPhaseChanged?.Invoke(CurrentPhase);
                    break;

                case TimeOfDay.Dusk:
                    CurrentPhase = TimeOfDay.Night;
                    _elapsedDayTime = _dayDuration + _duskDuration;
                    OnPhaseChanged?.Invoke(CurrentPhase);
                    break;

                case TimeOfDay.Night:
                    CurrentPhase = TimeOfDay.Day;
                    _elapsedDayTime = 0f;
                    CurrentDay++;

                    OnDayChanged?.Invoke(CurrentDay);
                    OnPhaseChanged?.Invoke(CurrentPhase);
                    break;
            }
        }

        private float GetCurrentPhaseEndTime()
        {
            return CurrentPhase switch
            {
                TimeOfDay.Day => _dayDuration,
                TimeOfDay.Dusk => _dayDuration + _duskDuration,
                TimeOfDay.Night => TotalDayDuration,
                _ => TotalDayDuration
            };
        }

        private void ClampInspectorValues()
        {
            _dayDuration = Mathf.Max(MinPhaseDuration, _dayDuration);
            _duskDuration = Mathf.Max(MinPhaseDuration, _duskDuration);
            _nightDuration = Mathf.Max(MinPhaseDuration, _nightDuration);
            _timeMultiplier = Mathf.Max(0f, _timeMultiplier);
        }
    }
}
