using Game.Data.Shared.Player;
using Game.Survival.Cycle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Survival.UI.HUD
{
    public class SurvivalHUDController : MonoBehaviour
    {
        private const float MinLerpSpeed = 0.1f;
        private const float VignetteSnapEpsilon = 0.001f;
        private const float MinLowSanitySeverity = 0.4f;
        private const float MinPulseFactor = 0.35f;

        [Header("Data & Managers")]
        [Tooltip("Shared PlayerAttribute ScriptableObject supplying HP and Sanity.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Tooltip("DayCycleManager driving day progression and phases. Resolved automatically if unassigned.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Header("Health & Sanity Badges")]
        [Tooltip("Vertical Filled Circle Image displaying Health ratio.")]
        [SerializeField] private Image _hpFillImage;

        [Tooltip("TextMeshPro label displaying rounded current Health (e.g., 100).")]
        [SerializeField] private TMP_Text _hpText;

        [Tooltip("Vertical Filled Circle Image displaying Sanity ratio.")]
        [SerializeField] private Image _sanityFillImage;

        [Tooltip("TextMeshPro label displaying rounded current Sanity (e.g., 100).")]
        [SerializeField] private TMP_Text _sanityText;

        [Tooltip("Interpolation speed for smoothly updating HP and Sanity fill bars.")]
        [SerializeField, Min(MinLerpSpeed)] private float _barLerpSpeed = 8f;

        [Header("Corner Day Cycle Clock")]
        [Tooltip("Needle RectTransform (UI Day Cycle Arrow) with pivot anchored at top-right corner.")]
        [SerializeField] private RectTransform _clockArrowRect;

        [Header("Clock Arrow Z Angles")]
        [Tooltip("Z rotation angle at the start of Day.")]
        [SerializeField] private float _dayStartAngle = -5f;

        [Tooltip("Z rotation angle at the boundary between Day and Dusk.")]
        [SerializeField] private float _duskStartAngle = -48f;

        [Tooltip("Z rotation angle at the boundary between Dusk and Night.")]
        [SerializeField] private float _nightStartAngle = -70f;

        [Tooltip("Z rotation angle at the end of Night.")]
        [SerializeField] private float _nightEndAngle = -86f;

        [Header("Low Sanity Vignette (Optional)")]
        [Tooltip("Optional fullscreen vignette Image that pulses when Sanity drops at or below the low threshold.")]
        [SerializeField] private Image _sanityVignetteImage;

        [Tooltip("Normalized Sanity ratio threshold (0-1) at or below which the vignette pulses.")]
        [SerializeField, Range(0f, 1f)] private float _lowSanityThreshold = 0.2f;

        [Tooltip("Maximum alpha intensity of the low-sanity vignette.")]
        [SerializeField, Range(0f, 1f)] private float _maxVignetteAlpha = 0.6f;

        [Tooltip("Pulse speed of the low-sanity vignette alpha oscillation.")]
        [SerializeField, Min(0f)] private float _pulseSpeed = 2.5f;

        private float _targetHpFill = 1f;
        private float _targetSanityFill = 1f;
        private float _currentSanityRatio = 1f;
        private bool _isSubscribed;

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }
        }

        private void OnValidate()
        {
            _barLerpSpeed = Mathf.Max(MinLerpSpeed, _barLerpSpeed);
            _lowSanityThreshold = Mathf.Clamp01(_lowSanityThreshold);
            _maxVignetteAlpha = Mathf.Clamp01(_maxVignetteAlpha);
            _pulseSpeed = Mathf.Max(0f, _pulseSpeed);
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

        private void Start()
        {
            RefreshAllImmediate();
        }

        private void Update()
        {
            UpdateBarFillSmooth();
            UpdateClockNeedle();
            UpdateSanityVignette();
        }

        public void RefreshAllImmediate()
        {
            if (_playerAttribute != null)
            {
                HandleHPChanged(_playerAttribute.CurrentHP, _playerAttribute.MaxHP);
                HandleSanityChanged(_playerAttribute.CurrentSanity, _playerAttribute.MaxSanity);

                if (_hpFillImage != null)
                {
                    _hpFillImage.fillAmount = _targetHpFill;
                }

                if (_sanityFillImage != null)
                {
                    _sanityFillImage.fillAmount = _targetSanityFill;
                }
            }

            if (_dayCycleManager != null)
            {
                UpdateClockNeedle();
            }

            if (_sanityVignetteImage != null && _currentSanityRatio > _lowSanityThreshold)
            {
                SetVignetteAlpha(0f);
            }
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_playerAttribute != null)
            {
                _playerAttribute.OnHPChanged += HandleHPChanged;
                _playerAttribute.OnSanityChanged += HandleSanityChanged;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_playerAttribute != null)
            {
                _playerAttribute.OnHPChanged -= HandleHPChanged;
                _playerAttribute.OnSanityChanged -= HandleSanityChanged;
            }

            _isSubscribed = false;
        }

        private void HandleHPChanged(float current, float max)
        {
            _targetHpFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            if (_hpText != null)
            {
                _hpText.text = Mathf.CeilToInt(current).ToString();
            }
        }

        private void HandleSanityChanged(float current, float max)
        {
            _targetSanityFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _currentSanityRatio = _targetSanityFill;

            if (_sanityText != null)
            {
                _sanityText.text = Mathf.CeilToInt(current).ToString();
            }
        }

        private void UpdateBarFillSmooth()
        {
            float lerpFactor = Mathf.Clamp01(Time.deltaTime * _barLerpSpeed);

            if (_hpFillImage != null)
            {
                _hpFillImage.fillAmount = Mathf.Lerp(_hpFillImage.fillAmount, _targetHpFill, lerpFactor);
            }

            if (_sanityFillImage != null)
            {
                _sanityFillImage.fillAmount = Mathf.Lerp(_sanityFillImage.fillAmount, _targetSanityFill, lerpFactor);
            }
        }

        private void UpdateClockNeedle()
        {
            if (_clockArrowRect == null || _dayCycleManager == null)
            {
                return;
            }

            float angleZ = CalculateClockAngleZ();
            _clockArrowRect.localRotation = Quaternion.Euler(0f, 0f, angleZ);
        }

        private float CalculateClockAngleZ()
        {
            float totalDuration = _dayCycleManager.TotalDayDuration;
            if (totalDuration <= 0f)
            {
                return Mathf.Lerp(_dayStartAngle, _nightEndAngle, _dayCycleManager.NormalizedDayProgress);
            }

            float elapsed = _dayCycleManager.NormalizedDayProgress * totalDuration;

            switch (_dayCycleManager.CurrentPhase)
            {
                case TimeOfDay.Day:
                {
                    float dayDuration = _dayCycleManager.DayDuration;
                    float phaseProgress = dayDuration > 0f ? Mathf.Clamp01(elapsed / dayDuration) : 0f;
                    return Mathf.Lerp(_dayStartAngle, _duskStartAngle, phaseProgress);
                }

                case TimeOfDay.Dusk:
                {
                    float duskDuration = _dayCycleManager.DuskDuration;
                    float phaseProgress = duskDuration > 0f
                        ? Mathf.Clamp01((elapsed - _dayCycleManager.DayDuration) / duskDuration)
                        : 0f;
                    return Mathf.Lerp(_duskStartAngle, _nightStartAngle, phaseProgress);
                }

                case TimeOfDay.Night:
                {
                    float nightStart = _dayCycleManager.DayDuration + _dayCycleManager.DuskDuration;
                    float nightDuration = _dayCycleManager.NightDuration;
                    float phaseProgress = nightDuration > 0f
                        ? Mathf.Clamp01((elapsed - nightStart) / nightDuration)
                        : 0f;
                    return Mathf.Lerp(_nightStartAngle, _nightEndAngle, phaseProgress);
                }

                default:
                    return Mathf.Lerp(_dayStartAngle, _nightEndAngle, _dayCycleManager.NormalizedDayProgress);
            }
        }

        private void UpdateSanityVignette()
        {
            if (_sanityVignetteImage == null)
            {
                return;
            }

            float currentAlpha = _sanityVignetteImage.color.a;
            float lerpFactor = Mathf.Clamp01(Time.deltaTime * _barLerpSpeed);

            if (_currentSanityRatio <= _lowSanityThreshold)
            {
                float severity = _lowSanityThreshold > 0f
                    ? Mathf.Lerp(MinLowSanitySeverity, 1f, 1f - (_currentSanityRatio / _lowSanityThreshold))
                    : 1f;

                float pulseWave = 0.5f + 0.5f * Mathf.Sin(Time.time * _pulseSpeed * Mathf.PI);
                float targetAlpha = _maxVignetteAlpha * severity * Mathf.Lerp(MinPulseFactor, 1f, pulseWave);
                SetVignetteAlpha(Mathf.Lerp(currentAlpha, targetAlpha, lerpFactor));
            }
            else if (currentAlpha > 0f)
            {
                float nextAlpha = Mathf.Lerp(currentAlpha, 0f, lerpFactor);
                SetVignetteAlpha(nextAlpha <= VignetteSnapEpsilon ? 0f : nextAlpha);
            }
        }

        private void SetVignetteAlpha(float alpha)
        {
            Color color = _sanityVignetteImage.color;
            color.a = Mathf.Clamp01(alpha);
            _sanityVignetteImage.color = color;
        }
    }
}
