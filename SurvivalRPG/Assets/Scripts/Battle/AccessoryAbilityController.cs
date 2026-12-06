using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

public class AccessoryAbilityController : MonoBehaviour
{
    [Header("Equipped Gear")]
    public AccessoryType equippedAccessory;
    public bool hasDarkSwordEquipped = false;
    public bool enableDebugSwitchKeysF1ToF4 = true;

    [Header("References")]
    public PlayerHeartController playerHeart;
    public EnemyController enemyController;
    public Sprite coneSlashEffectSprite;

    [Header("Runtime Status (Read-Only)")]
    public bool isEnemyTurnActive = false;
    public bool hasFreeHitShield = false;
    public bool isPhasingBullets = false;
    public bool isTimeStopped = false;
    public float speedMultiplier = 1f;

    private bool usedRabbitsFootThisBattle = false;
    private Vector2 lastMoveDir = Vector2.up;
    private float sanityDrainAccumulator = 0f;

    private bool sanityMemberResolved = false;
    private FieldInfo cachedSanityField;
    private PropertyInfo cachedSanityProp;
    private FieldInfo cachedMaxSanityField;
    private PropertyInfo cachedMaxSanityProp;

    private string NormalizedAccessoryKey =>
        equippedAccessory.ToString().ToLowerInvariant().Replace("_", "").Replace(" ", "");

    public void InitializeBattleAccessory(AccessoryType accessory, bool darkSword)
    {
        equippedAccessory = accessory;
        hasDarkSwordEquipped = darkSword;
        usedRabbitsFootThisBattle = false;
        hasFreeHitShield = NormalizedAccessoryKey.Contains("night");
        isPhasingBullets = false;
        isTimeStopped = false;
        speedMultiplier = 1f;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (enableDebugSwitchKeysF1ToF4)
            {
                if (kb.f1Key.wasPressedThisFrame) EquipAccessoryByKeyword("rabbit");
                if (kb.f2Key.wasPressedThisFrame) EquipAccessoryByKeyword("night");
                if (kb.f3Key.wasPressedThisFrame) EquipAccessoryByKeyword("tentacle");
                if (kb.f4Key.wasPressedThisFrame) EquipAccessoryByKeyword("watch");
            }

            float moveX = 0f;
            float moveY = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveY -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveY += 1f;

            Vector2 input = new Vector2(moveX, moveY);
            if (input.sqrMagnitude > 0.01f) lastMoveDir = input.normalized;

            if (isEnemyTurnActive && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                TryActivateAbility();
            }
        }

