using System;
using Game.Data.Shared.Equipments;
using UnityEngine;

namespace Game.Data.Shared.Player
{
    [CreateAssetMenu(fileName = "PlayerAttribute", menuName = "Game/Player Attribute")]
    public class PlayerAttribute : ScriptableObject
    {
        [Header("Health")]
        [SerializeField, Min(1f)] private float _maxHP = 100f;
        [SerializeField, Min(0f)] private float _currentHP = 100f;

        [Header("Sanity")]
        [SerializeField, Min(1f)] private float _maxSanity = 100f;
        [SerializeField, Min(0f)] private float _currentSanity = 100f;

        [Header("Combat Stats")]
        [SerializeField, Min(0f)] private float _baseAttack = 10f;
        [SerializeField, Min(0f)] private float _baseDefense = 5f;

        [Header("Equipment Bonuses")]
        [SerializeField, Min(0f)] private float _weaponAttackBonus = 0f;

        public event Action<float, float> OnHPChanged;
        public event Action<float, float> OnSanityChanged;
        public event Action OnStatsChanged;

        public float MaxHP => _maxHP;
        public float CurrentHP => _currentHP;
        public float MaxSanity => _maxSanity;
        public float CurrentSanity => _currentSanity;
        public float BaseAttack => _baseAttack;
        public float BaseDefense => _baseDefense;
        public float WeaponAttackBonus => _weaponAttackBonus;
        public float TotalAttack => _baseAttack + _weaponAttackBonus;
        public float SkillMultiplier { get; private set; } = 1f;
        public float DamageReductionPercent { get; private set; }
        public float LootDropBonusPercent { get; private set; }
        public float EquipmentSanityDrainPerSecond { get; private set; }

        private void OnValidate()
        {
            _maxHP = Mathf.Max(1f, _maxHP);
            _currentHP = Mathf.Clamp(_currentHP, 0f, _maxHP);
            _maxSanity = Mathf.Max(1f, _maxSanity);
            _currentSanity = Mathf.Clamp(_currentSanity, 0f, _maxSanity);
            _baseAttack = Mathf.Max(0f, _baseAttack);
            _baseDefense = Mathf.Max(0f, _baseDefense);
            _weaponAttackBonus = Mathf.Max(0f, _weaponAttackBonus);
        }

        public void ModifyHP(float amount)
        {
            _currentHP = Mathf.Clamp(_currentHP + amount, 0f, _maxHP);
            OnHPChanged?.Invoke(_currentHP, _maxHP);
        }

        public void ModifySanity(float amount)
        {
            _currentSanity = Mathf.Clamp(_currentSanity + amount, 0f, _maxSanity);
            OnSanityChanged?.Invoke(_currentSanity, _maxSanity);
        }

        public void UpdateEquipmentStats(WeaponData weapon, ArmorData armor)
        {
            _weaponAttackBonus = weapon != null ? weapon.AttackBonus : 0f;
            SkillMultiplier = weapon != null ? weapon.SkillMultiplier : 1f;

            if (armor != null)
            {
                DamageReductionPercent = armor.DamageReductionPercent;
                LootDropBonusPercent = armor.LootDropBonusPercent;
                EquipmentSanityDrainPerSecond = armor.SanityDrainPerSecond;
            }
            else
            {
                DamageReductionPercent = 0f;
                LootDropBonusPercent = 0f;
                EquipmentSanityDrainPerSecond = 0f;
            }

            OnStatsChanged?.Invoke();
        }

        public void ResetAttributes()
        {
            _currentHP = _maxHP;
            _currentSanity = _maxSanity;

            OnHPChanged?.Invoke(_currentHP, _maxHP);
            OnSanityChanged?.Invoke(_currentSanity, _maxSanity);
        }
    }
}
