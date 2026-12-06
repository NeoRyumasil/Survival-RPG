using Game.Survival.Cycle;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Survival.Visuals
{
    public class DayNightLightingController : MonoBehaviour
    {
        private const float DayWarmStartProgress = 0.75f;
        private const float DuskDarkenStartProgress = 0.5f;
        private const float NightDawnStartProgress = 0.8f;
        private const float DuskPlayerLightRatio = 0.5f;
        private const float DuskStartPlayerLightRatio = 0.35f;
        private const float DuskMidPlayerLightRatio = 0.65f;

        [Header("References")]
        [Tooltip("DayCycleManager providing TimeOfDay phase and normalized day progress. Auto-found if empty.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Global Light 2D controlling overall ambient color and brightness. Auto-found if empty.")]
        [SerializeField] private Light2D _globalLight;

        [Tooltip("Optional Point Light 2D around the player that illuminates softly from Dusk through Night.")]
        [SerializeField] private Light2D _playerNightLight;

        [Header("Day Phase")]
        [SerializeField] private Color _dayColor = Color.white;
        [SerializeField, Min(0f)] private float _dayIntensity = 1.0f;

        [Header("Dusk / Afternoon (Warm)")]
        [SerializeField] private Color _duskColor = new Color(1f, 0.65f, 0.38f, 1f);
        [SerializeField, Min(0f)] private float _duskIntensity = 0.85f;

        [Header("Night (Dark)")]
        [SerializeField] private Color _nightColor = new Color(0.24f, 0.31f, 0.52f, 1f);
        [SerializeField, Min(0f)] private float _nightIntensity = 0.45f;

        [Header("Transition & Player Light")]
        [Tooltip("Smoothing speed for Color.Lerp and Mathf.Lerp transitions.")]
        [SerializeField, Min(0f)] private float _transitionSpeed = 2.0f;

        [Tooltip("Maximum intensity of the optional Player Night Light during Night (0 during Day).")]
        [SerializeField, Min(0f)] private float _playerLightMaxIntensity = 0.7f;

        [Tooltip("When enabled, smoothly blends lighting continuously along Day -> Dusk -> Night -> Dawn progress.")]
        [SerializeField] private bool _useContinuousTimeBlend = true;

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_globalLight == null)
            {
                _globalLight = FindGlobalLight2D();
            }
        }

        private void OnValidate()
        {
            _dayIntensity = Mathf.Max(0f, _dayIntensity);
            _duskIntensity = Mathf.Max(0f, _duskIntensity);
            _nightIntensity = Mathf.Max(0f, _nightIntensity);
            _transitionSpeed = Mathf.Max(0f, _transitionSpeed);
            _playerLightMaxIntensity = Mathf.Max(0f, _playerLightMaxIntensity);
        }

        private void Start()
        {
            ApplyLightingImmediate();
        }

        private void Update()
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            EvaluateTargetLighting(out Color targetColor, out float targetIntensity, out float targetPlayerLightIntensity);

            float lerpFactor = _transitionSpeed > 0f
                ? Mathf.Clamp01(Time.deltaTime * _transitionSpeed)
                : 1f;

            if (_globalLight != null)
            {
                _globalLight.color = Color.Lerp(_globalLight.color, targetColor, lerpFactor);
                _globalLight.intensity = Mathf.Lerp(_globalLight.intensity, targetIntensity, lerpFactor);
            }

            if (_playerNightLight != null)
            {
                _playerNightLight.intensity = Mathf.Lerp(_playerNightLight.intensity, targetPlayerLightIntensity, lerpFactor);
            }
        }


        public void ApplyLightingImmediate()
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            EvaluateTargetLighting(out Color targetColor, out float targetIntensity, out float targetPlayerLightIntensity);

            if (_globalLight != null)
            {
                _globalLight.color = targetColor;
                _globalLight.intensity = targetIntensity;
            }

            if (_playerNightLight != null)
            {
                _playerNightLight.intensity = targetPlayerLightIntensity;
            }
        }

        private void EvaluateTargetLighting(
            out Color targetColor,
            out float targetIntensity,
            out float targetPlayerLightIntensity)
        {
            if (_useContinuousTimeBlend && _dayCycleManager.TotalDayDuration > 0f)
            {
                EvaluateContinuousLighting(out targetColor, out targetIntensity, out targetPlayerLightIntensity);
                return;
            }

            EvaluateDiscretePhaseLighting(_dayCycleManager.CurrentPhase, out targetColor, out targetIntensity, out targetPlayerLightIntensity);
        }

        private void EvaluateContinuousLighting(
            out Color targetColor,
            out float targetIntensity,
            out float targetPlayerLightIntensity)
        {
            float elapsed = _dayCycleManager.NormalizedDayProgress * _dayCycleManager.TotalDayDuration;

            switch (_dayCycleManager.CurrentPhase)
            {
                case TimeOfDay.Day:
                {
                    float dayDuration = _dayCycleManager.DayDuration;
                    float progress = dayDuration > 0f ? Mathf.Clamp01(elapsed / dayDuration) : 0f;

                    if (progress <= DayWarmStartProgress)
                    {
                        targetColor = _dayColor;
                        targetIntensity = _dayIntensity;
                        targetPlayerLightIntensity = 0f;
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(DayWarmStartProgress, 1f, progress);
                        targetColor = Color.Lerp(_dayColor, _duskColor, t);
                        targetIntensity = Mathf.Lerp(_dayIntensity, _duskIntensity, t);
                        targetPlayerLightIntensity = Mathf.Lerp(0f, _playerLightMaxIntensity * DuskStartPlayerLightRatio, t);
                    }

                    break;
                }

                case TimeOfDay.Dusk:
                {
                    float duskDuration = _dayCycleManager.DuskDuration;
                    float progress = duskDuration > 0f
                        ? Mathf.Clamp01((elapsed - _dayCycleManager.DayDuration) / duskDuration)
                        : 0f;

                    if (progress <= DuskDarkenStartProgress)
                    {
                        float t = Mathf.InverseLerp(0f, DuskDarkenStartProgress, progress);
                        targetColor = _duskColor;
                        targetIntensity = _duskIntensity;
                        targetPlayerLightIntensity = Mathf.Lerp(
                            _playerLightMaxIntensity * DuskStartPlayerLightRatio,
                            _playerLightMaxIntensity * DuskMidPlayerLightRatio,
                            t);
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(DuskDarkenStartProgress, 1f, progress);
                        targetColor = Color.Lerp(_duskColor, _nightColor, t);
                        targetIntensity = Mathf.Lerp(_duskIntensity, _nightIntensity, t);
                        targetPlayerLightIntensity = Mathf.Lerp(
                            _playerLightMaxIntensity * DuskMidPlayerLightRatio,
                            _playerLightMaxIntensity,
                            t);
                    }

                    break;
                }

                case TimeOfDay.Night:
                {
                    float nightStart = _dayCycleManager.DayDuration + _dayCycleManager.DuskDuration;
                    float nightDuration = _dayCycleManager.NightDuration;
                    float progress = nightDuration > 0f
                        ? Mathf.Clamp01((elapsed - nightStart) / nightDuration)
                        : 0f;

                    if (progress <= NightDawnStartProgress)
                    {
                        targetColor = _nightColor;
                        targetIntensity = _nightIntensity;
                        targetPlayerLightIntensity = _playerLightMaxIntensity;
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(NightDawnStartProgress, 1f, progress);
                        targetColor = Color.Lerp(_nightColor, _dayColor, t);
                        targetIntensity = Mathf.Lerp(_nightIntensity, _dayIntensity, t);
                        targetPlayerLightIntensity = Mathf.Lerp(_playerLightMaxIntensity, 0f, t);
                    }

                    break;
                }

                default:
                    EvaluateDiscretePhaseLighting(
                        _dayCycleManager.CurrentPhase,
                        out targetColor,
                        out targetIntensity,
                        out targetPlayerLightIntensity);
                    break;
            }
        }

        private void EvaluateDiscretePhaseLighting(
            TimeOfDay phase,
            out Color targetColor,
            out float targetIntensity,
            out float targetPlayerLightIntensity)
        {
            switch (phase)
            {
                case TimeOfDay.Dusk:
                    targetColor = _duskColor;
                    targetIntensity = _duskIntensity;
                    targetPlayerLightIntensity = _playerLightMaxIntensity * DuskPlayerLightRatio;
                    break;

                case TimeOfDay.Night:
                    targetColor = _nightColor;
                    targetIntensity = _nightIntensity;
                    targetPlayerLightIntensity = _playerLightMaxIntensity;
                    break;

                default:
                    targetColor = _dayColor;
                    targetIntensity = _dayIntensity;
                    targetPlayerLightIntensity = 0f;
                    break;
            }
        }

        private static Light2D FindGlobalLight2D()
        {
            Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].lightType == Light2D.LightType.Global)
                {
                    return lights[i];
                }
            }

            return null;
        }
    }
}
