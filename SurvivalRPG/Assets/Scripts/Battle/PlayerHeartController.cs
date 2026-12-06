using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerHeartController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5.5f;
    public float webSlowMultiplier = 0.45f;
    public Transform spawnPoint;

    [Header("Combat & Invulnerability")]
    public float invulnerabilityDuration = 0.85f;
    public int fallbackBulletDamage = 15;

    [Header("Runtime Status (Read-Only)")]
    public bool canMove = true;
    public bool isFrozen = false;
    public bool isInvulnerable = false;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private AccessoryAbilityController accessoryController;

    private Vector2 moveInput;
    private int slowZoneCount = 0;
    private float freezeTimer = 0f;
    private float invulnTimer = 0f;

    // Circle constraint (untuk pola Blackout Circle LurkWeaver / NightWalker / Boss)
    private bool hasCircleConstraint = false;
    private Vector2 circleConstraintCenter;
    private float circleConstraintRadius;

    // Cache reflection agar pembacaan HP/Damage/Sanity tetap 0-GC saat gameplay
    private bool reflectionResolved = false;
    private MethodInfo attrModifyHealthMethod;
    private MethodInfo attrTakeDamageMethod;
    private FieldInfo attrHpField;
    private PropertyInfo attrHpProp;
    private FieldInfo attrMaxHpField;
    private PropertyInfo attrMaxHpProp;

    private MethodInfo bmOnPlayerDamagedMethod;
    private FieldInfo mobDamageField;
    private FieldInfo mobSanityField;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        spriteRenderer = GetComponent<SpriteRenderer>();
        accessoryController = FindFirstObjectByType<AccessoryAbilityController>();
    }

    private void Start()
    {
        if (spawnPoint != null)
        {
            transform.position = spawnPoint.position;
        }
    }

    private void Update()
    {
        // Hitung mundur Freeze (Time Stop dari Hound)
        if (isFrozen)
        {
            freezeTimer -= Time.deltaTime;
            if (freezeTimer <= 0f)
            {
                isFrozen = false;
                if (spriteRenderer != null && (accessoryController == null || !accessoryController.isPhasingBullets))
                    spriteRenderer.color = Color.white;
            }
        }

        // Hitung mundur Invulnerability Frames + efek kedip transparan
        if (isInvulnerable)
        {
            invulnTimer -= Time.deltaTime;
            if (spriteRenderer != null && (accessoryController == null || !accessoryController.isPhasingBullets))
            {
                float alpha = Mathf.PingPong(Time.time * 18f, 0.65f) + 0.35f;
                spriteRenderer.color = new Color(1f, 1f, 1f, alpha);
            }

            if (invulnTimer <= 0f)
            {
                isInvulnerable = false;
                if (spriteRenderer != null && (accessoryController == null || !accessoryController.isPhasingBullets))
                    spriteRenderer.color = Color.white;
            }
        }

        // Baca input gerak dari New Input System (WASD + Arrow Keys)
        moveInput = Vector2.zero;
        if (!canMove || isFrozen) return;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;

            moveInput = new Vector2(x, y);
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
        }
    }

    private void FixedUpdate()
    {
        if (!canMove || isFrozen)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float speedMult = 1f;
        if (slowZoneCount > 0) speedMult *= webSlowMultiplier;
        if (accessoryController != null) speedMult *= accessoryController.speedMultiplier;

        rb.linearVelocity = moveInput * (moveSpeed * speedMult);

        // Batasi posisi di dalam lingkaran saat serangan Blackout Circle aktif
        if (hasCircleConstraint)
        {
            Vector2 currentPos = rb.position;
            Vector2 offset = currentPos - circleConstraintCenter;
            if (offset.magnitude > circleConstraintRadius)
            {
                Vector2 clampedPos = circleConstraintCenter + offset.normalized * circleConstraintRadius;
                rb.position = clampedPos;
            }
        }
    }

    // =========================================================================
    // PUBLIC API UNTUK ENEMYCONTROLLER & BATTLEMANAGER
    // =========================================================================
    public void ResetToSpawnPoint()
    {
        slowZoneCount = 0;
        isFrozen = false;
        isInvulnerable = false;
        hasCircleConstraint = false;
        rb.linearVelocity = Vector2.zero;

        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        if (spawnPoint != null) transform.position = spawnPoint.position;
    }

    public void ResetPosition() => ResetToSpawnPoint();

    public void ResetForNewBattle()
    {
        ResetToSpawnPoint();
        if (accessoryController != null)
            accessoryController.InitializeBattleAccessory(accessoryController.equippedAccessory, accessoryController.hasDarkSwordEquipped);
    }

    public void SetCanMove(bool allowed)
    {
        canMove = allowed;
        if (!allowed && rb != null) rb.linearVelocity = Vector2.zero;
    }

    public void SetCircleConstraint(bool active, Vector2 center, float maxRadius)
    {
        hasCircleConstraint = active;
        circleConstraintCenter = center;
        circleConstraintRadius = Mathf.Max(0.2f, maxRadius);
    }

    public void FreezeMovement(float duration)
    {
        isFrozen = true;
        freezeTimer = Mathf.Max(freezeTimer, duration);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (spriteRenderer != null) spriteRenderer.color = new Color(0.55f, 0.85f, 1f, 1f);
    }

    public void EnterSlowZone()
    {
        slowZoneCount++;
    }

    public void ExitSlowZone()
    {
        slowZoneCount = Mathf.Max(0, slowZoneCount - 1);
    }

    public void ActivateSpeedBoost(float multiplier, float duration)
    {
        if (accessoryController != null)
        {
            accessoryController.speedMultiplier = multiplier;
            return;
        }
        StartCoroutine(LocalSpeedBoostRoutine(multiplier, duration));
    }

    public void ActivatePhaseShield(float duration)
    {
        if (accessoryController != null)
        {
            StartCoroutine(LocalPhaseShieldRoutine(duration));
            return;
        }
        StartCoroutine(LocalPhaseShieldRoutine(duration));
    }

    public void EraseNearbyBullets(float radius)
    {
        EnemyController ec = FindFirstObjectByType<EnemyController>();
        if (ec != null)
        {
            ec.EraseBulletsInCone(transform.position, Vector2.up, radius, 180f);
        }
    }

    private IEnumerator LocalSpeedBoostRoutine(float multiplier, float duration)
    {
        float prev = accessoryController != null ? accessoryController.speedMultiplier : 1f;
        if (accessoryController != null) accessoryController.speedMultiplier = multiplier;
        yield return new WaitForSeconds(duration);
        if (accessoryController != null) accessoryController.speedMultiplier = prev;
    }

    private IEnumerator LocalPhaseShieldRoutine(float duration)
    {
        if (accessoryController != null) accessoryController.isPhasingBullets = true;
        if (spriteRenderer != null) spriteRenderer.color = new Color(0.6f, 0.85f, 1f, 0.45f);

        yield return new WaitForSeconds(duration);

        if (accessoryController != null) accessoryController.isPhasingBullets = false;
        if (spriteRenderer != null) spriteRenderer.color = Color.white;
    }

    // =========================================================================
    // DETEKSI TABRAKAN PELURU, ACCESSORY SHIELD/DR, & SANITY HIT
    // =========================================================================
    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleBulletCollision(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        HandleBulletCollision(other);
    }

    private void HandleBulletCollision(Collider2D other)
    {
        if (!other.CompareTag("Bullet")) return;
        if (BattleManager.Instance != null && BattleManager.Instance.currentState != BattleState.EnemyTurn) return;

        bool isPersistentHazard = other.TryGetComponent(out PersistentHazardTag _);

        // 1. Cek Night Plate Free Hit Shield atau Phase Through (tombol X)
        if (accessoryController != null && accessoryController.TryConsumeFreeHitOrPhase())
        {
            if (!isPersistentHazard)
            {
                if (other.TryGetComponent(out PooledBullet pb)) pb.ReturnToPool();
                else Destroy(other.gameObject);
            }

            if (!isInvulnerable)
            {
                isInvulnerable = true;
                invulnTimer = 0.25f;
                BattleManager.Instance?.SpawnFloatingDamage(
                    transform.position + Vector3.up * 0.45f,
                    "BLOCKED",
                    new Color(0.45f, 0.85f, 1f)
                );
            }
            return;
        }

        // 2. Abaikan hit beruntun selama masa Invulnerability Frames
        if (isInvulnerable) return;

        // 3. Ambil nilai base damage & sanity loss dari peluru atau data musuh aktif
        GetIncomingDamageStats(other, out int rawDamage, out int sanityLoss);

        // 4. Terapkan Damage Reduction dari Accessory (10% / 50% / 70%)
        float damageReduction = accessoryController != null ? accessoryController.GetDamageReductionRatio() : 0f;
        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(rawDamage * (1f - damageReduction)));

        // 5. Kurangi HP & Sanity player, tampilkan popup, dan putar SFX
        ApplyDamageToPlayer(finalDamage, sanityLoss);

        BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxPlayerHit);
        BattleManager.Instance?.SpawnFloatingDamage(
            transform.position + Vector3.up * 0.45f,
            $"-{finalDamage}",
            new Color(1f, 0.25f, 0.25f)
        );
        BattleManager.Instance?.UpdateUI();

        // 6. Kembalikan peluru biasa ke pool (jangan hapus laser/pedang/tebasan persistent)
        if (!isPersistentHazard)
        {
            if (other.TryGetComponent(out PooledBullet pb)) pb.ReturnToPool();
            else Destroy(other.gameObject);
        }

        // 7. Aktifkan Invulnerability Frames
        isInvulnerable = true;
        invulnTimer = invulnerabilityDuration;
    }

    private void GetIncomingDamageStats(Collider2D bulletCol, out int damage, out int sanityLoss)
    {
        damage = fallbackBulletDamage;
        sanityLoss = 0;

        // Cek komponen EnemyBullet pada peluru jika ada
        if (bulletCol.TryGetComponent(out EnemyBullet eb))
        {
            FieldInfo dmgF = typeof(EnemyBullet).GetField("damage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (dmgF != null)
            {
                int val = Convert.ToInt32(dmgF.GetValue(eb));
                if (val > 0) damage = val;
            }
        }

        // Ambil stat serangan & sanity drain per hit dari BattleMobData musuh aktif
        BattleMobData mobData = BattleManager.Instance != null ? BattleManager.Instance.currentMobData : null;
        if (mobData == null)
        {
            EnemyController ec = FindFirstObjectByType<EnemyController>();
            if (ec != null) mobData = ec.currentMobData;
        }

        if (mobData != null)
        {
            ResolveReflectionMembers(BattleManager.Instance?.playerAttribute, mobData);

            if (mobDamageField != null)
            {
                int mobDmg = Convert.ToInt32(mobDamageField.GetValue(mobData));
                if (mobDmg > 0) damage = mobDmg;
            }

            if (mobSanityField != null)
            {
                sanityLoss = Mathf.Abs(Convert.ToInt32(mobSanityField.GetValue(mobData)));
            }
        }
    }

    private void ApplyDamageToPlayer(int damageAmount, int sanityLoss)
    {
        BattleManager bm = BattleManager.Instance;
        if (bm == null) return;

        object attr = bm.playerAttribute;
        ResolveReflectionMembers(attr, bm.currentMobData);

        if (attr != null)
        {
            if (attrModifyHealthMethod != null)
            {
                attrModifyHealthMethod.Invoke(attr, new object[] { -damageAmount });
            }
            else if (attrTakeDamageMethod != null)
            {
                attrTakeDamageMethod.Invoke(attr, new object[] { damageAmount });
            }
            else if (attrHpField != null)
            {
                int cur = Convert.ToInt32(attrHpField.GetValue(attr));
                int next = Mathf.Max(0, cur - damageAmount);
                attrHpField.SetValue(attr, Convert.ChangeType(next, attrHpField.FieldType));
            }
            else if (attrHpProp != null)
            {
                int cur = Convert.ToInt32(attrHpProp.GetValue(attr));
                int next = Mathf.Max(0, cur - damageAmount);
                attrHpProp.SetValue(attr, Convert.ChangeType(next, attrHpProp.PropertyType));
            }

            if (sanityLoss > 0)
            {
                bm.playerAttribute.ModifySanity(-sanityLoss);
            }
        }

        if (bmOnPlayerDamagedMethod != null)
        {
            bmOnPlayerDamagedMethod.Invoke(bm, null);
        }
    }

    private void ResolveReflectionMembers(object attr, BattleMobData mobData)
    {
        if (reflectionResolved) return;
        reflectionResolved = true;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        if (attr != null)
        {
            Type attrType = attr.GetType();
            attrModifyHealthMethod = attrType.GetMethod("ModifyHealth", flags, null, new[] { typeof(int) }, null)
                                  ?? attrType.GetMethod("ModifyHP", flags, null, new[] { typeof(int) }, null);
            attrTakeDamageMethod = attrType.GetMethod("TakeDamage", flags, null, new[] { typeof(int) }, null);

            foreach (FieldInfo f in attrType.GetFields(flags))
            {
                string n = f.Name.ToLowerInvariant();
                if (n == "currenthp" || n == "currenthealth" || n == "hp" || n == "health")
                {
                    if (n.Contains("max")) attrMaxHpField = f;
                    else if (attrHpField == null) attrHpField = f;
                }
            }

            foreach (PropertyInfo p in attrType.GetProperties(flags))
            {
                if (!p.CanRead || !p.CanWrite) continue;
                string n = p.Name.ToLowerInvariant();
                if (n == "currenthp" || n == "currenthealth" || n == "hp" || n == "health")
                {
                    if (n.Contains("max")) attrMaxHpProp = p;
                    else if (attrHpProp == null) attrHpProp = p;
                }
            }
        }

        if (BattleManager.Instance != null)
        {
            Type bmType = BattleManager.Instance.GetType();
            bmOnPlayerDamagedMethod = bmType.GetMethod("CheckPlayerDefeat", flags, null, Type.EmptyTypes, null)
                                   ?? bmType.GetMethod("OnPlayerDamaged", flags, null, Type.EmptyTypes, null);
        }

        if (mobData != null)
        {
            Type mobType = mobData.GetType();
            foreach (FieldInfo f in mobType.GetFields(flags))
            {
                string n = f.Name.ToLowerInvariant();
                if (mobDamageField == null && (n == "damage" || n == "dmg" || n == "attackdamage" || n == "atk"))
                    mobDamageField = f;
                if (mobSanityField == null && n.Contains("sanity"))
                    mobSanityField = f;
            }
        }
    }
}