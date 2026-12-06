using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum BattleState { PlayerTurn, EnemyTurn, PhaseTransition, Won, Lost }
public enum BattleEnvironment { Grassy, Void, Ocean }
public enum AccessoryType { None, RabbitsFoot, NightPlate, TentacleScarf, WatchAmacallit }

public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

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

    [Header("Player Stats")]
    public int playerLevel = 1;
    public int playerMaxHP = 100;
    public int playerHP = 100;
    public int playerMaxSanity = 100;
    public int playerSanity = 100;

    [Header("Equipped Gear")]
    public string equippedWeaponName = "Stick";
    public int weaponAtk = 0;
    public float skillMultiplier = 1.0f;
    public AccessoryType equippedAccessory = AccessoryType.NightPlate;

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

    [Header("UI Sidebar Kanan")]
    public Slider hpBar;
    public TMP_Text hpText;
    public Slider sanityBar;
    public TMP_Text sanityText;
    public TMP_Text accessoryIndicatorText;
    public TMP_Text weaponIndicatorText;

    [Header("Scene & Floating Damage")]
    public GameObject battleBoxGroup;
    public GameObject turnBarrier;
    public PlayerHeartController playerHeart;
    public FloatingDamageText floatingDamagePrefab;

    private float sanityDrainAccumulator = 0f;
    private Coroutine bossDialogueCoroutine;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (battleBoxGroup != null) battleBoxGroup.SetActive(true);
        if (bossDialogueBox != null) bossDialogueBox.SetActive(false);
        ApplyEnvironment(currentEnvironment);

        if (currentMobData != null)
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
           (equippedAccessory == AccessoryType.NightPlate || equippedAccessory == AccessoryType.TentacleScarf))
        {
            sanityDrainAccumulator += 0.1f * Time.deltaTime;
            if (sanityDrainAccumulator >= 1f)
            {
                int drain = Mathf.FloorToInt(sanityDrainAccumulator);
                sanityDrainAccumulator -= drain;
                playerSanity = Mathf.Max(0, playerSanity - drain);
                UpdateUI();
            }
        }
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

        UpdateUI();
        StartPlayerTurn();

        // Trigger dialog pembuka boss di awal pertarungan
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
        SetStageText("Select an Item (click [!] for HP & Sanity recovery).");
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
        if (currentState != BattleState.PlayerTurn || playerLevel < unlockLevel) return;

        if (playerSanity < sanityCost)
        {
            SetStageText($"Not enough Sanity for {skillName}! (Need {sanityCost})");
            return;
        }

        playerSanity -= sanityCost;
        if (skillsSubPanel != null) skillsSubPanel.SetActive(false);

        int totalDamage = Mathf.RoundToInt((baseDmg + weaponAtk) * skillMultiplier);
        if (enemyController != null)
        {
            enemyController.TakeDamage(totalDamage);
            SpawnFloatingDamage(enemyController.transform.position + new Vector3(0.8f, 0.2f, 0f), $"-{totalDamage}", new Color(1f, 0.85f, 0.2f));
        }

        UpdateUI();

        if (enemyController != null && enemyController.currentHP <= 0)
        {
            // Cek apakah boss memiliki Phase 2!
            if (currentMobData != null && currentMobData.nextPhaseMobData != null)
            {
                StartCoroutine(PhaseTransitionRoutine(currentMobData.nextPhaseMobData));
            }
            else
            {
                StartCoroutine(WinBattleRoutine(skillName, totalDamage));
            }
        }
        else
        {
            StartCoroutine(StartEnemyTurnRoutine($"Used {skillName}!", false));
        }
    }

    // --- 2 ITEMS ---
    public void UseItemHoney()
    {
        if (currentState != BattleState.PlayerTurn) return;
        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);

        playerHP = Mathf.Min(playerMaxHP, playerHP + 2);
        playerSanity = Mathf.Min(playerMaxSanity, playerSanity + 10);
        if (playerHeart != null)
            SpawnFloatingDamage(playerHeart.transform.position + Vector3.up * 0.6f, "+2 HP", Color.green);
        UpdateUI();

        StartCoroutine(StartEnemyTurnRoutine("Ate Honey! Restored HP & Sanity.", true));
    }

    public void UseItemMorsel()
    {
        if (currentState != BattleState.PlayerTurn) return;
        if (itemsSubPanel != null) itemsSubPanel.SetActive(false);

        playerHP = Mathf.Min(playerMaxHP, playerHP + 20);
        playerSanity = Mathf.Max(0, playerSanity - 2);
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

        if (playerSanity < cost) return false;

        playerSanity -= cost;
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
        if (currentState != BattleState.PlayerTurn) return;

        if (currentMobData != null && currentMobData.isBoss)
        {
            StartCoroutine(StartEnemyTurnRoutine($"There is no escaping {currentMobData.mobName}!", false));
            return;
        }

        float hpRatio = (float)playerHP / playerMaxHP;
        if (Random.value <= hpRatio)
        {
            if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
            SetStageText("Got away safely!");
            currentState = BattleState.Won;
        }
        else
        {
            StartCoroutine(StartEnemyTurnRoutine("Failed to escape!", false));
        }
    }

    private IEnumerator StartEnemyTurnRoutine(string feedbackMessage, bool triggeredByItem)
    {
        currentState = BattleState.EnemyTurn;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);

        if (stageInfoBox != null) stageInfoBox.SetActive(true);
        if (stageActionText != null) stageActionText.text = feedbackMessage;

        // Trigger dialog boss sebelum giliran musuh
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

        // Sembunyikan StageInfoBox saat Bullet Hell berlangsung
        if (turnBarrier != null) turnBarrier.SetActive(false);
        if (stageInfoBox != null) stageInfoBox.SetActive(false);

        if (enemyController != null && playerHeart != null)
            enemyController.StartAttackPattern(playerHeart.transform);

        yield return new WaitForSeconds(enemyTurnDuration);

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

        // Wariskan dialog Phase 1 ke Phase 2 jika Phase 2 belum diisi dialog sendiri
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

        // Muat data Phase 2 (Umbral Abomination)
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
        playerHP = Mathf.Max(0, playerHP - finalDamage);
        playerSanity = Mathf.Max(0, playerSanity - sanityDmg);

        if (playerHeart != null)
            SpawnFloatingDamage(playerHeart.transform.position + Vector3.up * 0.6f, $"-{finalDamage}", Color.red);
        UpdateUI();

        if (playerHP <= 0)
        {
            currentState = BattleState.Lost;
            if (enemyController != null) enemyController.StopAttackPattern();
            if (playerHeart != null) playerHeart.gameObject.SetActive(false);
            SetStageText("You collapsed... Game Over.");
        }
    }

    private IEnumerator WinBattleRoutine(string finishingSkill, int dmg)
    {
        currentState = BattleState.Won;
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        string mobName = currentMobData != null ? currentMobData.mobName : "Enemy";
        SetStageText($"{mobName} defeated!");

        if (enemyController != null)
            yield return StartCoroutine(enemyController.PlayDefeatEffect());

        int sanityReward = currentMobData != null ? currentMobData.sanityRewardOnDefeat : 0;
        if (sanityReward > 0)
        {
            playerSanity = Mathf.Min(playerMaxSanity, playerSanity + sanityReward);
            UpdateUI();
        }

        float bonusDropChance = (equippedAccessory == AccessoryType.RabbitsFoot) ? 10f : 0f;
        List<string> droppedList = new List<string>();
        if (currentMobData != null)
        {
            foreach (MobDropItem drop in currentMobData.dropTable)
            {
                if (Random.Range(0f, 100f) <= (drop.dropChancePercent + bonusDropChance))
                {
                    int qty = Random.Range(drop.minAmount, drop.maxAmount + 1);
                    droppedList.Add($"{qty}x {drop.itemName}");
                }
            }
        }

        string sanityTextReward = sanityReward > 0 ? $" (+{sanityReward} Sanity)" : "";
        SetStageText(droppedList.Count > 0
            ? $"Victory!{sanityTextReward} Drop: {string.Join(", ", droppedList)}"
            : $"Victory!{sanityTextReward} {mobName} dropped nothing.");
    }

    private void SpawnFloatingDamage(Vector3 worldPos, string text, Color color)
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

    private void UpdateUI()
    {
        if (hpBar != null) { hpBar.maxValue = playerMaxHP; hpBar.value = playerHP; }
        if (hpText != null) hpText.text = $"HP: {playerHP}/{playerMaxHP}";

        if (sanityBar != null) { sanityBar.maxValue = playerMaxSanity; sanityBar.value = playerSanity; }
        if (sanityText != null) sanityText.text = $"Sanity: {playerSanity}/{playerMaxSanity}";

        if (accessoryIndicatorText != null)
            accessoryIndicatorText.text = $"Accessory: {equippedAccessory}";

        if (weaponIndicatorText != null)
            weaponIndicatorText.text = $"Weapon: {equippedWeaponName} (+{weaponAtk} Atk)";
    }
}