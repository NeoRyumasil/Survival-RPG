using Game.Data.Shared.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Survival.Player.UI
{
    public class PlayerStatsUI : MonoBehaviour
    {
        [Header("Data")]
        [Tooltip("Shared PlayerAttribute ScriptableObject to observe for HP and Sanity updates.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Header("Health Bar")]
        [Tooltip("UI Image (Filled) displaying normalized HP.")]
        [SerializeField] private Image _hpFillImage;

        [Tooltip("Optional TextMeshPro label displaying current/max HP.")]
        [SerializeField] private TMP_Text _hpText;

        [Header("Sanity Bar")]
        [Tooltip("UI Image (Filled) displaying normalized Sanity.")]
        [SerializeField] private Image _sanityFillImage;

        [Tooltip("Optional TextMeshPro label displaying current/max Sanity.")]
        [SerializeField] private TMP_Text _sanityText;

        private void OnEnable()
        {
            if (_playerAttribute == null)
            {
                return;
            }

            _playerAttribute.OnHPChanged += HandleHPChanged;
            _playerAttribute.OnSanityChanged += HandleSanityChanged;
        }

        private void OnDisable()
        {
            if (_playerAttribute == null)
            {
                return;
            }

            _playerAttribute.OnHPChanged -= HandleHPChanged;
            _playerAttribute.OnSanityChanged -= HandleSanityChanged;
        }

        private void Start()
        {
            RefreshDisplay();
        }

        public void RefreshDisplay()
        {
            if (_playerAttribute == null)
            {
                return;
            }

            HandleHPChanged(_playerAttribute.CurrentHP, _playerAttribute.MaxHP);
            HandleSanityChanged(_playerAttribute.CurrentSanity, _playerAttribute.MaxSanity);
        }

        private void HandleHPChanged(float current, float max)
        {
            if (_hpFillImage != null)
            {
                _hpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }

            if (_hpText != null)
            {
                _hpText.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }

        private void HandleSanityChanged(float current, float max)
        {
            if (_sanityFillImage != null)
            {
                _sanityFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }

            if (_sanityText != null)
            {
                _sanityText.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }
    }
}
