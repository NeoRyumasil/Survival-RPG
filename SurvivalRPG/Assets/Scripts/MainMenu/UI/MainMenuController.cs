using Game.Data.Shared;
using Game.Data.Shared.Player;
using Game.Survival.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.MainMenu.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scene Settings")]
        [Tooltip("Name of the gameplay scene to load when Play is pressed.")]
        [SerializeField] private string _gameplaySceneName = "SurvivalScene";

        [Header("Menu Buttons")]
        [Tooltip("Button that starts a fresh game session.")]
        [SerializeField] private Button _playButton;

        [Tooltip("Optional button that toggles the Credits panel.")]
        [SerializeField] private Button _creditsButton;

        [Tooltip("Button that exits the application (or stops Play Mode in the Unity Editor).")]
        [SerializeField] private Button _exitButton;

        [Header("Panels")]
        [Tooltip("Optional Credits panel toggled by the Credits button.")]
        [SerializeField] private GameObject _creditsPanel;

        [Header("Persistent Data Reset (Optional)")]
        [Tooltip("Optional PlayerAttribute asset to reset (HP, Sanity, Level 1, 0 XP) on Play.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Tooltip("Optional BattleContext asset to clear on Play so stale battle outcomes are not replayed.")]
        [SerializeField] private BattleContext _battleContext;

        [Tooltip("Optional PlayerInventory asset to clear on Play when Reset Inventory On Play is enabled.")]
        [SerializeField] private PlayerInventory _playerInventory;

        [Tooltip("When enabled, clears PlayerInventory slots and equipped gear on Play.")]
        [SerializeField] private bool _resetInventoryOnPlay = false;

        private void Start()
        {
            Time.timeScale = 1f;

            if (_creditsPanel != null)
            {
                _creditsPanel.SetActive(false);
            }

            if (_playButton != null)
            {
                _playButton.onClick.AddListener(PlayGame);
            }

            if (_creditsButton != null)
            {
                _creditsButton.onClick.AddListener(ToggleCredits);
            }

            if (_exitButton != null)
            {
                _exitButton.onClick.AddListener(ExitGame);
            }
        }

        private void OnDestroy()
        {
            if (_playButton != null)
            {
                _playButton.onClick.RemoveListener(PlayGame);
            }

            if (_creditsButton != null)
            {
                _creditsButton.onClick.RemoveListener(ToggleCredits);
            }

            if (_exitButton != null)
            {
                _exitButton.onClick.RemoveListener(ExitGame);
            }
        }

        public void PlayGame()
        {
            Time.timeScale = 1f;

            StoryProgressManager.ResetProgress();
            _playerAttribute?.ResetProgress();
            _battleContext?.ClearContext();

            if (_resetInventoryOnPlay && _playerInventory != null)
            {
                _playerInventory.ClearInventory();
                _playerAttribute?.UpdateEquipmentStats(null, null);
            }

            if (string.IsNullOrWhiteSpace(_gameplaySceneName))
            {
                Debug.LogWarning("[MainMenuController] Gameplay scene name is empty.", this);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded(_gameplaySceneName))
            {
                SceneManager.LoadScene(_gameplaySceneName);
            }
            else
            {
                Debug.LogWarning(
                    $"[MainMenuController] Scene '{_gameplaySceneName}' is not in Build Settings; cannot load scene.",
                    this);
            }
        }

        public void ToggleCredits()
        {
            if (_creditsPanel == null)
            {
                return;
            }

            _creditsPanel.SetActive(!_creditsPanel.activeSelf);
        }

        public void ExitGame()
        {
            Application.Quit();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
