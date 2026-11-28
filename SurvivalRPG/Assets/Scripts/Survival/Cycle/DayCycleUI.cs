using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Survival.Cycle
{
    public class DayCycleUI : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Reference to the DayCycleManager driving the day/dusk/night cycle.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("UI Image (Filled) displaying normalized day progress.")]
        [SerializeField] private Image _fillImage;

        [Tooltip("TextMeshPro label displaying the current day and phase.")]
        [SerializeField] private TMP_Text _phaseText;

        [Header("Phase Colors")]
        [Tooltip("Fill bar color during the Day phase.")]
        [SerializeField] private Color _dayColor = new Color(1f, 0.85f, 0.2f, 1f);

        [Tooltip("Fill bar color during the Dusk phase.")]
        [SerializeField] private Color _duskColor = new Color(0.95f, 0.45f, 0.15f, 1f);

        [Tooltip("Fill bar color during the Night phase.")]
        [SerializeField] private Color _nightColor = new Color(0.12f, 0.18f, 0.42f, 1f);

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }
        }

        private void OnEnable()
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnPhaseChanged += HandlePhaseChanged;
            _dayCycleManager.OnDayChanged += HandleDayChanged;
        }

        private void OnDisable()
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnPhaseChanged -= HandlePhaseChanged;
            _dayCycleManager.OnDayChanged -= HandleDayChanged;
        }

        private void Start()
        {
            RefreshDisplay();
        }

        private void Update()
        {
            UpdateFillAmount();
        }

        public void RefreshDisplay()
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            UpdateFillAmount();
            UpdatePhaseColor(_dayCycleManager.CurrentPhase);
            UpdatePhaseText(_dayCycleManager.CurrentDay, _dayCycleManager.CurrentPhase);
        }

        private void HandlePhaseChanged(TimeOfDay newPhase)
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            UpdatePhaseColor(newPhase);
            UpdatePhaseText(_dayCycleManager.CurrentDay, newPhase);
        }

        private void HandleDayChanged(int newDay)
        {
            if (_dayCycleManager == null)
            {
                return;
            }

            UpdatePhaseText(newDay, _dayCycleManager.CurrentPhase);
        }

        private void UpdateFillAmount()
        {
            if (_dayCycleManager == null || _fillImage == null)
            {
                return;
            }

            _fillImage.fillAmount = _dayCycleManager.NormalizedDayProgress;
        }

        private void UpdatePhaseColor(TimeOfDay phase)
        {
            if (_fillImage == null)
            {
                return;
            }

            _fillImage.color = GetPhaseColor(phase);
        }

        private void UpdatePhaseText(int day, TimeOfDay phase)
        {
            if (_phaseText == null)
            {
                return;
            }

            _phaseText.text = $"Day {day} - {phase}";
        }

        private Color GetPhaseColor(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Day => _dayColor,
                TimeOfDay.Dusk => _duskColor,
                TimeOfDay.Night => _nightColor,
                _ => _dayColor
            };
        }
    }
}
