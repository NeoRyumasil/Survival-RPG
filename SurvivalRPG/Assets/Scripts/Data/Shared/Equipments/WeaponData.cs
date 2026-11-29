using UnityEngine;

namespace Game.Data.Shared.Equipments
{
    [CreateAssetMenu(fileName = "WeaponData", menuName = "Game/Items/Weapon Data")]
    public class WeaponData : ItemData
    {
        [Header("Equipment Stats")]
        [SerializeField, Min(0f)] private float _attackBonus = 5f;
        [Tooltip("Internal combat multiplier used by Battle calculations (not displayed in UI).")]
        [SerializeField, Min(0f)] private float _skillMultiplier = 1f;

        [Header("Ability")]
        [TextArea]
        [SerializeField] private string _abilityDescription;

        public float AttackBonus => _attackBonus;
        public float SkillMultiplier => _skillMultiplier;
        public string AbilityDescription => _abilityDescription;
        public override ItemCategory Category => ItemCategory.Weapon;

        private void OnValidate()
        {
            _attackBonus = Mathf.Max(0f, _attackBonus);
            _skillMultiplier = Mathf.Max(0f, _skillMultiplier);
        }
    }
}
