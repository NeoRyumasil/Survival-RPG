using System.Collections.Generic;
using Game.Data.Shared;
using Game.Data.Shared.Consumables;
using Game.Data.Shared.Equipments;
using Game.Data.Shared.Player;
using Game.Survival.Player.Inventory;
using Game.Survival.Story;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Survival.Player.UI.Inventory
{
    public class InventoryUI : MonoBehaviour
    {
        private const string NoneEquippedLabel = "None";

        [Header("References")]
        [Tooltip("Shared PlayerInventory ScriptableObject supplying item slots and equipped gear.")]
        [SerializeField] private PlayerInventory _playerInventory;

        [Tooltip("Shared PlayerAttribute ScriptableObject supplying total attack and defense stats.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Tooltip("InventoryController handling item consumption and equipment actions.")]
        [SerializeField] private InventoryController _inventoryController;

        [Header("Slot List")]
        [Tooltip("Parent transform where InventorySlotUI buttons will be instantiated.")]
        [SerializeField] private Transform _slotContainer;

        [Tooltip("Prefab for an individual inventory item slot button.")]
        [SerializeField] private InventorySlotUI _slotPrefab;

        [Header("Category Tabs")]
        [Tooltip("Tab button displaying Food / consumable items.")]
        [SerializeField] private Button _foodTabButton;

        [Tooltip("Tab button displaying Weapon items.")]
        [SerializeField] private Button _weaponTabButton;

        [Tooltip("Tab button displaying Armor items.")]
        [SerializeField] private Button _armorTabButton;

        [Tooltip("Tab button for Options.")]
        [SerializeField] private Button _optionsTabButton;

        [Header("Options Tab")]
        [Tooltip("Panel shown when the Options tab is active (contains the Back to Main Menu button).")]
        [SerializeField] private GameObject _optionsPanel;

        [Tooltip("Button inside the Options panel that returns the player to the Main Menu scene.")]
        [SerializeField] private Button _backToMainMenuButton;

        [Tooltip("Name of the Main Menu scene to load when Back to Main Menu is pressed.")]
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        [Tooltip("Optional BattleContext to clear when returning to the Main Menu.")]
        [SerializeField] private BattleContext _battleContext;

        [Tooltip("When enabled, clears PlayerInventory slots and equipped gear when returning to the Main Menu.")]
        [SerializeField] private bool _resetInventoryOnMainMenu = false;

        [Header("Equipped Box")]
        [Tooltip("TextMeshPro label displaying the currently equipped weapon name.")]
        [SerializeField] private TMP_Text _equippedWeaponText;

        [Tooltip("TextMeshPro label displaying the currently equipped armor name.")]
        [SerializeField] private TMP_Text _equippedArmorText;

        [Header("Description Box")]
        [Tooltip("TextMeshPro label displaying the hovered item's name.")]
        [SerializeField] private TMP_Text _descNameText;

        [Tooltip("TextMeshPro label displaying the hovered item's description body.")]
        [SerializeField] private TMP_Text _descBodyText;

        [Tooltip("TextMeshPro label displaying the hovered item's stat or restore effects.")]
        [SerializeField] private TMP_Text _descEffectText;

        [Tooltip("Image displaying the hovered item's icon (hidden if icon is null).")]
        [SerializeField] private Image _descIconImage;

        [Header("Stats Box")]
        [Tooltip("TextMeshPro label displaying current and max Health.")]
        [SerializeField] private TMP_Text _healthStatText;

        [Tooltip("TextMeshPro label displaying current and max Sanity.")]
        [SerializeField] private TMP_Text _sanityStatText;

        [Tooltip("TextMeshPro label displaying total Attack stat.")]
        [SerializeField] private TMP_Text _attackStatText;

        [Tooltip("TextMeshPro label displaying total Defense stat.")]
        [SerializeField] private TMP_Text _defenseStatText;

        [Tooltip("Optional TextMeshPro label displaying current player Level.")]
        [SerializeField] private TMP_Text _levelText;

        [Tooltip("Optional TextMeshPro label displaying current player XP progress.")]
        [SerializeField] private TMP_Text _xpText;

        private readonly List<InventorySlotUI> _spawnedSlots = new List<InventorySlotUI>();
        private ItemCategory _activeCategory = ItemCategory.Food;
        private ItemData _hoveredItem;
        private bool _isOptionsTabActive;

        private void Awake()
        {
            if (_inventoryController == null)
            {
                _inventoryController = FindFirstObjectByType<InventoryController>();
            }

            if (_foodTabButton != null)
            {
                _foodTabButton.onClick.AddListener(HandleFoodTabClicked);
            }

            if (_weaponTabButton != null)
            {
                _weaponTabButton.onClick.AddListener(HandleWeaponTabClicked);
            }

            if (_armorTabButton != null)
            {
                _armorTabButton.onClick.AddListener(HandleArmorTabClicked);
            }

            if (_optionsTabButton != null)
            {
                _optionsTabButton.onClick.AddListener(HandleOptionsTabClicked);
            }

            if (_backToMainMenuButton != null)
            {
                _backToMainMenuButton.onClick.AddListener(BackToMainMenu);
            }
        }

        private void OnDestroy()
        {
            if (_foodTabButton != null)
            {
                _foodTabButton.onClick.RemoveListener(HandleFoodTabClicked);
            }

            if (_weaponTabButton != null)
            {
                _weaponTabButton.onClick.RemoveListener(HandleWeaponTabClicked);
            }

            if (_armorTabButton != null)
            {
                _armorTabButton.onClick.RemoveListener(HandleArmorTabClicked);
            }

            if (_optionsTabButton != null)
            {
                _optionsTabButton.onClick.RemoveListener(HandleOptionsTabClicked);
            }

            if (_backToMainMenuButton != null)
            {
                _backToMainMenuButton.onClick.RemoveListener(BackToMainMenu);
            }
        }

        private void OnEnable()
        {
            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged += HandleInventoryChanged;
                _playerInventory.OnEquipmentChanged += HandleEquipmentChanged;
            }

            if (_playerAttribute != null)
            {
                _playerAttribute.OnStatsChanged += RefreshStatsBox;
                _playerAttribute.OnHPChanged += HandleHPChanged;
                _playerAttribute.OnSanityChanged += HandleSanityChanged;
                _playerAttribute.OnLevelUp += HandleLevelUp;
                _playerAttribute.OnXPChanged += HandleXPChanged;
            }

            RefreshAll();
        }

        private void OnDisable()
        {
            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged -= HandleInventoryChanged;
                _playerInventory.OnEquipmentChanged -= HandleEquipmentChanged;
            }

            if (_playerAttribute != null)
            {
                _playerAttribute.OnStatsChanged -= RefreshStatsBox;
                _playerAttribute.OnHPChanged -= HandleHPChanged;
                _playerAttribute.OnSanityChanged -= HandleSanityChanged;
                _playerAttribute.OnLevelUp -= HandleLevelUp;
                _playerAttribute.OnXPChanged -= HandleXPChanged;
            }
        }

        private void Start()
        {
            RefreshAll();
        }

        public void SelectCategory(ItemCategory category)
        {
            _isOptionsTabActive = false;
            _activeCategory = category;
            _hoveredItem = null;
            UpdateOptionsPanelVisibility();
            RefreshSlots();
        }

        public void RefreshAll()
        {
            UpdateOptionsPanelVisibility();
            RefreshSlots();
            RefreshEquippedBox();
            RefreshStatsBox();
        }

        /// <summary>
        /// Restores normal time scale, resets persistent survival/story progress, and loads the Main Menu scene.
        /// </summary>
        public void BackToMainMenu()
        {
            Time.timeScale = 1f;
            StoryProgressManager.ResetProgress();

            _playerAttribute?.ResetProgress();
            _battleContext?.ClearContext();

            if (_resetInventoryOnMainMenu && _playerInventory != null)
            {
                _playerInventory.ClearInventory();
                _playerAttribute?.UpdateEquipmentStats(null, null);
            }

            if (string.IsNullOrWhiteSpace(_mainMenuSceneName))
            {
                Debug.LogWarning("[InventoryUI] Main Menu scene name is empty.", this);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded(_mainMenuSceneName))
            {
                SceneManager.LoadScene(_mainMenuSceneName);
            }
            else
            {
                Debug.LogWarning(
                    $"[InventoryUI] Main Menu scene '{_mainMenuSceneName}' is not in Build Settings; cannot load scene.",
                    this);
            }
        }

        public void ShowItemDetails(ItemData item)
        {
            _hoveredItem = item;

            if (item == null)
            {
                if (_descNameText != null)
                {
                    _descNameText.text = string.Empty;
                }

                if (_descBodyText != null)
                {
                    _descBodyText.text = string.Empty;
                }

                if (_descEffectText != null)
                {
                    _descEffectText.text = string.Empty;
                }

                if (_descIconImage != null)
                {
                    _descIconImage.sprite = null;
                    _descIconImage.enabled = false;
                }

                return;
            }

            if (_descNameText != null)
            {
                _descNameText.text = item.ItemName;
            }

            if (_descBodyText != null)
            {
                _descBodyText.text = item.Description;
            }

            if (_descEffectText != null)
            {
                _descEffectText.text = FormatEffectText(item);
            }

            if (_descIconImage != null)
            {
                _descIconImage.sprite = item.Icon;
                _descIconImage.enabled = item.Icon != null;
            }
        }

        private void HandleInventoryChanged()
        {
            RefreshSlots();
            RefreshEquippedBox();
        }

        private void HandleEquipmentChanged()
        {
            RefreshSlots();
            RefreshEquippedBox();
            RefreshStatsBox();
        }

        private void HandleHPChanged(float current, float max)
        {
            if (_healthStatText != null)
            {
                _healthStatText.text = $"Health: {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }

        private void HandleSanityChanged(float current, float max)
        {
            if (_sanityStatText != null)
            {
                _sanityStatText.text = $"Sanity: {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            RefreshLevelAndXP();
        }

        private void HandleXPChanged(int currentXP, int xpToNextLevel)
        {
            RefreshLevelAndXP();
        }

        private void RefreshSlots()
        {
            ClearSpawnedSlots();

            if (_isOptionsTabActive || _playerInventory == null || _slotContainer == null || _slotPrefab == null)
            {
                ShowItemDetails(null);
                return;
            }

            ItemData firstDisplayedItem = null;
            bool hoveredItemStillPresent = false;

            IReadOnlyList<InventorySlot> items = _playerInventory.Items;
            for (int i = 0; i < items.Count; i++)
            {
                InventorySlot slot = items[i];
                if (slot == null || slot.Item == null || slot.Quantity <= 0)
                {
                    continue;
                }

                if (slot.Item.Category != _activeCategory)
                {
                    continue;
                }

                if (firstDisplayedItem == null)
                {
                    firstDisplayedItem = slot.Item;
                }

                if (slot.Item == _hoveredItem)
                {
                    hoveredItemStillPresent = true;
                }

                bool isEquipped = IsItemEquipped(slot.Item);
                InventorySlotUI slotUI = Instantiate(_slotPrefab, _slotContainer);
                slotUI.Setup(slot.Item, slot.Quantity, isEquipped, HandleSlotClicked, ShowItemDetails);
                _spawnedSlots.Add(slotUI);
            }

            if (hoveredItemStillPresent)
            {
                ShowItemDetails(_hoveredItem);
            }
            else
            {
                ShowItemDetails(firstDisplayedItem);
            }
        }

        private void ClearSpawnedSlots()
        {
            for (int i = _spawnedSlots.Count - 1; i >= 0; i--)
            {
                if (_spawnedSlots[i] != null)
                {
                    Destroy(_spawnedSlots[i].gameObject);
                }
            }

            _spawnedSlots.Clear();
        }

        private void RefreshEquippedBox()
        {
            if (_playerInventory == null)
            {
                return;
            }

            if (_equippedWeaponText != null)
            {
                _equippedWeaponText.text = _playerInventory.EquippedWeapon != null
                    ? _playerInventory.EquippedWeapon.ItemName
                    : NoneEquippedLabel;
            }

            if (_equippedArmorText != null)
            {
                _equippedArmorText.text = _playerInventory.EquippedArmor != null
                    ? _playerInventory.EquippedArmor.ItemName
                    : NoneEquippedLabel;
            }
        }

        private void RefreshStatsBox()
        {
            if (_playerAttribute == null)
            {
                return;
            }

            HandleHPChanged(_playerAttribute.CurrentHP, _playerAttribute.MaxHP);
            HandleSanityChanged(_playerAttribute.CurrentSanity, _playerAttribute.MaxSanity);

            if (_attackStatText != null)
            {
                _attackStatText.text = $"Attack: {_playerAttribute.TotalAttack}";
            }

            if (_defenseStatText != null)
            {
                _defenseStatText.text = $"Defense: {_playerAttribute.DamageReductionPercent}%";
            }

            RefreshLevelAndXP();
        }

        private void RefreshLevelAndXP()
        {
            if (_playerAttribute == null)
            {
                return;
            }

            if (_levelText != null)
            {
                _levelText.text = $"Lv. {_playerAttribute.CurrentLevel}";
            }

            if (_xpText != null)
            {
                _xpText.text = _playerAttribute.CurrentLevel >= PlayerAttribute.MaxLevel
                    ? "XP: MAX"
                    : $"XP: {_playerAttribute.CurrentXP} / {_playerAttribute.XPToNextLevel}";
            }
        }

        private static string FormatEffectText(ItemData item)
        {
            if (item is FoodData food)
            {
                return $"HP {FormatSignedValue(food.HPRestore)}, Sanity {FormatSignedValue(food.SanityRestore)}";
            }

            if (item is WeaponData weapon)
            {
                string effect = $"ATK +{weapon.AttackBonus}";

                if (!string.IsNullOrWhiteSpace(weapon.AbilityDescription))
                {
                    effect += $"\n{weapon.AbilityDescription.Trim()}";
                }

                return effect;
            }

            if (item is ArmorData armor)
            {
                List<string> stats = new List<string>
                {
                    $"DMG Reduction {armor.DamageReductionPercent}%"
                };

                if (armor.LootDropBonusPercent > 0f)
                {
                    stats.Add($"+{armor.LootDropBonusPercent}% Drop");
                }

                if (!Mathf.Approximately(armor.SanityDrainPerSecond, 0f))
                {
                    stats.Add($"{FormatSignedValue(armor.SanityDrainPerSecond)} Sanity/s");
                }

                if (armor.HasFreeHitImmunity)
                {
                    stats.Add("1 Free Hit");
                }

                if (armor.PassivelySlowsBullets)
                {
                    stats.Add("Slow Bullets");
                }

                string effect = string.Join(", ", stats);

                if (!string.IsNullOrWhiteSpace(armor.AbilityDescription))
                {
                    effect += $"\n{armor.AbilityDescription.Trim()}";
                }

                return effect;
            }

            return string.Empty;
        }

        private static string FormatSignedValue(float value)
        {
            return value >= 0f ? $"+{value}" : $"{value}";
        }

        private bool IsItemEquipped(ItemData item)
        {
            if (_playerInventory == null || item == null)
            {
                return false;
            }

            return item == _playerInventory.EquippedWeapon || item == _playerInventory.EquippedArmor;
        }

        private void HandleSlotClicked(ItemData item)
        {
            _inventoryController?.UseItem(item);
        }

        private void HandleFoodTabClicked()
        {
            SelectCategory(ItemCategory.Food);
        }

        private void HandleWeaponTabClicked()
        {
            SelectCategory(ItemCategory.Weapon);
        }

        private void HandleArmorTabClicked()
        {
            SelectCategory(ItemCategory.Armor);
        }

        private void HandleOptionsTabClicked()
        {
            _isOptionsTabActive = true;
            _hoveredItem = null;
            ClearSpawnedSlots();
            ShowItemDetails(null);
            UpdateOptionsPanelVisibility();
        }

        private void UpdateOptionsPanelVisibility()
        {
            if (_optionsPanel != null)
            {
                _optionsPanel.SetActive(_isOptionsTabActive);
            }

            if (_slotContainer != null)
            {
                bool optionsInsideSlotContainer = _optionsPanel != null && _optionsPanel.transform.IsChildOf(_slotContainer);
                if (!optionsInsideSlotContainer)
                {
                    _slotContainer.gameObject.SetActive(!_isOptionsTabActive);
                }
            }
        }
    }
}
