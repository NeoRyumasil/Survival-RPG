using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Data.Shared.Player;
using Game.Data.Shared;
using Game.Data.Shared.Equipments;
using Game.Data.Shared.Mobs;
using UnityEngine.SceneManagement;

public enum BattleState { PlayerTurn, EnemyTurn, PhaseTransition, Won, Lost }
public enum BattleEnvironment { Grassy, Void, Ocean }
public enum AccessoryType { None, RabbitsFoot, NightPlate, TentacleScarf, WatchAmacallit }

public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

    [Header("Survival Integration")]
    public BattleContext battleContext;
    public PlayerInventory playerInventory;
    public string survivalSceneName = "SurvivalScene";
    [Tooltip("Opsional: drag asset FoodData Honey & Morsel agar pencocokan inventory lebih akurat.")]
    public string gameStartSceneName = "SurvivalScene";
    public ItemData honeyItemData;
    public ItemData morselItemData;
    [Tooltip("Masukkan semua asset BattleMobData (BeeData, RabbitData, dll) agar sprite, BGM, & dialog dipakai otomatis.")]
    public List<BattleMobData> mobDataPresets = new List<BattleMobData>();

    [Header("Shared Player Data (Sama dengan SurvivalScene)")]
    public PlayerAttribute playerAttribute;

    [Header("State & Duration")]
    public BattleState currentState;
    public float enemyTurnDuration = 10f;

    [Header("Environment & Background Stage")]
    public BattleEnvironment currentEnvironment = BattleEnvironment.Grassy;
    public SpriteRenderer arenaBackgroundRenderer;
    public Sprite grassyBgSprite;
    public Sprite voidBgSprite;
    public Sprite oceanBgSprite;

    [Header("Current Enemy & Audio")]
    public BattleMobData currentMobData;
    public EnemyController enemyController;
    public AudioSource bgmAudioSource;

    [Header("Boss Dialogue Box (Di Sisi Kanan Boss)")]
    public GameObject bossDialogueBox;
    public TMP_Text bossDialogueText;

    [Header("Player Level & Gear")]
    public int playerLevel = 1;
    public string equippedWeaponName = "Stick";
    public int weaponAtk = 0;
    public float skillMultiplier = 1.0f;
    public AccessoryType equippedAccessory = AccessoryType.None;

    [Header("Skill Buttons (Sistem Kunci Level)")]
    public Button attackSkillButton;
    public Button shadowStrikeButton;
    public TMP_Text shadowStrikeLabel;
    public Button deliriumButton;
    public TMP_Text deliriumLabel;
    public Button tumorButton;
    public TMP_Text tumorLabel;

    [Header("UI Panels (Stage Kiri)")]
    public GameObject stageInfoBox;
    public TMP_Text stageActionText;
    public GameObject actionButtonsGroup;
    public GameObject skillsSubPanel;
    public GameObject itemsSubPanel;

    [Header("UI Sidebar Kanan (Gear Indicators)")]
    public TMP_Text accessoryIndicatorText;
    public TMP_Text weaponIndicatorText;

    [Header("Scene & Floating Damage")]
    public GameObject battleBoxGroup;
    public GameObject turnBarrier;
    public PlayerHeartController playerHeart;
    public FloatingDamageText floatingDamagePrefab;

    private Coroutine bossDialogueCoroutine;
    private bool isExecutingSkill = false;
    private bool isReturningToSurvival = false;

    private float CurrentHP => playerAttribute != null ? playerAttribute.CurrentHP : 100f;
    private float MaxHP => playerAttribute != null ? playerAttribute.MaxHP : 100f;
    private float CurrentSanity => playerAttribute != null ? playerAttribute.CurrentSanity : 100f;
    private float MaxSanity => playerAttribute != null ? playerAttribute.MaxSanity : 100f;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        Time.timeScale = 1f;
        if (battleBoxGroup != null) battleBoxGroup.SetActive(true);
        if (bossDialogueBox != null) bossDialogueBox.SetActive(false);

        SyncPlayerDataFromSurvival();
        ApplyEnvironment(currentEnvironment);

        if (battleContext != null && battleContext.ActiveMob != null)
        {
            BattleMobData runtimeMob = ResolveEncounterMobData(battleContext.ActiveMob);
            LoadEncounter(runtimeMob);
        }
        else if (currentMobData != null)
        {
            LoadEncounter(currentMobData);
        }
        else
        {
            UpdateUI();
            StartPlayerTurn();
        }
    }

    private void Update()
    {
        if (currentState == BattleState.EnemyTurn &&
            playerAttribute != null &&
           (equippedAccessory == AccessoryType.NightPlate || equippedAccessory == AccessoryType.TentacleScarf))
        {
            playerAttribute.ModifySanity(-0.1f * Time.deltaTime);
        }
    }

    // --- SURVIVAL DATA SYNC ---
    private void SyncPlayerDataFromSurvival()
    {
        if (playerAttribute != null)
        {
            playerLevel = playerAttribute.CurrentLevel;
        }

        AccessoryAbilityController accCtrl = FindFirstObjectByType<AccessoryAbilityController>();
        bool hasDarkSword = false;

        if (playerInventory != null)
        {
            WeaponData weapon = playerInventory.EquippedWeapon;
            ArmorData armor = playerInventory.EquippedArmor;

            playerAttribute?.UpdateEquipmentStats(weapon, armor);

            if (weapon != null)
            {
                equippedWeaponName = weapon.ItemName;
                weaponAtk = Mathf.RoundToInt(weapon.AttackBonus);
                skillMultiplier = weapon.SkillMultiplier;
                hasDarkSword = weapon.ItemName.IndexOf("dark", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
            else
            {
                equippedWeaponName = "Stick";
                weaponAtk = 0;
                skillMultiplier = 1.0f;
            }

            if (armor != null)
            {
                string armorKey = armor.ItemName.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
                if (armorKey.Contains("rabbit")) equippedAccessory = AccessoryType.RabbitsFoot;
                else if (armorKey.Contains("night")) equippedAccessory = AccessoryType.NightPlate;
                else if (armorKey.Contains("tentacle")) equippedAccessory = AccessoryType.TentacleScarf;
                else if (armorKey.Contains("watch")) equippedAccessory = AccessoryType.WatchAmacallit;
                else equippedAccessory = AccessoryType.None;
            }
            else
            {
                equippedAccessory = AccessoryType.None;
            }
        }
        else
        {
            equippedWeaponName = "Stick";
            weaponAtk = 0;
            skillMultiplier = 1.0f;
            equippedAccessory = AccessoryType.None;
        }

        if (accCtrl != null)
        {
            accCtrl.InitializeBattleAccessory(equippedAccessory, hasDarkSword);
        }
    }

    private BattleMobData ResolveEncounterMobData(MobData src)
    {
        if (src == null) return null;

        string targetName = NormalizeMobKey(src.MobName);
        string targetId = NormalizeMobKey(src.MobId);
        string assetName = NormalizeMobKey(src.name);

        BattleMobData matchedPreset = null;
        for (int i = 0; i < mobDataPresets.Count; i++)
        {
            BattleMobData preset = mobDataPresets[i];
            if (preset == null) continue;

            string presetKey = NormalizeMobKey(preset.mobName);
            string presetAssetKey = NormalizeMobKey(preset.name);

            if ((!string.IsNullOrEmpty(targetName) && (presetKey.Contains(targetName) || targetName.Contains(presetKey) || presetAssetKey.Contains(targetName))) ||
                (!string.IsNullOrEmpty(targetId) && (presetKey.Contains(targetId) || presetAssetKey.Contains(targetId))) ||
                (!string.IsNullOrEmpty(assetName) && (presetKey.Contains(assetName) || presetAssetKey.Contains(assetName))))
            {
                matchedPreset = preset;
                break;
            }
        }

        if (matchedPreset != null)
        {
            BattleMobData copy = Instantiate(matchedPreset);
            copy.mobName = string.IsNullOrWhiteSpace(src.MobName) ? matchedPreset.mobName : src.MobName;
            copy.maxHP = Mathf.Max(1, Mathf.RoundToInt(src.MaxHP));
            copy.contactDamage = Mathf.Max(1, Mathf.RoundToInt(src.AttackDamage));
            copy.sanityDamagePerHit = Mathf.RoundToInt(Mathf.Abs(src.SanityDamagePerHit));
            copy.sanityRewardOnDefeat = Mathf.RoundToInt(src.SanityRewardOnDefeat);
            if (src.Sprite != null) copy.enemySprite = src.Sprite;
            return copy;
        }

        return ConvertMobDataToBattleMobData(src);
    }

    private static string NormalizeMobKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        string cleaned = raw.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        if (cleaned.EndsWith("data")) cleaned = cleaned.Substring(0, cleaned.Length - 4);
        if (cleaned.EndsWith("s") && cleaned.Length > 3) cleaned = cleaned.Substring(0, cleaned.Length - 1);
        return cleaned;
    }

    private BattleMobData ConvertMobDataToBattleMobData(MobData src, int depth = 0)
    {
        if (src == null || depth > 2) return null;

        BattleMobData data = ScriptableObject.CreateInstance<BattleMobData>();
        data.mobName = string.IsNullOrWhiteSpace(src.MobName) ? src.name : src.MobName;
        data.maxHP = Mathf.Max(1, Mathf.RoundToInt(src.MaxHP));
        data.contactDamage = Mathf.Max(1, Mathf.RoundToInt(src.AttackDamage));
        data.sanityDamagePerHit = Mathf.RoundToInt(Mathf.Abs(src.SanityDamagePerHit));
        data.sanityRewardOnDefeat = Mathf.RoundToInt(src.SanityRewardOnDefeat);
        data.enemySprite = src.Sprite != null ? src.Sprite : (currentMobData != null ? currentMobData.enemySprite : null);
        data.enemyScale = src.Category == MobCategory.Boss ? new Vector2(1.3f, 1.3f) : Vector2.one;
        data.isBoss = src.Category == MobCategory.Boss;

        string idKey = $"{src.MobId} {src.MobName}".ToLowerInvariant();
        if (idKey.Contains("abomination") || idKey.Contains("phase2"))
            data.patternMode = EnemyAttackPatternMode.UmbralAbominationPhase2;
        else if (idKey.Contains("keeper") || src.Category == MobCategory.Boss)
            data.patternMode = EnemyAttackPatternMode.TheKeeperPhase1;
        else if (idKey.Contains("nightwalker") || idKey.Contains("night_walker"))
            data.patternMode = EnemyAttackPatternMode.NightWalkerPatterns;
        else if (idKey.Contains("lurkweaver") || idKey.Contains("lurk_weaver") || src.Category == MobCategory.Sanity)
            data.patternMode = EnemyAttackPatternMode.LurkWeaverPatterns;
        else if (idKey.Contains("hound"))
            data.patternMode = EnemyAttackPatternMode.HoundPackAndTimeStop;
        else if (idKey.Contains("bee") || idKey.Contains("servant"))
            data.patternMode = EnemyAttackPatternMode.BurstAndSideOnly;
        else if (idKey.Contains("rabbit"))
            data.patternMode = EnemyAttackPatternMode.RammingOnly;
        else
            data.patternMode = EnemyAttackPatternMode.Both;

        if (src.NextPhaseMobData != null && src.NextPhaseMobData != src)
        {
            data.nextPhaseMobData = ConvertMobDataToBattleMobData(src.NextPhaseMobData, depth + 1);
        }

        return data;
    }

    // --- ENVIRONMENT STAGE ---
    public void ApplyEnvironment(BattleEnvironment env)
    {
        currentEnvironment = env;
        if (arenaBackgroundRenderer == null) return;

        switch (env)
        {
            case BattleEnvironment.Grassy:
                arenaBackgroundRenderer.sprite = grassyBgSprite;
                arenaBackgroundRenderer.color = grassyBgSprite != null ? Color.white : new Color(0.29f, 0.46f, 0.28f);
                break;
            case BattleEnvironment.Void:
                arenaBackgroundRenderer.sprite = voidBgSprite;
                arenaBackgroundRenderer.color = voidBgSprite != null ? Color.white : new Color(0.17f, 0.13f, 0.23f);
                break;
            case BattleEnvironment.Ocean:
                arenaBackgroundRenderer.sprite = oceanBgSprite;
                arenaBackgroundRenderer.color = oceanBgSprite != null ? Color.white : new Color(0.15f, 0.33f, 0.45f);
                break;
        }
    }

    public void CycleEnvironment()
    {
        BattleEnvironment next = currentEnvironment switch
        {
            BattleEnvironment.Grassy => BattleEnvironment.Void,
            BattleEnvironment.Void => BattleEnvironment.Ocean,
            _ => BattleEnvironment.Grassy
        };
        ApplyEnvironment(next);
        SetStageText($"Environment changed to: {next}");
    }

    // --- BOSS DIALOGUE BUBBLE ---
    public void ShowBossDialogue(string line, float duration = 3.2f)
    {
        if (bossDialogueBox == null || bossDialogueText == null || string.IsNullOrWhiteSpace(line)) return;

        if (bossDialogueCoroutine != null) StopCoroutine(bossDialogueCoroutine);
        bossDialogueCoroutine = StartCoroutine(BossDialogueRoutine(line, duration));
    }

    private IEnumerator BossDialogueRoutine(string line, float duration)
    {
        bossDialogueBox.SetActive(true);
        bossDialogueText.text = line;
        yield return new WaitForSecondsRealtime(duration);
        bossDialogueBox.SetActive(false);
        bossDialogueCoroutine = null;
    }

    // --- ENCOUNTER & TURN FLOW ---
    public void LoadEncounter(BattleMobData mobData)
    {
        currentMobData = mobData;
        if (mobData.overrideEnvironment) ApplyEnvironment(mobData.battleEnvironment);

        if (enemyController != null) enemyController.SetupMob(mobData);
        if (playerHeart != null) playerHeart.ResetForNewBattle();

        if (bgmAudioSource != null && mobData.battleBGM != null)
        {
            bgmAudioSource.clip = mobData.battleBGM;
            bgmAudioSource.loop = true;
            bgmAudioSource.Play();
        }
        else if (BattleAudioManager.Instance != null)
        {
            AudioClip selectedBgm = mobData.patternMode switch
            {
                EnemyAttackPatternMode.UmbralAbominationPhase2 => BattleAudioManager.Instance.bgmBossPhase2,
                EnemyAttackPatternMode.TheKeeperPhase1 => BattleAudioManager.Instance.bgmBossPhase1,
                EnemyAttackPatternMode.LurkWeaverPatterns or EnemyAttackPatternMode.NightWalkerPatterns => BattleAudioManager.Instance.bgmSanityBattle,
                _ => mobData.isBoss ? BattleAudioManager.Instance.bgmBossPhase1 : BattleAudioManager.Instance.bgmNormalBattle
            };

            if (selectedBgm != null)
            {
                BattleAudioManager.Instance.PlayBattleBGM(selectedBgm);
            }
        }
        UpdateUI();
        StartPlayerTurn();

        if (mobData.hasBossDialogue && !string.IsNullOrWhiteSpace(mobData.battleStartDialogue))
        {
            ShowBossDialogue(mobData.battleStartDialogue, 3.5f);
        }
    }

    public void StartPlayerTurn()
    {
        currentState = BattleState.PlayerTurn;
        if (turnBarrier != null) turnBarrier.SetActive(true);

        if (enemyController != null) enemyController.StopAttackPattern();
        if (playerHeart != null)
        {
            playerHeart.ResetPosition();
            playerHeart.gameObject.SetActive(true);
        }

        ShowMainActionButtons();
        string mobName = currentMobData != null ? currentMobData.mobName : "Enemy";
        if (stageActionText != null) stageActionText.text = $"{mobName} stands before you.";
    }

    public void ShowMainActionButtons()
    {
        if (currentState != BattleState.PlayerTurn) return;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(true);
        if (skillsSubPanel != null) skillsSubPanel.SetActive(false);
        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);
        if (stageInfoBox != null) stageInfoBox.SetActive(false);
    }

    public void OnFightTabButton()
    {
        if (currentState != BattleState.PlayerTurn) return;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (skillsSubPanel != null) skillsSubPanel.SetActive(true);
        if (stageInfoBox != null) stageInfoBox.SetActive(true);
        RefreshSkillLockStates();
        SetStageText("Select an Attack Skill (click [!] for DMG & Sanity cost).");
    }

    public void OnItemsTabButton()
    {
        if (currentState != BattleState.PlayerTurn) return;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (itemsSubPanel != null) itemsSubPanel.SetActive(true);
        if (stageInfoBox != null) stageInfoBox.SetActive(true);
        RefreshBattleItemButtons();
        SetStageText("Select an Item from your Inventory (click [!] for details).");
    }

    private void RefreshBattleItemButtons()
    {
        if (itemsSubPanel == null) return;

        int honeyCount = GetInventoryItemCount(honeyItemData, "honey");
        int morselCount = GetInventoryItemCount(morselItemData, "morsel");

        Button[] buttons = itemsSubPanel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;

            string btnName = btn.gameObject.name.ToLowerInvariant();
            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            string labelText = label != null ? label.text.ToLowerInvariant() : string.Empty;

            bool isInfoBtn = btnName.Contains("info") || btnName.Contains("detail") ||
                             (label != null && (label.text.Trim() == "!" || label.text.Trim() == "[!]"));
            if (isInfoBtn) continue;

            if (btnName.Contains("honey") || labelText.Contains("honey"))
            {
                btn.interactable = honeyCount > 0;
                if (label != null) label.text = $"Honey (x{honeyCount})";
            }
            else if (btnName.Contains("morsel") || labelText.Contains("morsel"))
            {
                btn.interactable = morselCount > 0;
                if (label != null) label.text = $"Morsel (x{morselCount})";
            }
        }
    }

    private int GetInventoryItemCount(ItemData explicitItem, string fallbackKeyword)
    {
        if (playerInventory == null || playerInventory.Items == null) return 0;

        int total = 0;
        IReadOnlyList<InventorySlot> slots = playerInventory.Items;
        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlot slot = slots[i];
            if (slot == null || slot.Item == null || slot.Quantity <= 0) continue;

            if (explicitItem != null)
            {
                if (slot.Item == explicitItem) total += slot.Quantity;
            }
            else if (!string.IsNullOrEmpty(slot.Item.ItemName) &&
                     slot.Item.ItemName.IndexOf(fallbackKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                total += slot.Quantity;
            }
        }
        return total;
    }

    private bool TryConsumeInventoryItem(ItemData explicitItem, string fallbackKeyword)
    {
        if (playerInventory == null || playerInventory.Items == null) return false;

        IReadOnlyList<InventorySlot> slots = playerInventory.Items;
        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlot slot = slots[i];
            if (slot == null || slot.Item == null || slot.Quantity <= 0) continue;

            bool isMatch = explicitItem != null
                ? slot.Item == explicitItem
                : (!string.IsNullOrEmpty(slot.Item.ItemName) &&
                   slot.Item.ItemName.IndexOf(fallbackKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0);

            if (isMatch)
            {
                return playerInventory.RemoveItem(slot.Item, 1);
            }
        }
        return false;
    }

    public void RefreshSkillLockStates()
    {
        ConfigureSkillButton(attackSkillButton, null, "Basic Attack", 0);
        ConfigureSkillButton(shadowStrikeButton, shadowStrikeLabel, "Shadow Strike", 5);
        ConfigureSkillButton(deliriumButton, deliriumLabel, "Delirium", 15);
        ConfigureSkillButton(tumorButton, tumorLabel, "Tumor", 25);
    }

    private void ConfigureSkillButton(Button btn, TMP_Text label, string skillName, int reqLevel)
    {
        if (btn == null) return;
        bool unlocked = playerLevel >= reqLevel;
        btn.interactable = unlocked;
        if (label != null)
        {
            label.text = unlocked ? skillName : $"[LOCKED Lv.{reqLevel}]";
        }
    }

    // --- 4 ATTACK SKILLS ---
    public void UseAttackBasic() => ExecuteAttackSkill("Basic Attack", 5, 0, 0);
    public void UseShadowStrike() => ExecuteAttackSkill("Shadow Strike", 20, 10, 5);
    public void UseDelirium() => ExecuteAttackSkill("Delirium", 40, 15, 15);
    public void UseTumor() => ExecuteAttackSkill("Tumor", 100, 20, 25);

    private void ExecuteAttackSkill(string skillName, int baseDmg, int sanityCost, int unlockLevel)
    {
        if (isExecutingSkill || currentState != BattleState.PlayerTurn || playerLevel < unlockLevel) return;

        if (CurrentSanity < sanityCost)
        {
            SetStageText($"Not enough Sanity for {skillName}! (Need {sanityCost})");
            return;
        }

        if (playerAttribute != null && sanityCost > 0)
        {
            playerAttribute.ModifySanity(-sanityCost);
        }

        if (skillsSubPanel != null) skillsSubPanel.SetActive(false);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        UpdateUI();

        float effectiveAtk = weaponAtk > 0 ? weaponAtk : (playerAttribute != null ? playerAttribute.WeaponAttackBonus : 0f);
        float effectiveMult = !Mathf.Approximately(skillMultiplier, 1.0f)
            ? skillMultiplier
            : (playerAttribute != null ? playerAttribute.SkillMultiplier : 1.0f);

        int totalDamage = Mathf.RoundToInt((baseDmg + effectiveAtk) * effectiveMult);
        bool isDelirium = skillName.Equals("Delirium", System.StringComparison.OrdinalIgnoreCase);
        int damagePerHit = isDelirium ? Mathf.Max(1, Mathf.RoundToInt(totalDamage / 4f)) : totalDamage;
        int accumulatedDamage = 0;

        SkillVFXController vfx = FindFirstObjectByType<SkillVFXController>();
        if (vfx != null)
        {
            isExecutingSkill = true;
            SetStageText($"Casting {skillName}...");

            vfx.PlaySkillVFX(
                skillName,
                onHitCallback: (hitIndex) =>
                {
                    if (enemyController != null)
                    {
                        enemyController.TakeDamage(damagePerHit);
                        accumulatedDamage += damagePerHit;

                        Vector3 popupOffset = isDelirium
                            ? new Vector3(0.4f + (hitIndex * 0.25f), 0.2f + (hitIndex % 2 * 0.2f), 0f)
                            : new Vector3(0.8f, 0.2f, 0f);

                        SpawnFloatingDamage(
                            enemyController.transform.position + popupOffset,
                            $"-{damagePerHit}",
                            new Color(1f, 0.85f, 0.2f)
                        );
                    }
                    UpdateUI();
                },
                onComplete: () =>
                {
                    isExecutingSkill = false;
                    FinishPlayerAttackTurn(skillName, accumulatedDamage > 0 ? accumulatedDamage : totalDamage);
                }
            );
        }
        else
        {
            if (enemyController != null)
            {
                enemyController.TakeDamage(totalDamage);
                SpawnFloatingDamage(enemyController.transform.position + new Vector3(0.8f, 0.2f, 0f), $"-{totalDamage}", new Color(1f, 0.85f, 0.2f));
            }
            UpdateUI();
            FinishPlayerAttackTurn(skillName, totalDamage);
        }
    }

    private void FinishPlayerAttackTurn(string skillName, int finalDamage)
    {
        if (enemyController != null && enemyController.currentHP <= 0)
        {
            if (currentMobData != null && currentMobData.nextPhaseMobData != null)
            {
                StartCoroutine(PhaseTransitionRoutine(currentMobData.nextPhaseMobData));
            }
            else
            {
                StartCoroutine(WinBattleRoutine(skillName, finalDamage));
            }
        }
        else
        {
            StartCoroutine(StartEnemyTurnRoutine($"Used {skillName}!", false));
        }
    }

    // --- 2 CONSUMABLE ITEMS (HARUS ADA DI PLAYER INVENTORY) ---
    public void UseItemHoney()
    {
        if (currentState != BattleState.PlayerTurn) return;

        if (!TryConsumeInventoryItem(honeyItemData, "honey"))
        {
            SetStageText("You don't have any Honey! Defeat Bees to collect some.");
            RefreshBattleItemButtons();
            return;
        }

        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);

        if (playerAttribute != null)
        {
            playerAttribute.ModifyHP(2f);
            playerAttribute.ModifySanity(10f);
        }

        if (playerHeart != null)
            SpawnFloatingDamage(playerHeart.transform.position + Vector3.up * 0.6f, "+2 HP", Color.green);
        UpdateUI();

        StartCoroutine(StartEnemyTurnRoutine("Ate Honey! Restored HP & Sanity.", true));
    }

    public void UseItemMorsel()
    {
        if (currentState != BattleState.PlayerTurn) return;

        if (!TryConsumeInventoryItem(morselItemData, "morsel"))
        {
            SetStageText("You don't have any Morsel! Defeat Rabbits to collect some.");
            RefreshBattleItemButtons();
            return;
        }

        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);

        if (playerAttribute != null)
        {
            playerAttribute.ModifyHP(20f);
            playerAttribute.ModifySanity(-2f);
        }

        if (playerHeart != null)
            SpawnFloatingDamage(playerHeart.transform.position + Vector3.up * 0.6f, "+20 HP", Color.green);
        UpdateUI();

        StartCoroutine(StartEnemyTurnRoutine("Ate Morsel! +20 HP, -2 Sanity.", true));
    }

    public void ShowInfoDetail(string info) => SetStageText(info);

    public void ShowEquippedAccessoryDetail()
    {
        string detail = equippedAccessory switch
        {
            AccessoryType.RabbitsFoot => "Rabbit's Foot: +10% Drop, 10% Def | [X]: +50% Speed (0 Sanity)",
            AccessoryType.NightPlate => "Night Plate: 70% Def, -0.1 Sanity/s | [X]: Phase 5s (50 Sanity)",
            AccessoryType.TentacleScarf => "Tentacle Scarf: 50% Def, -0.1 Sanity/s | [X]: Erase Bullets (65 Sanity)",
            AccessoryType.WatchAmacallit => "Watch-amacallit: 70% Def | [X]: Time Stop 5s (50 Sanity)",
            _ => "No Accessory equipped."
        };
        SetStageText(detail);
    }

    public bool TryActivateAccessoryAbility(PlayerHeartController heart)
    {
        if (currentState != BattleState.EnemyTurn || equippedAccessory == AccessoryType.None) return false;

        int cost = equippedAccessory switch
        {
            AccessoryType.RabbitsFoot => 0,
            AccessoryType.NightPlate => 50,
            AccessoryType.TentacleScarf => 65,
            AccessoryType.WatchAmacallit => 50,
            _ => 0
        };

        if (CurrentSanity < cost) return false;

        if (playerAttribute != null && cost > 0)
        {
            playerAttribute.ModifySanity(-cost);
        }
        UpdateUI();

        switch (equippedAccessory)
        {
            case AccessoryType.RabbitsFoot: heart.ActivateSpeedBoost(1.5f, 5f); break;
            case AccessoryType.NightPlate: heart.ActivatePhaseShield(5f); break;
            case AccessoryType.TentacleScarf: heart.EraseNearbyBullets(4.5f); break;
            case AccessoryType.WatchAmacallit: StartCoroutine(TimeStopRoutine(5f)); break;
        }
        return true;
    }

    private IEnumerator TimeStopRoutine(float duration)
    {
        Time.timeScale = 0.15f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
    }

    public void EquipStick() { equippedWeaponName = "Stick"; weaponAtk = 0; skillMultiplier = 1.0f; UpdateUI(); }
    public void EquipKnife() { equippedWeaponName = "Knife"; weaponAtk = 2; skillMultiplier = 1.2f; UpdateUI(); }
    public void EquipDarkSword() { equippedWeaponName = "Dark Sword"; weaponAtk = 10; skillMultiplier = 1.5f; UpdateUI(); }

    public void OnRunButton()
    {
        if (currentState != BattleState.PlayerTurn || isReturningToSurvival) return;

        if (currentMobData != null && currentMobData.isBoss)
        {
            StartCoroutine(StartEnemyTurnRoutine($"There is no escaping {currentMobData.mobName}!", false));
            return;
        }

        float hpRatio = MaxHP > 0f ? CurrentHP / MaxHP : 1f;
        if (Random.value <= hpRatio)
        {
            StartCoroutine(FleeBattleRoutine());
        }
        else
        {
            StartCoroutine(StartEnemyTurnRoutine("Failed to escape!", false));
        }
    }

    private IEnumerator FleeBattleRoutine()
    {
        currentState = BattleState.Won;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        SetStageText("Got away safely!");

        yield return StartCoroutine(PreloadAndReturnToSurvival(BattleResult.Flee, 0.55f));
    }

    private IEnumerator StartEnemyTurnRoutine(string feedbackMessage, bool triggeredByItem)
    {
        currentState = BattleState.EnemyTurn;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);

        if (stageInfoBox != null) stageInfoBox.SetActive(true);
        if (stageActionText != null) stageActionText.text = feedbackMessage;

        if (currentMobData != null && currentMobData.hasBossDialogue)
        {
            if (triggeredByItem && !string.IsNullOrWhiteSpace(currentMobData.playerUsedItemDialogue))
            {
                ShowBossDialogue(currentMobData.playerUsedItemDialogue, 3.3f);
            }
            else if (currentMobData.preEnemyTurnDialogues != null && currentMobData.preEnemyTurnDialogues.Count > 0)
            {
                string randomLine = currentMobData.preEnemyTurnDialogues[Random.Range(0, currentMobData.preEnemyTurnDialogues.Count)];
                ShowBossDialogue(randomLine, 3.3f);
            }
        }

        yield return new WaitForSeconds(0.95f);

        if (turnBarrier != null) turnBarrier.SetActive(false);
        if (stageInfoBox != null) stageInfoBox.SetActive(false);

        AccessoryAbilityController acc = FindFirstObjectByType<AccessoryAbilityController>();

        if (enemyController != null && playerHeart != null)
        {
            enemyController.StartAttackPattern(playerHeart.transform);
            if (acc != null) acc.isEnemyTurnActive = true;
        }

        yield return new WaitForSeconds(enemyTurnDuration);

        if (acc != null) acc.OnEnemyTurnEnded();

        if (currentState == BattleState.EnemyTurn)
        {
            StartPlayerTurn();
        }
    }

    // --- TRANSISI PHASE 1 -> PHASE 2 ---
    private IEnumerator PhaseTransitionRoutine(BattleMobData nextPhaseData)
    {
        currentState = BattleState.PhaseTransition;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (skillsSubPanel != null) skillsSubPanel.SetActive(false);
        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);

        BattleMobData phase1Data = currentMobData;
        string oldName = phase1Data != null ? phase1Data.mobName : "Boss";
        SetStageText($"{oldName} falls... The Void Throne trembles!");

        if (phase1Data != null && phase1Data.hasBossDialogue && !string.IsNullOrWhiteSpace(phase1Data.phaseTransitionDialogue))
        {
            ShowBossDialogue(phase1Data.phaseTransitionDialogue, 2.6f);
        }

        if (enemyController != null)
        {
            yield return StartCoroutine(enemyController.PlayDefeatEffect());
        }

        yield return new WaitForSeconds(0.8f);

        if (phase1Data != null && phase1Data.hasBossDialogue)
        {
            nextPhaseData.hasBossDialogue = true;
            if (string.IsNullOrWhiteSpace(nextPhaseData.battleStartDialogue))
                nextPhaseData.battleStartDialogue = phase1Data.battleStartDialogue;

            if ((nextPhaseData.preEnemyTurnDialogues == null || nextPhaseData.preEnemyTurnDialogues.Count == 0) &&
                phase1Data.preEnemyTurnDialogues != null)
            {
                nextPhaseData.preEnemyTurnDialogues = new List<string>(phase1Data.preEnemyTurnDialogues);
            }

            if (string.IsNullOrWhiteSpace(nextPhaseData.playerUsedItemDialogue))
                nextPhaseData.playerUsedItemDialogue = phase1Data.playerUsedItemDialogue;
        }

        currentMobData = nextPhaseData;
        if (enemyController != null) enemyController.SetupMob(nextPhaseData);

        if (bgmAudioSource != null && nextPhaseData.battleBGM != null)
        {
            bgmAudioSource.clip = nextPhaseData.battleBGM;
            bgmAudioSource.loop = true;
            bgmAudioSource.Play();
        }

        SetStageText($"PHASE 2: {nextPhaseData.mobName} awakens!");
        yield return new WaitForSeconds(1.6f);

        StartPlayerTurn();
    }

    public void DamagePlayerFromCurrentEnemy()
    {
        if (currentState != BattleState.EnemyTurn) return;

        int rawDmg = currentMobData != null ? currentMobData.contactDamage : 40;
        int sanityDmg = currentMobData != null ? currentMobData.sanityDamagePerHit : 0;

        float reduction = equippedAccessory switch
        {
            AccessoryType.RabbitsFoot => 0.10f,
            AccessoryType.NightPlate => 0.70f,
            AccessoryType.TentacleScarf => 0.50f,
            AccessoryType.WatchAmacallit => 0.70f,
            _ => 0f
        };

        int finalDamage = Mathf.RoundToInt(rawDmg * (1f - reduction));

        if (playerAttribute != null)
        {
            playerAttribute.ModifyHP(-finalDamage);
            if (sanityDmg > 0) playerAttribute.ModifySanity(-sanityDmg);
        }

        if (playerHeart != null)
            SpawnFloatingDamage(playerHeart.transform.position + Vector3.up * 0.6f, $"-{finalDamage}", Color.red);
        UpdateUI();

        CheckPlayerDefeat();
    }

    public void CheckPlayerDefeat()
    {
        if (currentState == BattleState.Lost || CurrentHP > 0f || isReturningToSurvival) return;
        StartCoroutine(LoseBattleRoutine());
    }

    private IEnumerator LoseBattleRoutine()
    {
        currentState = BattleState.Lost;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (enemyController != null) enemyController.StopAttackPattern();
        if (playerHeart != null) playerHeart.gameObject.SetActive(false);

        SetStageText("You collapsed... Returning to start.");
        ResetAllGameProgress();

        string targetScene = string.IsNullOrWhiteSpace(gameStartSceneName) ? survivalSceneName : gameStartSceneName;
        yield return StartCoroutine(PreloadAndReturnToScene(targetScene, BattleResult.None, 0.9f));
    }
    public void ResetAllGameProgress()
    {
        WeaponData savedWeapon = null;

        if (playerInventory != null)
        {
            savedWeapon = playerInventory.EquippedWeapon;
            if (savedWeapon == null && playerInventory.Items != null)
            {
                for (int i = 0; i < playerInventory.Items.Count; i++)
                {
                    InventorySlot slot = playerInventory.Items[i];
                    if (slot != null && slot.Item is WeaponData w)
                    {
                        savedWeapon = w;
                        break;
                    }
                }
            }

            playerInventory.ClearInventory();

            if (savedWeapon != null)
            {
                playerInventory.AddItem(savedWeapon, 1);
                playerInventory.EquipWeapon(savedWeapon);
            }
        }

        if (playerAttribute != null)
        {
            playerAttribute.ResetProgress();
            playerAttribute.UpdateEquipmentStats(savedWeapon, null);
        }

        if (battleContext != null)
        {
            battleContext.ClearContext();
        }

        if (savedWeapon != null)
        {
            equippedWeaponName = savedWeapon.ItemName;
            weaponAtk = Mathf.RoundToInt(savedWeapon.AttackBonus);
            skillMultiplier = savedWeapon.SkillMultiplier;
        }
        else
        {
            equippedWeaponName = "Stick";
            weaponAtk = 0;
            skillMultiplier = 1.0f;
        }

        equippedAccessory = AccessoryType.None;
    }

    private IEnumerator WinBattleRoutine(string finishingSkill, int dmg)
    {
        currentState = BattleState.Won;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);

        string mobName = currentMobData != null ? currentMobData.mobName : "Enemy";
        SetStageText($"{mobName} defeated!");

        AsyncOperation preloadOp = SceneManager.LoadSceneAsync(survivalSceneName);
        if (preloadOp != null) preloadOp.allowSceneActivation = false;

        if (enemyController != null)
            yield return StartCoroutine(enemyController.PlayDefeatEffect());

        int sanityReward = currentMobData != null ? currentMobData.sanityRewardOnDefeat : 0;
        if (sanityReward > 0 && playerAttribute != null)
        {
            playerAttribute.ModifySanity(sanityReward);
            UpdateUI();
        }

        int xpPreview = 0;
        if (battleContext != null && battleContext.ActiveMob != null)
        {
            MobData mob = battleContext.ActiveMob;
            xpPreview = PlayerAttribute.CalculateMobXPDrop(mob.MaxHP, mob.AttackDamage, mob.SanityDamagePerHit);
        }

        string sanityTextReward = sanityReward > 0 ? $" (+{sanityReward} Sanity)" : "";
        string xpTextReward = xpPreview > 0 ? $" (+{xpPreview} XP)" : "";
        SetStageText($"Victory!{sanityTextReward}{xpTextReward}");

        yield return new WaitForSecondsRealtime(0.85f);

        isReturningToSurvival = true;
        Time.timeScale = 1f;
        if (battleContext != null) battleContext.LastResult = BattleResult.Win;

        if (preloadOp != null)
            preloadOp.allowSceneActivation = true;
        else
            SceneManager.LoadScene(survivalSceneName);
    }

    private IEnumerator PreloadAndReturnToSurvival(BattleResult result, float minDisplayTime)
    {
       yield return StartCoroutine(PreloadAndReturnToScene(survivalSceneName, result, minDisplayTime));
    }
    private IEnumerator PreloadAndReturnToScene(string sceneName, BattleResult result, float minDisplayTime)
    {
        isReturningToSurvival = true;
        AsyncOperation preloadOp = SceneManager.LoadSceneAsync(sceneName);
        if (preloadOp != null) preloadOp.allowSceneActivation = false;

        yield return new WaitForSecondsRealtime(minDisplayTime);

        Time.timeScale = 1f;
        if (battleContext != null)
        {
            if (result == BattleResult.None)
                battleContext.ClearContext();
            else
                battleContext.LastResult = result;
        }

        if (preloadOp != null)
            preloadOp.allowSceneActivation = true;
        else
            SceneManager.LoadScene(sceneName);
    }

    public void SpawnFloatingDamage(Vector3 worldPos, string text, Color color)
    {
        if (floatingDamagePrefab == null) return;
        FloatingDamageText popup = Instantiate(floatingDamagePrefab, worldPos, Quaternion.identity);
        popup.Setup(text, color);
    }

    private void SetStageText(string msg)
    {
        if (stageInfoBox != null &&
            currentState != BattleState.EnemyTurn &&
            (actionButtonsGroup == null || !actionButtonsGroup.activeSelf))
        {
            stageInfoBox.SetActive(true);
        }
        if (stageActionText != null) stageActionText.text = msg;
    }

    public void UpdateUI()
    {
        if (accessoryIndicatorText != null)
            accessoryIndicatorText.text = $"Accessory: {equippedAccessory}";

        if (weaponIndicatorText != null)
            weaponIndicatorText.text = $"Weapon: {equippedWeaponName} (+{weaponAtk} Atk)";
    }
}