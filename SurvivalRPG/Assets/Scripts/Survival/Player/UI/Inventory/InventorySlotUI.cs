using System;
using Game.Data.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Survival.Player.UI.Inventory
{
    public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler
    {
        [Header("UI Elements")]
        [Tooltip("Interactive button for using or equipping this item.")]
        [SerializeField] private Button _button;

        [Tooltip("TextMeshPro label showing item name, quantity, or equipped state.")]
        [SerializeField] private TMP_Text _labelText;

        [Tooltip("Optional Image displaying the item's icon sprite.")]
        [SerializeField] private Image _iconImage;

        private ItemData _item;
        private Action<ItemData> _onClick;
        private Action<ItemData> _onHover;

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }
        }

        public void Setup(
            ItemData item,
            int quantity,
            bool isEquipped,
            Action<ItemData> onClick,
            Action<ItemData> onHover = null)
        {
            _item = item;
            _onClick = onClick;
            _onHover = onHover;

            if (_labelText != null)
            {
                string itemName = item != null ? item.ItemName : string.Empty;
                _labelText.text = isEquipped ? $"[E] {itemName}" : $"{itemName} x{quantity}";
            }

            if (_iconImage != null)
            {
                Sprite icon = item != null ? item.Icon : null;
                _iconImage.sprite = icon;
                _iconImage.enabled = icon != null;
            }

            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
                _button.onClick.AddListener(HandleClicked);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _onHover?.Invoke(_item);
        }

        private void HandleClicked()
        {
            _onClick?.Invoke(_item);
        }
    }
}
