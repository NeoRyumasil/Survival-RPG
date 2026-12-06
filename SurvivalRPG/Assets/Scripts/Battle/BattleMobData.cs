using System.Collections.Generic;
using UnityEngine;

public enum EnemyAttackPatternMode
{
    Both,                   // Bees: Bergantian Pattern 1 & Pattern 2
    RammingOnly,            // Rabbit: Hanya Pattern Ramming
    BurstAndSideOnly,       // Servants: Hanya Pattern 1
    HoundPackAndTimeStop,   // Hound: Time-Stop Burst & Pack Ramming
    LurkWeaverPatterns,     // LurkWeaver: Blackout Circle + Web Puddle & Homing
    NightWalkerPatterns,    // NightWalker: Blackout Circle + Shadow Swords + Corner Slashes
    TheKeeperPhase1,        // Boss Phase 1: Pattern 1-3, lalu buka Pattern 4 saat HP <= 75%
    UmbralAbominationPhase2 // Boss Phase 2: Disiapkan untuk tahap berikutnya
}

[System.Serializable]
public class MobDropItem
{
    public string itemName;
    [Range(0f, 100f)] public float dropChancePercent = 100f;
    public int minAmount = 1;
    public int maxAmount = 1;
}

[CreateAssetMenu(fileName = "NewBattleMobData", menuName = "Battle/Battle Mob Data")]
public class BattleMobData : ScriptableObject
{
    [Header("Identitas & Visual")]
    public string mobName = "The Keeper";
    public bool isBoss = false;
    public Sprite enemySprite;
    public Vector2 enemyScale = Vector2.one;
    public float spawnOffsetY = 0f;

    [Header("Statistik Tempur")]
    public int maxHP = 1000;
    public int contactDamage = 75;
    public int sanityDamagePerHit = 0;

    [Header("Pola Serangan & Multi-Phase")]
    public EnemyAttackPatternMode patternMode = EnemyAttackPatternMode.TheKeeperPhase1;
    public BattleMobData nextPhaseMobData; // Isi dengan UmbralAbominationData untuk transisi Phase 2

    [Header("Atmosfer & Environment Stage")]
    public bool overrideEnvironment = false;
    public BattleEnvironment battleEnvironment = BattleEnvironment.Void;
    public AudioClip battleBGM;

    [Header("Boss Dialogue (Muncul di Kanan Boss)")]
    public bool hasBossDialogue = false;
    [TextArea(2, 3)] public string battleStartDialogue;
    [TextArea(2, 3)] public List<string> preEnemyTurnDialogues = new List<string>();
    [TextArea(2, 3)] public string playerUsedItemDialogue;
    [TextArea(2, 3)] public string phaseTransitionDialogue;

    [Header("Hadiah & Item Drop (Setelah Phase Terakhir)")]
    public int sanityRewardOnDefeat = 0;
    public List<MobDropItem> dropTable = new List<MobDropItem>();
}