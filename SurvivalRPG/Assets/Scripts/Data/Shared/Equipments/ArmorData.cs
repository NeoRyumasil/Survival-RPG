using UnityEngine;

namespace Game.Data.Shared.Equipments
{
    [CreateAssetMenu(fileName = "ArmorData", menuName = "Game/Items/Armor Data")]
    public class ArmorData : ItemData
    {
        [Header("Equipment Stats")]
        [SerializeField, Min(0f)] private float _defenseBonus = 5f;

        public float DefenseBonus => _defenseBonus;
        public override ItemCategory Category => ItemCategory.Armor;

        private void OnValidate()
        {
            _defenseBonus = Mathf.Max(0f, _defenseBonus);
        }
    }
}
