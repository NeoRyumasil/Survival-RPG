using UnityEngine;

namespace Game.Data.Shared
{
    public enum ItemCategory
    {
        Food = 0,
        Weapon = 1,
        Armor = 2
    }

    public abstract class ItemData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _itemId;
        [SerializeField] private string _itemName;

        [Header("Presentation")]
        [SerializeField] private Sprite _icon;
        [TextArea]
        [SerializeField] private string _description;

        public string ItemId => _itemId;
        public string ItemName => _itemName;
        public Sprite Icon => _icon;
        public string Description => _description;
        public abstract ItemCategory Category { get; }
    }
}
