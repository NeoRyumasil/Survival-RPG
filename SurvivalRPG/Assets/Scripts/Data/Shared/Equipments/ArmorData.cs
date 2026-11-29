using UnityEngine;

namespace Game.Data.Shared.Equipments
{
    [CreateAssetMenu(fileName = "ArmorData", menuName = "Game/Items/Armor Data")]
    public class ArmorData : ItemData
    {
        [Header("Equipment Stats")]
        [SerializeField, Range(0f, 100f)] private float _damageReductionPercent = 0f;

        [Header("Passive & Ability")]
        [SerializeField, Min(0f)] private float _lootDropBonusPercent = 0f;
        [SerializeField] private float _sanityDrainPerSecond = 0f;
        [SerializeField] private bool _hasFreeHitImmunity = false;
        [SerializeField] private bool _passivelySlowsBullets = false;
        [TextArea]
        [SerializeField] private string _abilityDescription;

        public float DamageReductionPercent => _damageReductionPercent;
        public float LootDropBonusPercent => _lootDropBonusPercent;
        public float SanityDrainPerSecond => _sanityDrainPerSecond;
        public bool HasFreeHitImmunity => _hasFreeHitImmunity;
        public bool PassivelySlowsBullets => _passivelySlowsBullets;
        public string AbilityDescription => _abilityDescription;
        public override ItemCategory Category => ItemCategory.Armor;

        private void OnValidate()
        {
            _damageReductionPercent = Mathf.Clamp(_damageReductionPercent, 0f, 100f);
            _lootDropBonusPercent = Mathf.Max(0f, _lootDropBonusPercent);
        }
    }
}
