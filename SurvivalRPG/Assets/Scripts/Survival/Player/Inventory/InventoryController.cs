using Game.Data.Shared;
using Game.Data.Shared.Consumables;
using Game.Data.Shared.Equipments;
using Game.Data.Shared.Player;
using Game.Survival.Cycle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Survival.Player.Inventory
{
    public class InventoryController : MonoBehaviour
    {
        [Header("Data")]
        [Tooltip("Shared PlayerInventory ScriptableObject holding items and equipped gear.")]
        [SerializeField] private PlayerInventory _playerInventory;

        [Tooltip("Shared PlayerAttribute ScriptableObject holding runtime HP, Sanity, and combat stats.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Header("Scene References")]
        [Tooltip("DayCycleManager to pause while the inventory is open. Resolved automatically if unassigned.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Optional PlayerMovement to lock while the inventory is open.")]
        [SerializeField] private PlayerMovement _playerMovement;

        [Tooltip("Root GameObject of the Inventory UI panel to show and hide.")]
        [SerializeField] private GameObject _inventoryPanel;

        [Header("Input")]
        [Tooltip("ToggleInventory InputActionReference from InputSurvival.inputactions. Takes priority when assigned.")]
        [SerializeField] private InputActionReference _toggleInventoryActionRef;

        [Tooltip("Customizable inline InputAction editable in the Inspector when Toggle Inventory Action Ref is unassigned.")]
        [SerializeField] private InputAction _customToggleInventoryAction = new InputAction(
            name: "ToggleInventory",
            type: InputActionType.Button,
            binding: "<Keyboard>/c");

        private InputAction _activeToggleAction;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_playerMovement == null)
            {
                _playerMovement = FindFirstObjectByType<PlayerMovement>();
            }

            _activeToggleAction = ResolveToggleAction();
        }

        private void OnEnable()
        {
            _activeToggleAction = ResolveToggleAction();

            if (_activeToggleAction != null)
            {
                _activeToggleAction.performed += HandleToggleInventoryPerformed;
                _activeToggleAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_activeToggleAction != null)
            {
                _activeToggleAction.performed -= HandleToggleInventoryPerformed;
                _activeToggleAction.Disable();
            }
        }

        private void Start()
        {
            _isOpen = false;

            if (_inventoryPanel != null)
            {
                _inventoryPanel.SetActive(false);
            }

            SyncEquipmentStats();
        }

        public void ToggleInventory()
        {
            SetInventoryOpen(!_isOpen);
        }

        public void SetInventoryOpen(bool isOpen)
        {
            _isOpen = isOpen;

            if (_inventoryPanel != null)
            {
                _inventoryPanel.SetActive(_isOpen);
            }

            if (_isOpen)
            {
                _dayCycleManager?.Pause();
                _playerMovement?.SetMovementEnabled(false);
            }
            else
            {
                _dayCycleManager?.Resume();
                _playerMovement?.SetMovementEnabled(true);
            }
        }

        public void UseItem(ItemData item)
        {
            if (item == null || _playerInventory == null || _playerAttribute == null)
            {
                return;
            }

            if (item is FoodData food)
            {
                _playerAttribute.ModifyHP(food.HPRestore);
                _playerAttribute.ModifySanity(food.SanityRestore);
                _playerInventory.RemoveItem(food, 1);
                return;
            }

            if (item is WeaponData weapon)
            {
                _playerInventory.EquipWeapon(weapon);
                SyncEquipmentStats();
                return;
            }

            if (item is ArmorData armor)
            {
                _playerInventory.EquipArmor(armor);
                SyncEquipmentStats();
            }
        }

        private void SyncEquipmentStats()
        {
            if (_playerAttribute == null || _playerInventory == null)
            {
                return;
            }

            _playerAttribute.UpdateEquipmentStats(_playerInventory.EquippedWeapon, _playerInventory.EquippedArmor);
        }

        private void HandleToggleInventoryPerformed(InputAction.CallbackContext context)
        {
            ToggleInventory();
        }

        private InputAction ResolveToggleAction()
        {
            return _toggleInventoryActionRef != null && _toggleInventoryActionRef.action != null
                ? _toggleInventoryActionRef.action
                : _customToggleInventoryAction;
        }
    }
}
