using UnityEngine;

namespace Game.Data.Shared.Mobs
{
    [CreateAssetMenu(fileName = "MobData", menuName = "Game/Mob Data")]
    public class MobData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _mobId;
        [SerializeField] private string _mobName;

        [Header("Stats")]
        [SerializeField, Min(1f)] private float _maxHP = 50f;
        [SerializeField, Min(0f)] private float _attack = 10f;

        [Header("Visuals")]
        [SerializeField] private Sprite _sprite;

        public string MobId => _mobId;
        public string MobName => _mobName;
        public float MaxHP => _maxHP;
        public float Attack => _attack;
        public Sprite Sprite => _sprite;

        private void OnValidate()
        {
            _maxHP = Mathf.Max(1f, _maxHP);
            _attack = Mathf.Max(0f, _attack);
        }
    }
}
