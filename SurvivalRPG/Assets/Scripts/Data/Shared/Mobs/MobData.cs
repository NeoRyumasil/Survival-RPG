using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data.Shared.Mobs
{
    public enum MobCategory
    {
        Normal = 0,
        Sanity = 1,
        Boss = 2
    }

    public enum MobBehavior
    {
        Neutral = 0,
        Aggressive = 1
    }

    public enum MobSpawnConditionType
    {
        PoiAnchor = 0,
        TimeOfDay = 1,
        SanityThreshold = 2,
        BossPhase = 3
    }

    [Serializable]
    public class MobLootEntry
    {
        [Tooltip("ItemData dropped when this entry succeeds.")]
        [SerializeField] private ItemData _item;

        [Tooltip("Minimum quantity dropped.")]
        [SerializeField, Min(1)] private int _minQty = 1;

        [Tooltip("Maximum quantity dropped.")]
        [SerializeField, Min(1)] private int _maxQty = 1;

        [Tooltip("Base drop probability percentage (0-100%).")]
        [SerializeField, Range(0f, 100f)] private float _dropChance = 100f;

        public ItemData Item => _item;
        public int MinQty => _minQty;
        public int MaxQty => _maxQty;
        public float DropChance => _dropChance;

        public void Validate()
        {
            _minQty = Mathf.Max(1, _minQty);
            _maxQty = Mathf.Max(_minQty, _maxQty);
            _dropChance = Mathf.Clamp(_dropChance, 0f, 100f);
        }
    }

    [Serializable]
    public class MobSpawnCondition
    {
        [Tooltip("Primary spawning rule category for this mob.")]
        [SerializeField] private MobSpawnConditionType _conditionType = MobSpawnConditionType.PoiAnchor;

        [Tooltip("POI or map anchor name (e.g., Tree Nest, Rabbit Holes, Bone Pile, Void Throne).")]
        [SerializeField] private string _poiAnchorId;

        [Tooltip("Whether this mob can spawn during Day.")]
        [SerializeField] private bool _allowDay = true;

        [Tooltip("Whether this mob can spawn during Dusk.")]
        [SerializeField] private bool _allowDusk = true;

        [Tooltip("Whether this mob can spawn during Night.")]
        [SerializeField] private bool _allowNight = true;

        [Tooltip("Maximum player sanity percentage required to spawn (e.g., 20 for <20%, 0 for ==0%).")]
        [SerializeField, Range(0f, 100f)] private float _sanityThresholdPercent = 100f;

        [Tooltip("Boss encounter phase index (1 for Phase 1, 2 for Phase 2).")]
        [SerializeField, Min(1)] private int _bossPhase = 1;

        [Tooltip("If true, spawns near the player's current position instead of fixed world anchors.")]
        [SerializeField] private bool _spawnNearPlayer = false;

        public MobSpawnConditionType ConditionType => _conditionType;
        public string PoiAnchorId => _poiAnchorId;
        public bool AllowDay => _allowDay;
        public bool AllowDusk => _allowDusk;
        public bool AllowNight => _allowNight;
        public float SanityThresholdPercent => _sanityThresholdPercent;
        public int BossPhase => _bossPhase;
        public bool SpawnNearPlayer => _spawnNearPlayer;

        public void Validate()
        {
            _sanityThresholdPercent = Mathf.Clamp(_sanityThresholdPercent, 0f, 100f);
            _bossPhase = Mathf.Max(1, _bossPhase);
        }
    }

    [CreateAssetMenu(fileName = "MobData", menuName = "Game/Mob Data")]
    public class MobData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _mobId;
        [SerializeField] private string _mobName;
        [SerializeField] private MobCategory _category = MobCategory.Normal;
        [SerializeField] private MobBehavior _behavior = MobBehavior.Neutral;

        [Header("Stats")]
        [SerializeField, Min(1f)] private float _maxHP = 50f;
        [SerializeField, Min(0f)] private float _attack = 10f;
        [Tooltip("Sanity delta applied to the player per hit (e.g., -1, -2, -5; 0 for none).")]
        [SerializeField] private float _sanityDamagePerHit = 0f;
        [Tooltip("Sanity restored to the player when this mob is defeated (e.g., 20 for Sanity mobs).")]
        [SerializeField, Min(0f)] private float _sanityRewardOnDefeat = 0f;

        [Header("Loot")]
        [SerializeField] private List<MobLootEntry> _lootTable = new List<MobLootEntry>();

        [Header("Spawning & Boss Phase")]
        [SerializeField] private MobSpawnCondition _spawnCondition = new MobSpawnCondition();
        [Tooltip("Optional MobData triggered immediately as the next phase when this boss is defeated.")]
        [SerializeField] private MobData _nextPhaseMobData;

        [Header("Visuals")]
        [SerializeField] private Sprite _sprite;

        public string MobId => _mobId;
        public string MobName => _mobName;
        public MobCategory Category => _category;
        public MobBehavior Behavior => _behavior;
        public float MaxHP => _maxHP;
        public float Attack => _attack;
        public float AttackDamage => _attack;
        public float SanityDamagePerHit => _sanityDamagePerHit;
        public float SanityRewardOnDefeat => _sanityRewardOnDefeat;
        public IReadOnlyList<MobLootEntry> LootTable => _lootTable;
        public MobSpawnCondition SpawnCondition => _spawnCondition;
        public MobData NextPhaseMobData => _nextPhaseMobData;
        public Sprite Sprite => _sprite;

        private void OnValidate()
        {
            _maxHP = Mathf.Max(1f, _maxHP);
            _attack = Mathf.Max(0f, _attack);
            _sanityRewardOnDefeat = Mathf.Max(0f, _sanityRewardOnDefeat);

            if (_lootTable != null)
            {
                for (int i = 0; i < _lootTable.Count; i++)
                {
                    _lootTable[i]?.Validate();
                }
            }

            _spawnCondition?.Validate();
        }
    }
}