        string key = NormalizedAccessoryKey;
        if (isEnemyTurnActive && (key.Contains("night") || key.Contains("tentacle")))
        {
            sanityDrainAccumulator += 0.1f * Time.deltaTime;
            if (sanityDrainAccumulator >= 1f)
            {
                int drain = Mathf.FloorToInt(sanityDrainAccumulator);
                sanityDrainAccumulator -= drain;
                ModifyPlayerSanity(-drain);
            }
        }
    }

    private void EquipAccessoryByKeyword(string keyword)
{
    foreach (AccessoryType val in Enum.GetValues(typeof(AccessoryType)))
    {
        if (val.ToString().ToLowerInvariant().Contains(keyword))
        {
            InitializeBattleAccessory(val, hasDarkSwordEquipped);
            if (BattleManager.Instance != null)
            {
                BattleManager.Instance.equippedAccessory = val;
                BattleManager.Instance.UpdateUI();
            }
            Debug.Log($"[Accessory Test] Equipped: {val}");
            return;
        }
    }
}

    public bool HasNearBulletSlow() => NormalizedAccessoryKey.Contains("watch");

    public float GetDamageReductionRatio()
    {
        string key = NormalizedAccessoryKey;
        if (key.Contains("rabbit")) return 0.10f;
        if (key.Contains("night")) return 0.70f;
        if (key.Contains("tentacle")) return 0.50f;
        if (key.Contains("watch")) return 0.70f;
        return 0f;
    }

    public float GetLootDropBonusMultiplier() => NormalizedAccessoryKey.Contains("rabbit") ? 1.10f : 1.0f;

    public bool TryConsumeFreeHitOrPhase()
    {
        if (isPhasingBullets) return true;
        if (hasFreeHitShield)
        {
            hasFreeHitShield = false;
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxFreeHitBlock);
            return true;
        }
        return false;
    }

    public void TryActivateAbility()
    {
        string key = NormalizedAccessoryKey;

        if (key.Contains("rabbit"))
        {
            if (usedRabbitsFootThisBattle) return;
            usedRabbitsFootThisBattle = true;
            speedMultiplier = 1.5f;
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxAccessoryActivate);
        }
        else if (key.Contains("night"))
        {
            if (!TrySpendSanity(50)) return;
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxAccessoryActivate);
            StartCoroutine(PhaseThroughRoutine(5f));
        }
        else if (key.Contains("tentacle"))
        {
            if (!TrySpendSanity(65)) return;
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxConeErase);
            ExecuteConeBulletErase();
        }
        else if (key.Contains("watch"))
        {
            if (!TrySpendSanity(50)) return;
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxTimeStop);
            StartCoroutine(TimeStopRoutine(5f));
        }
        else if (hasDarkSwordEquipped)
        {
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxConeErase);
            ExecuteConeBulletErase();
        }
    }

    public void OnEnemyTurnEnded()
    {
        isEnemyTurnActive = false;
        speedMultiplier = 1f;
        isPhasingBullets = false;
        isTimeStopped = false;
    }

    private IEnumerator PhaseThroughRoutine(float duration)
    {
        isPhasingBullets = true;
        SpriteRenderer sr = playerHeart != null ? playerHeart.GetComponent<SpriteRenderer>() : null;
        if (sr != null) sr.color = new Color(0.6f, 0.85f, 1f, 0.45f);

        yield return new WaitForSeconds(duration);

        isPhasingBullets = false;
        if (sr != null) sr.color = Color.white;
    }

    private IEnumerator TimeStopRoutine(float duration)
    {
        isTimeStopped = true;
        yield return new WaitForSeconds(duration);
        isTimeStopped = false;
    }

    private void ExecuteConeBulletErase()
    {
        if (playerHeart == null || enemyController == null) return;
        Vector2 origin = playerHeart.transform.position;
        enemyController.EraseBulletsInCone(origin, lastMoveDir, 3.6f, 55f);

        if (coneSlashEffectSprite != null)
        {
            GameObject fx = new GameObject("ConeEraseVFX");
            fx.transform.position = origin + lastMoveDir * 1.1f;
            float angle = Mathf.Atan2(lastMoveDir.y, lastMoveDir.x) * Mathf.Rad2Deg;
            fx.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);

            Vector2 s = coneSlashEffectSprite.bounds.size;
            float maxSide = Mathf.Max(s.x, s.y);
            float norm = maxSide > 0.0001f ? 2.5f / maxSide : 2.5f;
            fx.transform.localScale = new Vector3(norm, norm, 1f);

            SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
            sr.sprite = coneSlashEffectSprite;
            sr.sortingOrder = 15;
            Destroy(fx, 0.25f);
        }
    }

    private void ResolveSanityMembers(object attr)
    {
        if (sanityMemberResolved || attr == null) return;
        sanityMemberResolved = true;

        Type t = attr.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        foreach (FieldInfo f in t.GetFields(flags))
        {
            string lower = f.Name.ToLowerInvariant();
            if (!lower.Contains("sanity")) continue;
            if (lower.Contains("max")) cachedMaxSanityField = f;
            else if (cachedSanityField == null) cachedSanityField = f;
        }

        foreach (PropertyInfo p in t.GetProperties(flags))
        {
            if (!p.CanRead || !p.CanWrite) continue;
            string lower = p.Name.ToLowerInvariant();
            if (!lower.Contains("sanity")) continue;
            if (lower.Contains("max")) cachedMaxSanityProp = p;
            else if (cachedSanityProp == null) cachedSanityProp = p;
        }
    }

    private int GetSanityValue(object attr, bool getMax)
    {
        ResolveSanityMembers(attr);
        object raw = getMax
            ? (cachedMaxSanityField != null ? cachedMaxSanityField.GetValue(attr) : cachedMaxSanityProp?.GetValue(attr))
            : (cachedSanityField != null ? cachedSanityField.GetValue(attr) : cachedSanityProp?.GetValue(attr));

        if (raw == null) return 100;
        return Convert.ToInt32(raw);
    }

    private void SetSanityValue(object attr, int value)
    {
        ResolveSanityMembers(attr);
        if (cachedSanityField != null)
        {
            object converted = Convert.ChangeType(value, cachedSanityField.FieldType);
            cachedSanityField.SetValue(attr, converted);
        }
        else if (cachedSanityProp != null)
        {
            object converted = Convert.ChangeType(value, cachedSanityProp.PropertyType);
            cachedSanityProp.SetValue(attr, converted);
        }
    }

    private bool TrySpendSanity(int cost)
    {
        if (BattleManager.Instance == null || BattleManager.Instance.playerAttribute == null) return true;
        object attr = BattleManager.Instance.playerAttribute;

        int current = GetSanityValue(attr, false);
        if (current < cost) return false;

        SetSanityValue(attr, current - cost);
        return true;
    }

    private void ModifyPlayerSanity(int delta)
    {
        if (BattleManager.Instance == null || BattleManager.Instance.playerAttribute == null) return;
        object attr = BattleManager.Instance.playerAttribute;

        int current = GetSanityValue(attr, false);
        int max = GetSanityValue(attr, true);
        SetSanityValue(attr, Mathf.Clamp(current + delta, 0, max));
    }
}