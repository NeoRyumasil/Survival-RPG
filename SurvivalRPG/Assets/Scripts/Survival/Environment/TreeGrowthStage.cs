using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Environment
{
    public class TreeGrowthStage : MonoBehaviour
    {
        private const int StageCount = 3;

        private static DayCycleManager _cachedSceneDayCycleManager;

        [Header("References")]
        [Tooltip("SpriteRenderer displaying the tree's current growth stage. Auto-assigned in Awake if empty.")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Header("Growth Sprites")]
        [Tooltip("Sprite used for Stage 0 (Small).")]
        [SerializeField] private Sprite _smallSprite;

        [Tooltip("Sprite used for Stage 1 (Medium).")]
        [SerializeField] private Sprite _mediumSprite;

        [Tooltip("Sprite used for Stage 2 (Big).")]
        [SerializeField] private Sprite _bigSprite;

        [Header("Growth Cycle")]
        [Tooltip("Number of in-game days per growth stage before advancing to the next stage.")]
        [SerializeField, Min(1)] private int _daysPerStage = 3;

        private DayCycleManager _dayCycleManager;
        private bool _isSubscribed;

        private void Reset()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        private void Awake()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }

            ResolveDayCycleManager();
        }

        private void OnValidate()
        {
            _daysPerStage = Mathf.Max(1, _daysPerStage);
        }

        private void OnEnable()
        {
            ResolveDayCycleManager();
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
            int currentDay = _dayCycleManager != null ? _dayCycleManager.CurrentDay : 1;
            ApplyGrowthStage(currentDay);
        }

        public void ApplyGrowthStage(int currentDay)
        {
            if (_spriteRenderer == null)
            {
                return;
            }

            int stageIndex = (Mathf.Max(0, currentDay - 1) / Mathf.Max(1, _daysPerStage)) % StageCount;
            Sprite targetSprite = GetSpriteForStage(stageIndex);

            if (targetSprite != null)
            {
                _spriteRenderer.sprite = targetSprite;
            }
        }

        private void ResolveDayCycleManager()
        {
            if (_dayCycleManager != null)
            {
                return;
            }

            if (_cachedSceneDayCycleManager == null)
            {
                _cachedSceneDayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            _dayCycleManager = _cachedSceneDayCycleManager;
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed || _dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnDayChanged += HandleDayChanged;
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
                _dayCycleManager.OnDayChanged -= HandleDayChanged;
            }

            _isSubscribed = false;
        }

        private void HandleDayChanged(int newDay)
        {
            ApplyGrowthStage(newDay);
        }

        private Sprite GetSpriteForStage(int stageIndex)
        {
            return stageIndex switch
            {
                0 => _smallSprite,
                1 => _mediumSprite,
                2 => _bigSprite,
                _ => null
            };
        }
    }
}
