using System;
using System.Collections;
using System.Collections.Generic;
using Game.Data.Shared;
using Game.Data.Shared.Equipments;
using Game.Data.Shared.Mobs;
using Game.Data.Shared.Player;
using Game.Survival.Cycle;
using Game.Survival.Mob;
using Game.Survival.Story;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Survival
{
    [Serializable]
    public class MobDropEntry
    {
        [Tooltip("MobData that drops this item upon victory.")]
        public MobData Mob;

        [Tooltip("ItemData awarded to PlayerInventory on a successful drop roll.")]
        public ItemData DropItem;

        [Tooltip("Quantity added to PlayerInventory when this drop succeeds.")]
        [Min(1)] public int Quantity = 1;

        [Tooltip("Base drop chance percentage (0-100) before adding PlayerAttribute.LootDropBonusPercent.")]
        [Range(0f, 100f)] public float BaseDropChancePercent = 100f;
    }

    public class OverworldReturnHandler : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [Header("Shared Data")]
        [Tooltip("Shared BattleContext holding battle outcome, active mob, and player return position.")]
        [SerializeField] private BattleContext _battleContext;

        [Tooltip("Shared PlayerInventory receiving loot drops after winning a battle.")]
        [SerializeField] private PlayerInventory _playerInventory;

        [Tooltip("Shared PlayerAttribute providing LootDropBonusPercent and HP/Sanity reset on defeat.")]
        [SerializeField] private PlayerAttribute _playerAttribute;

        [Header("Scene References")]
        [Tooltip("Player Transform to restore to BattleContext.ReturnPosition. Resolved via Player tag if unassigned.")]
        [SerializeField] private Transform _playerTransform;

        [Tooltip("Optional DayCycleManager to ensure time is unpaused upon returning to Overworld.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Header("Return Settings")]
        [Tooltip("Temporary grace period in seconds after fleeing where mob colliders are disabled to prevent instant re-encounter.")]
        [SerializeField, Min(0f)] private float _fleeInvulnerabilityDuration = 2f;

        [Tooltip("Optional loot drop mappings per MobData (used until drop fields are added directly to MobData).")]
        [SerializeField] private List<MobDropEntry> _mobDropTable = new List<MobDropEntry>();

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_playerTransform == null)
            {
                GameObject playerObject = GameObject.FindWithTag(PlayerTag);
                if (playerObject != null)
                {
                    _playerTransform = playerObject.transform;
                }
            }
        }

        private void OnValidate()
        {
            _fleeInvulnerabilityDuration = Mathf.Max(0f, _fleeInvulnerabilityDuration);
        }

        private void Start()
        {
            if (_battleContext == null || _battleContext.LastResult == BattleResult.None)
            {
                return;
            }

            BattleResult result = _battleContext.LastResult;
            MobData encounteredMob = _battleContext.ActiveMob;
            Vector3 returnPosition = _battleContext.ReturnPosition;

            RestorePlayerPosition(returnPosition);

            switch (result)
            {
                case BattleResult.Win:
                    HandleWin(encounteredMob);
                    break;

                case BattleResult.Flee:
                    HandleFlee(encounteredMob);
                    break;

                case BattleResult.Lose:
                    HandleLose(encounteredMob);
                    break;
            }

            _battleContext.ClearContext();
            _dayCycleManager?.Resume();
        }

        private void RestorePlayerPosition(Vector3 returnPosition)
        {
            if (_playerTransform == null)
            {
                return;
            }

            _playerTransform.position = returnPosition;

            if (_playerTransform.TryGetComponent(out Rigidbody2D rb))
            {
                rb.position = returnPosition;
                rb.linearVelocity = Vector2.zero;
            }
        }

        private void HandleWin(MobData defeatedMob)
        {
            RecordDefeatedQuestMob(defeatedMob);

            // Hapus mob di titik kembali player agar tidak langsung memicu battle ulang
            if (_playerTransform != null)
            {
                Collider2D[] nearby = Physics2D.OverlapCircleAll(_playerTransform.position, 1.5f);
                for (int i = 0; i < nearby.Length; i++)
                {
                    if (nearby[i] != null && nearby[i].TryGetComponent(out MobController mobCtrl))
                    {
                        Destroy(mobCtrl.gameObject);
                    }
                }
            }

            if (_fleeInvulnerabilityDuration > 0f)
            {
                StartCoroutine(ApplyFleeGracePeriod(Mathf.Max(2.5f, _fleeInvulnerabilityDuration)));
            }

            string mobName = defeatedMob != null ? defeatedMob.MobName : "Unknown Mob";
            AwardMobXP(defeatedMob, mobName);
            List<string> droppedItems = AwardMobDrops(defeatedMob);

            if (droppedItems.Count > 0)
            {
                Debug.Log($"[OverworldReturn] Victory against {mobName}! Drops received: {string.Join(", ", droppedItems)}.");
            }
            else
            {
                Debug.Log($"[OverworldReturn] Victory against {mobName}! No items dropped.");
            }
        }

        private void AwardMobXP(MobData defeatedMob, string mobName)
        {
            if (defeatedMob == null)
            {
                return;
            }

            if (_playerAttribute == null)
            {
                Debug.LogWarning($"[OverworldReturn] PlayerAttribute is not assigned; skipped XP reward for defeating {mobName}.", this);
                return;
            }

            int levelBefore = _playerAttribute.CurrentLevel;
            int xpDrop = PlayerAttribute.CalculateMobXPDrop(
                defeatedMob.MaxHP,
                defeatedMob.AttackDamage,
                defeatedMob.SanityDamagePerHit);

            _playerAttribute.AddXP(xpDrop);

            string xpProgress = _playerAttribute.CurrentLevel >= PlayerAttribute.MaxLevel
                ? "MAX"
                : $"{_playerAttribute.CurrentXP}/{_playerAttribute.XPToNextLevel}";

            string levelStatus = _playerAttribute.CurrentLevel > levelBefore
                ? $"LEVEL UP! Lv. {levelBefore} -> Lv. {_playerAttribute.CurrentLevel}"
                : $"Lv. {_playerAttribute.CurrentLevel}";

            Debug.Log($"[OverworldReturn] Gained +{xpDrop} XP from {mobName} | {levelStatus} (XP: {xpProgress}).");
        }

        private static void RecordDefeatedQuestMob(MobData defeatedMob)
        {
            if (defeatedMob == null)
            {
                return;
            }

            string mobId = defeatedMob.MobId;
            string mobName = defeatedMob.MobName;

            if (string.Equals(mobId, "lurk_weaver", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mobName, "LurkWeaver", StringComparison.OrdinalIgnoreCase))
            {
                StoryProgressManager.DefeatedLurkWeaver = true;
            }
            else if (string.Equals(mobId, "night_walker", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(mobName, "NightWalker", StringComparison.OrdinalIgnoreCase))
            {
                StoryProgressManager.DefeatedNightWalker = true;
            }
        }

        private void HandleFlee(MobData fledMob)
        {
            string mobName = fledMob != null ? fledMob.MobName : "Unknown Mob";
            Debug.Log($"[OverworldReturn] Fled from {mobName}. Restored player position with {_fleeInvulnerabilityDuration:0.##}s encounter grace period.");

            if (_fleeInvulnerabilityDuration > 0f)
            {
                StartCoroutine(ApplyFleeGracePeriod(_fleeInvulnerabilityDuration));
            }
        }

        private void HandleLose(MobData mob)
        {
            WeaponData savedWeapon = null;

            if (_playerInventory != null)
            {
                savedWeapon = _playerInventory.EquippedWeapon;
                if (savedWeapon == null && _playerInventory.Items != null)
                {
                    for (int i = 0; i < _playerInventory.Items.Count; i++)
                    {
                        InventorySlot slot = _playerInventory.Items[i];
                        if (slot != null && slot.Item is WeaponData w)
                        {
                            savedWeapon = w;
                            break;
                        }
                    }
                }

                _playerInventory.ClearInventory();

                if (savedWeapon != null)
                {
                    _playerInventory.AddItem(savedWeapon, 1);
                    _playerInventory.EquipWeapon(savedWeapon);
                }
            }

            _playerAttribute?.ResetProgress();
            _playerAttribute?.UpdateEquipmentStats(savedWeapon, null);
        }

        private List<string> AwardMobDrops(MobData defeatedMob)
        {
            List<string> awarded = new List<string>();
            if (defeatedMob == null || _playerInventory == null) return awarded;

            float lootBonusPercent = _playerAttribute != null ? _playerAttribute.LootDropBonusPercent : 0f;

            // 1. Baca langsung dari MobData.LootTable
            if (defeatedMob.LootTable != null)
            {
                for (int i = 0; i < defeatedMob.LootTable.Count; i++)
                {
                    MobLootEntry entry = defeatedMob.LootTable[i];
                    if (entry == null || entry.Item == null || entry.MaxQty <= 0) continue;

                    float effectiveChance = Mathf.Clamp(entry.DropChance + lootBonusPercent, 0f, 100f);
                    if (effectiveChance <= 0f) continue;

                    if (Random.Range(0f, 100f) <= effectiveChance)
                    {
                        int qty = Random.Range(entry.MinQty, entry.MaxQty + 1);
                        _playerInventory.AddItem(entry.Item, qty);
                        awarded.Add($"{entry.Item.ItemName} x{qty} ({effectiveChance:0.##}%)");
                    }
                }
            }

            // 2. Tetap dukung tabel drop manual di Inspector OverworldReturnHandler jika diisi
            if (_mobDropTable != null)
            {
                for (int i = 0; i < _mobDropTable.Count; i++)
                {
                    MobDropEntry entry = _mobDropTable[i];
                    if (entry == null || entry.Mob != defeatedMob || entry.DropItem == null || entry.Quantity <= 0)
                        continue;

                    float effectiveChance = Mathf.Clamp(entry.BaseDropChancePercent + lootBonusPercent, 0f, 100f);
                    if (effectiveChance <= 0f) continue;

                    if (Random.Range(0f, 100f) <= effectiveChance)
                    {
                        _playerInventory.AddItem(entry.DropItem, entry.Quantity);
                        awarded.Add($"{entry.DropItem.ItemName} x{entry.Quantity} ({effectiveChance:0.##}%)");
                    }
                }
            }

            return awarded;
        }

        private IEnumerator ApplyFleeGracePeriod(float duration)
        {
            MobController[] mobs = FindObjectsByType<MobController>(FindObjectsSortMode.None);
            List<Collider2D> disabledColliders = new List<Collider2D>(mobs.Length);

            for (int i = 0; i < mobs.Length; i++)
            {
                if (mobs[i] != null && mobs[i].TryGetComponent(out Collider2D mobCollider) && mobCollider.enabled)
                {
                    mobCollider.enabled = false;
                    disabledColliders.Add(mobCollider);
                }
            }

            yield return new WaitForSeconds(duration);

            for (int i = 0; i < disabledColliders.Count; i++)
            {
                if (disabledColliders[i] != null)
                {
                    disabledColliders[i].enabled = true;
                }
            }
        }
    }
}
