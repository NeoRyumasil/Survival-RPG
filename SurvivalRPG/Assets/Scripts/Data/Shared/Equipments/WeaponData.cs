using UnityEngine;

namespace Game.Data.Shared.Equipments
{
    [CreateAssetMenu(fileName = "WeaponData", menuName = "Game/Items/Weapon Data")]
    public class WeaponData : ItemData
    {
        [Header("Equipment Stats")]
        [SerializeField, Min(0f)] private float _attackBonus = 5f;

        public float AttackBonus => _attackBonus;
        public override ItemCategory Category => ItemCategory.Weapon;

        private void OnValidate()
        {
            _attackBonus = Mathf.Max(0f, _attackBonus);
        }
    }
}
