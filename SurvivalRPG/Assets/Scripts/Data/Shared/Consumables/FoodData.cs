using UnityEngine;

namespace Game.Data.Shared.Consumables
{
    [CreateAssetMenu(fileName = "FoodData", menuName = "Game/Items/Food Data")]
    public class FoodData : ItemData
    {
        [Header("Consumable Effects")]
        [SerializeField] private float _hpRestore;
        [SerializeField] private float _sanityRestore;

        public float HPRestore => _hpRestore;
        public float SanityRestore => _sanityRestore;
        public override ItemCategory Category => ItemCategory.Food;
    }
}
