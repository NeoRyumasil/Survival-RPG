using System;
using System.Collections.Generic;
using Game.Data.Shared.Equipments;
using UnityEngine;

namespace Game.Data.Shared.Player
{
    [Serializable]
    public class InventorySlot
    {
        public ItemData Item;
        [Min(1)] public int Quantity;

        public InventorySlot(ItemData item, int quantity)
        {
            Item = item;
            Quantity = quantity;
        }
    }

    [CreateAssetMenu(fileName = "PlayerInventory", menuName = "Game/Player Inventory")]
    public class PlayerInventory : ScriptableObject
    {
        [Header("Inventory Contents")]
        [SerializeField] private List<InventorySlot> _items = new List<InventorySlot>();

        [Header("Equipped Gear")]
        [SerializeField] private WeaponData _equippedWeapon;
        [SerializeField] private ArmorData _equippedArmor;

        public event Action OnInventoryChanged;
        public event Action OnEquipmentChanged;

        public IReadOnlyList<InventorySlot> Items => _items;
        public WeaponData EquippedWeapon => _equippedWeapon;
        public ArmorData EquippedArmor => _equippedArmor;

        private void OnValidate()
        {
            if (_items == null)
            {
                return;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null && _items[i].Quantity < 1)
                {
                    _items[i].Quantity = 1;
                }
            }
        }

        public void AddItem(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0)
            {
                return;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                InventorySlot slot = _items[i];
                if (slot != null && slot.Item == item)
                {
                    slot.Quantity += amount;
                    OnInventoryChanged?.Invoke();
                    return;
                }
            }

            _items.Add(new InventorySlot(item, amount));
            OnInventoryChanged?.Invoke();
        }

        public bool RemoveItem(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0)
            {
                return false;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                InventorySlot slot = _items[i];
                if (slot == null || slot.Item != item)
                {
                    continue;
                }

                slot.Quantity -= amount;
                if (slot.Quantity <= 0)
                {
                    _items.RemoveAt(i);
                }

                OnInventoryChanged?.Invoke();
                return true;
            }

            return false;
        }

        public void EquipWeapon(WeaponData weapon)
        {
            if (_equippedWeapon != null && _equippedWeapon != weapon)
            {
                EnsureItemInInventory(_equippedWeapon);
            }

            _equippedWeapon = weapon;
            OnEquipmentChanged?.Invoke();
            OnInventoryChanged?.Invoke();
        }

        public void EquipArmor(ArmorData armor)
        {
            if (_equippedArmor != null && _equippedArmor != armor)
            {
                EnsureItemInInventory(_equippedArmor);
            }

            _equippedArmor = armor;
            OnEquipmentChanged?.Invoke();
            OnInventoryChanged?.Invoke();
        }

        public void ClearInventory()
        {
            _items.Clear();
            _equippedWeapon = null;
            _equippedArmor = null;

            OnEquipmentChanged?.Invoke();
            OnInventoryChanged?.Invoke();
        }

        private void EnsureItemInInventory(ItemData item)
        {
            if (item == null)
            {
                return;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                InventorySlot slot = _items[i];
                if (slot != null && slot.Item == item)
                {
                    return;
                }
            }

            _items.Add(new InventorySlot(item, 1));
        }
    }
}
