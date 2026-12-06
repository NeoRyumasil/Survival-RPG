using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public class EnemyController : MonoBehaviour
{
    private enum MobDifficultyTier { Normal, Sanity, Boss }

    [Header("Data & References")]
    public BattleMobData currentMobData;
    public GameObject bulletPrefab;
    public Transform defaultAnchor;
    public AccessoryAbilityController accessoryController;

    [Header("Custom Bullet & Hazard Sprites")]
    public Sprite darkEnergySprite;
    public Sprite darkEnergyTrailSprite;
    public Sprite stingerSprite;
    public Sprite spiderWebPuddleSprite;
    public Sprite darkSlashSprite;
    public Sprite giantSwordSprite;

    [Header("Custom Sprite Scale & Orientation")]
    public float darkEnergySize = 0.42f;
    public float darkEnergyTrailSize = 0.55f;
    public float trailBackOffset = 0.24f;
    public float trailAngleOffset = -90f;
    public float stingerSize = 0.45f;
    public float stingerAngleOffset = -90f;
    public float slashAngleOffset = -90f;

    [Header("Giant Sword Settings (Lebar & Panjang Terpisah)")]
    public float giantSwordWidth = 1.85f;
    public float giantSwordHeight = 5.6f;
    [Range(0.15f, 1.0f)] public float giantSwordBladeWidthRatio = 0.27f;
    public int normalSwordColumns = 4;
    public int bossSwordColumns = 5;

    [Header("Arena Bounds (Sesuai BattleBoxGroup)")]
    public float arenaMinX = -7.8f;
    public float arenaMaxX = 1.8f;
    public float arenaMinY = -3.8f;
    public float arenaMaxY = 3.8f;

    [HideInInspector] public int currentHP;

    private SpriteRenderer spriteRenderer;
    private Collider2D enemyCollider;
    private Coroutine attackCoroutine;
    private int patternIndex = 0;
    private bool unlockedKeeperPattern4 = false;
    private readonly List<GameObject> activeHazardObjects = new List<GameObject>();
    private GameObject activeBlackoutOverlay;

    // Object Pool & Centralized Batch Updater
    private readonly List<PooledBullet> activeBullets = new List<PooledBullet>(256);
    private readonly Queue<PooledBullet> bulletPool = new Queue<PooledBullet>(256);
    private Transform poolContainer;

    private Sprite cachedBlackoutCircleSprite;
    private Sprite cachedWebPuddleSprite;
    private Sprite cachedShadowSwordSprite;
    private Sprite cachedCrescentSlashSprite;
    private Material cachedLaserMaterial;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        enemyCollider = GetComponent<Collider2D>();
        if (enemyCollider == null)
        {
            CircleCollider2D col = gameObject.AddComponent<CircleCollider2D>();
            col.radius = 0.45f;
            enemyCollider = col;
        }
        enemyCollider.isTrigger = true;
        enemyCollider.enabled = false;

        if (!TryGetComponent(out Rigidbody2D rb))
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
        }
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.simulated = true;
        rb.useFullKinematicContacts = true;

        if (!TryGetComponent(out PersistentHazardTag _))
        {
            gameObject.AddComponent<PersistentHazardTag>();
        }
        gameObject.tag = "Bullet";

        if (accessoryController == null)
            accessoryController = FindFirstObjectByType<AccessoryAbilityController>();

        GameObject poolObj = new GameObject("PooledBulletsContainer");
        poolObj.transform.SetParent(transform.parent, false);
        poolContainer = poolObj.transform;

        PrewarmBulletPool(90);
    }

    private Vector3 GetAnchorPosition()
    {
        if (defaultAnchor == null) return transform.position;
        float offsetY = currentMobData != null ? currentMobData.spawnOffsetY : 0f;
        return defaultAnchor.position + new Vector3(0f, offsetY, 0f);
    }

    private bool IsBeeMob()
    {
        if (currentMobData == null) return false;
        return !string.IsNullOrEmpty(currentMobData.mobName) &&
               currentMobData.mobName.IndexOf("bee", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void Update()
    {
        if (activeBullets.Count == 0) return;

        // Watch-amacallit Active Ability: Bekukan seluruh peluru selama Time Stop
        if (accessoryController != null && accessoryController.isTimeStopped) return;

        float dt = Time.deltaTime;
        float cullMinX = arenaMinX - 0.8f;
        float cullMaxX = arenaMaxX + 0.8f;
        float cullMinY = arenaMinY - 0.8f;
        float cullMaxY = arenaMaxY + 0.8f;

        bool hasNearBulletSlow = accessoryController != null &&
                                 accessoryController.HasNearBulletSlow();
        Transform heartTf = (hasNearBulletSlow && BattleManager.Instance != null && BattleManager.Instance.playerHeart != null)
            ? BattleManager.Instance.playerHeart.transform
            : null;

        for (int i = activeBullets.Count - 1; i >= 0; i--)
        {
            PooledBullet b = activeBullets[i];
            if (b == null || !b.gameObject.activeSelf)
            {
                activeBullets.RemoveAt(i);
                continue;
            }

            // Watch-amacallit Passive: Perlambat peluru di dekat PlayerHeart tanpa query Physics2D
            float effectiveDt = dt;
            if (heartTf != null && ((Vector2)b.transform.position - (Vector2)heartTf.position).sqrMagnitude <= 4.5f)
            {
                effectiveDt *= 0.45f;
            }

            b.lifeTimer += effectiveDt;
            if (b.lifeTimer >= b.maxLife)
            {
                ReturnBulletToPool(b, i);
                continue;
            }

            if (b.isHoming && b.homingRemaining > 0f && b.homingTarget != null)
            {
                b.homingRemaining -= effectiveDt;
                Vector2 desiredDir = ((Vector2)b.homingTarget.position - (Vector2)b.transform.position).normalized;
                float maxRadians = b.turnRateDegPerSec * Mathf.Deg2Rad * effectiveDt;
                b.direction = Vector3.RotateTowards(b.direction, desiredDir, maxRadians, 0f).normalized;
            }

            Vector3 nextPos = b.transform.position + (Vector3)(b.direction * (b.speed * effectiveDt));
            b.transform.position = nextPos;

            if (b.spinSprite)
            {
                b.transform.Rotate(0f, 0f, b.spinSpeed * effectiveDt);
            }
            else if (b.rotateToDirection)
            {
                float angle = Mathf.Atan2(b.direction.y, b.direction.x) * Mathf.Rad2Deg;
                b.transform.rotation = Quaternion.Euler(0f, 0f, angle + b.directionAngleOffset);
            }

            if (b.trailObj != null && b.trailObj.activeSelf)
            {
                b.trailObj.transform.position = nextPos - (Vector3)(b.direction * b.trailBackOffset);
                float dirAngle = Mathf.Atan2(b.direction.y, b.direction.x) * Mathf.Rad2Deg;
                b.trailObj.transform.rotation = Quaternion.Euler(0f, 0f, dirAngle + b.trailAngleOffset);
            }

            if (b.hasCircleBound && Vector2.Distance(nextPos, b.circleCenter) > b.circleMaxRadius)
            {
                ReturnBulletToPool(b, i);
                continue;
            }

            if (nextPos.x < cullMinX || nextPos.x > cullMaxX || nextPos.y < cullMinY || nextPos.y > cullMaxY)
            {
                ReturnBulletToPool(b, i);
            }
        }
    }

    private MobDifficultyTier GetDifficultyTier()
    {
        if (currentMobData == null) return MobDifficultyTier.Normal;
        if (currentMobData.isBoss ||
            currentMobData.patternMode == EnemyAttackPatternMode.TheKeeperPhase1 ||
            currentMobData.patternMode == EnemyAttackPatternMode.UmbralAbominationPhase2)
        {
            return MobDifficultyTier.Boss;
        }

        if (currentMobData.patternMode == EnemyAttackPatternMode.LurkWeaverPatterns ||
            currentMobData.patternMode == EnemyAttackPatternMode.NightWalkerPatterns)
        {
            return MobDifficultyTier.Sanity;
        }

        return MobDifficultyTier.Normal;
    }

    public void SetupMob(BattleMobData data)
    {
        currentMobData = data;
        currentHP = data.maxHP;
        patternIndex = 0;
        unlockedKeeperPattern4 = false;

        if (spriteRenderer != null)
     {
         spriteRenderer.enabled = true;
         if (data.enemySprite != null)
         {
             if (TryGetComponent(out Animator anim)) anim.enabled = false;
             spriteRenderer.sprite = data.enemySprite;
         }
         spriteRenderer.color = Color.white;
     }

        transform.localScale = new Vector3(data.enemyScale.x, data.enemyScale.y, 1f);
        if (defaultAnchor != null) transform.position = GetAnchorPosition();
        gameObject.SetActive(true);
    }

    public void TakeDamage(int amount)
    {
        currentHP = Mathf.Max(0, currentHP - amount);
        StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        if (spriteRenderer == null) yield break;
        spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 1f);
        yield return new WaitForSeconds(0.12f);
        spriteRenderer.color = Color.white;
    }

    public IEnumerator PlayDefeatEffect()
    {
        StopAttackPattern();
        if (spriteRenderer == null) yield break;

        float elapsed = 0f;
        float duration = 0.65f;
        Color startColor = spriteRenderer.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            spriteRenderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            yield return null;
        }
    }

    public void StartAttackPattern(Transform playerTarget)
    {
        StopAttackPattern();
        if (currentMobData == null) return;

        switch (currentMobData.patternMode)
        {
            case EnemyAttackPatternMode.RammingOnly:
                attackCoroutine = StartCoroutine(SingleRammingRoutine(playerTarget));
                break;

            case EnemyAttackPatternMode.BurstAndSideOnly:
                attackCoroutine = StartCoroutine(BurstAndSideRoutine(playerTarget, false));
                break;

            case EnemyAttackPatternMode.HoundPackAndTimeStop:
                if (patternIndex % 2 == 0)
                    attackCoroutine = StartCoroutine(BurstAndSideRoutine(playerTarget, true));
                else
                    attackCoroutine = StartCoroutine(PackRammingRoutine(playerTarget));
                patternIndex++;
                break;

            case EnemyAttackPatternMode.LurkWeaverPatterns:
                if (patternIndex % 2 == 0)
                    attackCoroutine = StartCoroutine(BlackoutCircleStarRoutine());
                else
                    attackCoroutine = StartCoroutine(WebPuddleAndHomingRoutine(playerTarget));
                patternIndex++;
                break;

            case EnemyAttackPatternMode.NightWalkerPatterns:
                int nwMod = patternIndex % 3;
                if (nwMod == 0)
                    attackCoroutine = StartCoroutine(BlackoutCircleStarRoutine());
                else if (nwMod == 1)
                    attackCoroutine = StartCoroutine(FallingShadowSwordsRoutine());
                else
                    attackCoroutine = StartCoroutine(CornerDiagonalSlashesRoutine());
                patternIndex++;
                break;

            case EnemyAttackPatternMode.TheKeeperPhase1:
                RunTheKeeperPhase1Pattern(playerTarget);
                break;

            case EnemyAttackPatternMode.UmbralAbominationPhase2:
                RunUmbralAbominationPhase2Pattern(playerTarget);
                break;

            case EnemyAttackPatternMode.Both:
            default:
                if (patternIndex % 2 == 0)
                    attackCoroutine = StartCoroutine(BurstAndSideRoutine(playerTarget, false));
                else
                    attackCoroutine = StartCoroutine(SingleRammingRoutine(playerTarget));
                patternIndex++;
                break;
        }
    }

    // =========================================================================
    // BOSS PHASE 1: THE KEEPER
    // =========================================================================
    private void RunTheKeeperPhase1Pattern(Transform playerTarget)
    {
        float hpRatio = currentMobData.maxHP > 0 ? (float)currentHP / currentMobData.maxHP : 1f;

        if (hpRatio <= 0.75f && !unlockedKeeperPattern4)
        {
            unlockedKeeperPattern4 = true;
            patternIndex = 0;
            attackCoroutine = StartCoroutine(FallingShadowSwordsRoutine());
            return;
        }

        if (unlockedKeeperPattern4)
        {
            int mod4 = patternIndex % 4;
            if (mod4 == 0) attackCoroutine = StartCoroutine(BlackoutCircleStarRoutine());
            else if (mod4 == 1) attackCoroutine = StartCoroutine(WebPuddleAndHomingRoutine(playerTarget));
            else if (mod4 == 2) attackCoroutine = StartCoroutine(CornerDiagonalSlashesRoutine());
            else attackCoroutine = StartCoroutine(FallingShadowSwordsRoutine());
            patternIndex++;
        }
        else
        {
            int mod3 = patternIndex % 3;
            if (mod3 == 0) attackCoroutine = StartCoroutine(BlackoutCircleStarRoutine());
            else if (mod3 == 1) attackCoroutine = StartCoroutine(WebPuddleAndHomingRoutine(playerTarget));
            else attackCoroutine = StartCoroutine(CornerDiagonalSlashesRoutine());
            patternIndex++;
        }
    }

    // =========================================================================
    // BOSS PHASE 2: UMBRAL ABOMINATION
    // =========================================================================
    private void RunUmbralAbominationPhase2Pattern(Transform playerTarget)
    {
        int mod6 = patternIndex % 6;
        switch (mod6)
        {
            case 0:
                attackCoroutine = StartCoroutine(BlackoutCircleStarRoutine());
                break;
            case 1:
                attackCoroutine = StartCoroutine(CornerDiagonalSlashesRoutine());
                break;
            case 2:
                attackCoroutine = StartCoroutine(WebPuddleAndHomingRoutine(playerTarget));
                break;
            case 3:
                attackCoroutine = StartCoroutine(FallingShadowSwordsRoutine());
                break;
            case 4:
                attackCoroutine = StartCoroutine(FastDoubleRammingRoutine(playerTarget));
                break;
            case 5:
            default:
                attackCoroutine = StartCoroutine(DualLaserAndRandomBulletsRoutine(playerTarget));
                break;
        }
        patternIndex++;
    }

    public void StopAttackPattern()
    {
        if (enemyCollider != null) enemyCollider.enabled = false;

        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        ClearAllHazards();
        ReturnAllBulletsToPool();

        if (spriteRenderer != null) spriteRenderer.color = Color.white;

        if (BattleManager.Instance != null && BattleManager.Instance.playerHeart != null)
        {
            BattleManager.Instance.playerHeart.SetCircleConstraint(false, Vector2.zero, 0f);
        }

        if (defaultAnchor != null) transform.position = GetAnchorPosition();
    }

    private void ClearAllHazards()
    {
        if (activeBlackoutOverlay != null)
        {
            Destroy(activeBlackoutOverlay);
            activeBlackoutOverlay = null;
        }

        foreach (GameObject obj in activeHazardObjects)
        {
            if (obj != null) Destroy(obj);
        }
        activeHazardObjects.Clear();
    }

    // =========================================================================
    // HELPER GERAKAN HALUS & TELEGRAPH GARIS BIDIK RAMMING
    // =========================================================================
    private IEnumerator SmoothMoveTo(Vector3 targetPos, float duration)
    {
        Vector3 startPos = transform.position;
        if (duration <= 0.01f)
        {
            transform.position = targetPos;
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            transform.position = Vector3.Lerp(startPos, targetPos, smooth);
            yield return null;
        }
        transform.position = targetPos;
    }

    private GameObject CreateRamTelegraphLine(Vector3 startPos, Vector3 endPos, float width = 0.09f)
    {
        GameObject lineObj = new GameObject("RamTelegraphLine");
        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.sharedMaterial = GetLaserMaterial();
        lr.useWorldSpace = true;
        lr.sortingOrder = 5;
        lr.positionCount = 2;
        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);
        lr.startWidth = width;
        lr.endWidth = width * 0.5f;
        lr.startColor = new Color(1f, 0.22f, 0.22f, 0.72f);
        lr.endColor = new Color(1f, 0.22f, 0.22f, 0.12f);

        activeHazardObjects.Add(lineObj);
        return lineObj;
    }

    private void DestroyHazardObject(GameObject obj)
    {
        if (obj == null) return;
        activeHazardObjects.Remove(obj);
        Destroy(obj);
    }

    private Vector3 ClampInsideArena(Vector3 pos)
    {
        return new Vector3(
            Mathf.Clamp(pos.x, arenaMinX + 0.5f, arenaMaxX - 0.5f),
            Mathf.Clamp(pos.y, arenaMinY + 0.5f, arenaMaxY - 0.5f),
            pos.z
        );
    }

    private Vector3 GetNormalizedScale(Sprite sprite, float targetWidth, float targetHeight)
    {
        if (sprite == null) return new Vector3(targetWidth, targetHeight, 1f);
        Vector2 size = sprite.bounds.size;
        float sx = size.x > 0.0001f ? targetWidth / size.x : targetWidth;
        float sy = size.y > 0.0001f ? targetHeight / size.y : targetHeight;
        return new Vector3(sx, sy, 1f);
    }

    private Vector3 GetUniformNormalizedScale(Sprite sprite, float targetMaxDimension)
    {
        if (sprite == null) return Vector3.one * targetMaxDimension;
        Vector2 size = sprite.bounds.size;
        float maxSide = Mathf.Max(size.x, size.y);
        float s = maxSide > 0.0001f ? targetMaxDimension / maxSide : targetMaxDimension;
        return new Vector3(s, s, 1f);
    }

    // =========================================================================
    // POLISHED BOSS-STYLE RAMMING PATTERNS (FULL 10 DETIK)
    // =========================================================================
    private IEnumerator FastDoubleRammingRoutine(Transform playerTarget)
    {
        float elapsed = 0f;
        float attackDuration = 9.4f;

        while (elapsed < attackDuration)
        {
            if (playerTarget == null) yield break;
            float comboStart = Time.time;

            float topStartX = Mathf.Clamp(playerTarget.position.x, arenaMinX + 1.0f, arenaMaxX - 1.0f);
            Vector3 stagePos1 = new Vector3(topStartX, arenaMaxY - 0.75f, 0f);
            yield return StartCoroutine(SmoothMoveTo(stagePos1, 0.16f));
            if (playerTarget == null) yield break;

            Vector2 dir1 = ((Vector2)playerTarget.position - (Vector2)stagePos1).normalized;
            Vector3 recoilPos1 = ClampInsideArena(stagePos1 - (Vector3)(dir1 * 0.45f));
            GameObject line1 = CreateRamTelegraphLine(stagePos1, ClampInsideArena(stagePos1 + (Vector3)(dir1 * 6.5f)), 0.11f);

            if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.32f, 0.32f, 1f);
            yield return StartCoroutine(SmoothMoveTo(recoilPos1, 0.22f));
            DestroyHazardObject(line1);
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            if (enemyCollider != null) enemyCollider.enabled = true;

            float t1 = 0f;
            while (t1 < 0.38f)
            {
                t1 += Time.deltaTime;
                float spd = Mathf.Lerp(21f, 11.5f, t1 / 0.38f);
                transform.position = ClampInsideArena(transform.position + (Vector3)(dir1 * (spd * Time.deltaTime)));
                yield return null;
            }
            if (enemyCollider != null) enemyCollider.enabled = false;

            elapsed += Time.time - comboStart;
            if (elapsed >= attackDuration || playerTarget == null) break;
            float secondStart = Time.time;

            bool spawnOnLeft = playerTarget.position.x > (arenaMinX + arenaMaxX) * 0.5f;
            float sideX = spawnOnLeft ? arenaMinX + 0.75f : arenaMaxX - 0.75f;
            float sideY = Mathf.Clamp(playerTarget.position.y, arenaMinY + 0.75f, arenaMaxY - 0.75f);
            Vector3 stagePos2 = new Vector3(sideX, sideY, 0f);

            yield return StartCoroutine(SmoothMoveTo(stagePos2, 0.16f));
            if (playerTarget == null) yield break;

            Vector2 dir2 = ((Vector2)playerTarget.position - (Vector2)stagePos2).normalized;
            Vector3 recoilPos2 = ClampInsideArena(stagePos2 - (Vector3)(dir2 * 0.45f));
            GameObject line2 = CreateRamTelegraphLine(stagePos2, ClampInsideArena(stagePos2 + (Vector3)(dir2 * 7.5f)), 0.11f);

            if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.32f, 0.32f, 1f);
            yield return StartCoroutine(SmoothMoveTo(recoilPos2, 0.20f));
            DestroyHazardObject(line2);
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            if (enemyCollider != null) enemyCollider.enabled = true;

            float t2 = 0f;
            while (t2 < 0.40f)
            {
                t2 += Time.deltaTime;
                float spd = Mathf.Lerp(22f, 12f, t2 / 0.40f);
                transform.position = ClampInsideArena(transform.position + (Vector3)(dir2 * (spd * Time.deltaTime)));
                yield return null;
            }
            if (enemyCollider != null) enemyCollider.enabled = false;
        }

        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.28f));
    }

    private IEnumerator SingleRammingRoutine(Transform playerTarget)
    {
        float arenaCenterX = (arenaMinX + arenaMaxX) * 0.5f;
        float elapsed = 0f;
        float attackDuration = 9.4f;
        int strikeIndex = 0;

        while (elapsed < attackDuration)
        {
            if (playerTarget == null) yield break;
            float cycleStart = Time.time;

            float flankX = strikeIndex % 3 == 0 ? arenaCenterX
                         : (strikeIndex % 3 == 1 ? arenaMinX + 1.3f : arenaMaxX - 1.3f);
            float flankY = Mathf.Clamp(GetAnchorPosition().y, 0.8f, arenaMaxY - 0.8f);
            Vector3 stagePos = new Vector3(flankX, flankY, 0f);
            strikeIndex++;

            yield return StartCoroutine(SmoothMoveTo(stagePos, 0.26f));
            if (playerTarget == null) yield break;

            Vector2 dashDir = ((Vector2)playerTarget.position - (Vector2)stagePos).normalized;
            Vector3 recoilPos = ClampInsideArena(stagePos - (Vector3)(dashDir * 0.55f));
            Vector3 aimEndPos = ClampInsideArena(stagePos + (Vector3)(dashDir * 5.8f));

            GameObject telegraph = CreateRamTelegraphLine(stagePos, aimEndPos, 0.085f);
            if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.45f, 0.45f, 1f);

            yield return StartCoroutine(SmoothMoveTo(recoilPos, 0.36f));

            DestroyHazardObject(telegraph);
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            if (enemyCollider != null) enemyCollider.enabled = true;

            float dashDuration = 0.48f;
            float t = 0f;
            while (t < dashDuration)
            {
                t += Time.deltaTime;
                float speed = Mathf.Lerp(14.5f, 6.8f, t / dashDuration);
                transform.position = ClampInsideArena(transform.position + (Vector3)(dashDir * (speed * Time.deltaTime)));
                yield return null;
            }

            if (enemyCollider != null) enemyCollider.enabled = false;
            // -----------------------------------

            yield return new WaitForSeconds(0.18f);
            elapsed += Time.time - cycleStart;
        }

        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.30f));
    }

    private IEnumerator PackRammingRoutine(Transform playerTarget)
    {
        Vector2[] waveStartOffsets = new Vector2[]
        {
            new Vector2(-3f, 2.6f),
            new Vector2(-6.8f, -1.0f),
            new Vector2(0.8f, 1.3f),
            new Vector2(-3f, -2.4f)
        };

        float elapsed = 0f;
        float attackDuration = 9.4f;
        int wave = 0;

        while (elapsed < attackDuration)
        {
            if (playerTarget == null) yield break;
            float waveStart = Time.time;

            Vector2 offset = waveStartOffsets[wave % waveStartOffsets.Length];
            wave++;

            Vector3 stagePos = ClampInsideArena(new Vector3(offset.x, offset.y, 0f));
            yield return StartCoroutine(SmoothMoveTo(stagePos, 0.25f));
            if (playerTarget == null) yield break;

            Vector2 dashDir = ((Vector2)playerTarget.position - (Vector2)stagePos).normalized;
            Vector2 perpendicular = new Vector2(-dashDir.y, dashDir.x);

            ClearAllHazards();
            float targetSpacing = 1.65f;
            GameObject leftMember = CreatePackMember(stagePos);
            GameObject rightMember = CreatePackMember(stagePos);

            Vector3 leftOffset = (Vector3)(perpendicular * targetSpacing);
            Vector3 rightOffset = -(Vector3)(perpendicular * targetSpacing);

            GameObject lineCenter = CreateRamTelegraphLine(stagePos, ClampInsideArena(stagePos + (Vector3)(dashDir * 6.2f)), 0.075f);
            GameObject lineLeft = CreateRamTelegraphLine(stagePos + leftOffset, ClampInsideArena(stagePos + leftOffset + (Vector3)(dashDir * 6.2f)), 0.075f);
            GameObject lineRight = CreateRamTelegraphLine(stagePos + rightOffset, ClampInsideArena(stagePos + rightOffset + (Vector3)(dashDir * 6.2f)), 0.075f);

            SetPackTint(new Color(1f, 0.42f, 0.42f, 1f));

            float windupDuration = 0.45f;
            float w = 0f;
            Vector3 recoilPos = ClampInsideArena(stagePos - (Vector3)(dashDir * 0.5f));
            while (w < windupDuration)
            {
                w += Time.deltaTime;
                float smooth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(w / windupDuration));
                Vector3 currentLeader = Vector3.Lerp(stagePos, recoilPos, smooth);
                transform.position = currentLeader;
                if (leftMember != null) leftMember.transform.position = currentLeader + leftOffset * smooth;
                if (rightMember != null) rightMember.transform.position = currentLeader + rightOffset * smooth;
                yield return null;
            }

            DestroyHazardObject(lineCenter);
            DestroyHazardObject(lineLeft);
            DestroyHazardObject(lineRight);
            SetPackTint(Color.white);
            if (enemyCollider != null) enemyCollider.enabled = true;

            float dashTime = 0.62f;
            float t = 0f;
            while (t < dashTime)
            {
                t += Time.deltaTime;
                float speed = Mathf.Lerp(13.8f, 7.2f, t / dashTime);
                Vector3 step = (Vector3)(dashDir * (speed * Time.deltaTime));
                transform.position = ClampInsideArena(transform.position + step);
                if (leftMember != null) leftMember.transform.position += step;
                if (rightMember != null) rightMember.transform.position += step;
                yield return null;
            }

            if (enemyCollider != null) enemyCollider.enabled = false;
            
            ClearAllHazards();
            yield return new WaitForSeconds(0.20f);
            elapsed += Time.time - waveStart;
        }

        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.30f));
    }

    private GameObject CreatePackMember(Vector3 pos)
    {
        GameObject member = new GameObject("HoundPackMember");
        member.transform.position = pos;
        member.transform.localScale = transform.localScale * 0.85f;
        member.tag = "Bullet";

        SpriteRenderer sr = member.AddComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            sr.sprite = spriteRenderer.sprite;
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder;
        }
        sr.color = new Color(0.9f, 0.9f, 0.95f, 0.92f);

        CircleCollider2D col = member.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.45f;

        activeHazardObjects.Add(member);
        return member;
    }

    private void SetPackTint(Color tint)
    {
        if (spriteRenderer != null) spriteRenderer.color = tint;
        foreach (GameObject member in activeHazardObjects)
        {
            if (member != null && member.TryGetComponent(out SpriteRenderer sr)) sr.color = tint;
        }
    }

    // =========================================================================
    // PHASE 2 - PATTERN 6: Free-Moving Boss + 2 Lasers + Dark Energy Bullets
    // =========================================================================
    private IEnumerator DualLaserAndRandomBulletsRoutine(Transform playerTarget)
    {
        CreateLaserBeamObject("StaticDownLaser", out LineRenderer staticOuter, out LineRenderer staticCore, out EdgeCollider2D staticCol);
        CreateLaserBeamObject("CurvingAimLaser", out LineRenderer curveOuter, out LineRenderer curveCore, out EdgeCollider2D curveCol);

        float aimAngle = -90f;
        float elapsed = 0f;
        float bulletSpawnTimer = 0f;

        float telegraphDuration = 0.65f;
        float fireDuration = 1.8f;
        float cooldownDuration = 2.0f;
        float cyclePeriod = telegraphDuration + fireDuration + cooldownDuration;

        int lastState = -1;
        int segmentCount = 22;
        float laserLength = 9.5f;

        Vector3[] staticWorldPts = new Vector3[2];
        List<Vector2> staticLocalPts = new List<Vector2>(2);

        Vector3[] curveWorldPts = new Vector3[segmentCount];
        List<Vector2> curveLocalPts = new List<Vector2>(segmentCount);

        float arenaCenterX = (arenaMinX + arenaMaxX) * 0.5f;

        while (elapsed < 10f)
        {
            elapsed += Time.deltaTime;
            bulletSpawnTimer += Time.deltaTime;

            float moveX = arenaCenterX + Mathf.Sin(elapsed * 1.45f) * 3.1f;
            float moveY = 1.55f + Mathf.Cos(elapsed * 2.1f) * 1.15f;
            Vector3 emitterOrigin = new Vector3(moveX, moveY, 0f);
            transform.position = emitterOrigin;

            float cycleTime = elapsed % cyclePeriod;
            int currentState = cycleTime < telegraphDuration ? 0
                             : cycleTime < (telegraphDuration + fireDuration) ? 1
                             : 2;

            if (currentState != lastState)
            {
                lastState = currentState;
                if (currentState == 0)
                {
                    if (playerTarget != null)
                    {
                        Vector2 toP = (playerTarget.position - emitterOrigin).normalized;
                        aimAngle = Mathf.Atan2(toP.y, toP.x) * Mathf.Rad2Deg;
                    }
                    SetLaserState(staticOuter, staticCore, staticCol, true, false);
                    SetLaserState(curveOuter, curveCore, curveCol, true, false);
                }
                else if (currentState == 1)
                {
                    SetLaserState(staticOuter, staticCore, staticCol, true, true);
                    SetLaserState(curveOuter, curveCore, curveCol, true, true);
                }
                else
                {
                    SetLaserState(staticOuter, staticCore, staticCol, false, false);
                    SetLaserState(curveOuter, curveCore, curveCol, false, false);
                }
            }

            if (currentState != 2)
            {
                Vector3 downEnd = emitterOrigin + Vector3.down * laserLength;
                staticWorldPts[0] = emitterOrigin;
                staticWorldPts[1] = downEnd;
                staticOuter.positionCount = 2;
                staticOuter.SetPositions(staticWorldPts);
                staticCore.positionCount = 2;
                staticCore.SetPositions(staticWorldPts);

                if (currentState == 1)
                {
                    staticLocalPts.Clear();
                    staticLocalPts.Add(staticCol.transform.InverseTransformPoint(emitterOrigin));
                    staticLocalPts.Add(staticCol.transform.InverseTransformPoint(downEnd));
                    staticCol.SetPoints(staticLocalPts);
                }

                float bendAngleOffset = 0f;
                if (playerTarget != null)
                {
                    Vector2 toPlayer = (playerTarget.position - emitterOrigin).normalized;
                    float targetAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
                    float angleDelta = Mathf.DeltaAngle(aimAngle, targetAngle);

                    float turnSpeed = currentState == 1 ? 68f : 145f;
                    aimAngle = Mathf.MoveTowardsAngle(aimAngle, targetAngle, turnSpeed * Time.deltaTime);
                    bendAngleOffset = Mathf.Clamp(angleDelta * 0.8f, -45f, 45f);
                }

                float endRad = aimAngle * Mathf.Deg2Rad;
                float ctrlRad = (aimAngle + bendAngleOffset) * Mathf.Deg2Rad;

                Vector3 p0 = emitterOrigin;
                Vector3 p1 = emitterOrigin + new Vector3(Mathf.Cos(ctrlRad), Mathf.Sin(ctrlRad), 0f) * (laserLength * 0.52f);
                Vector3 p2 = emitterOrigin + new Vector3(Mathf.Cos(endRad), Mathf.Sin(endRad), 0f) * laserLength;

                curveLocalPts.Clear();
                for (int i = 0; i < segmentCount; i++)
                {
                    float t = i / (float)(segmentCount - 1);
                    float u = 1f - t;
                    Vector3 pt = (u * u * p0) + (2f * u * t * p1) + (t * t * p2);
                    curveWorldPts[i] = pt;
                    if (currentState == 1)
                        curveLocalPts.Add(curveCol.transform.InverseTransformPoint(pt));
                }

                curveOuter.positionCount = segmentCount;
                curveOuter.SetPositions(curveWorldPts);
                curveCore.positionCount = segmentCount;
                curveCore.SetPositions(curveWorldPts);
                if (currentState == 1) curveCol.SetPoints(curveLocalPts);
            }

            if (bulletSpawnTimer >= 0.36f)
            {
                bulletSpawnTimer = 0f;
                SpawnHarassingEnergyBullets(3);
            }

            yield return null;
        }

        ClearAllHazards();
        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.28f));
    }

    private void CreateLaserBeamObject(string objName, out LineRenderer outerBeam, out LineRenderer coreBeam, out EdgeCollider2D edgeCol)
    {
        GameObject laserObj = new GameObject(objName);
        laserObj.transform.position = transform.position;
        laserObj.tag = "Bullet";
        laserObj.AddComponent<PersistentHazardTag>();
        laserObj.AddComponent<ContinuousLaserTag>();

        Material mat = GetLaserMaterial();

        outerBeam = laserObj.AddComponent<LineRenderer>();
        outerBeam.sharedMaterial = mat;
        outerBeam.useWorldSpace = true;
        outerBeam.sortingOrder = 9;
        outerBeam.numCapVertices = 4;

        GameObject coreObj = new GameObject("Core");
        coreObj.transform.SetParent(laserObj.transform, false);
        coreBeam = coreObj.AddComponent<LineRenderer>();
        coreBeam.sharedMaterial = mat;
        coreBeam.useWorldSpace = true;
        coreBeam.sortingOrder = 10;
        coreBeam.numCapVertices = 4;

        edgeCol = laserObj.AddComponent<EdgeCollider2D>();
        edgeCol.isTrigger = true;
        edgeCol.edgeRadius = 0.17f;
        edgeCol.enabled = false;

        activeHazardObjects.Add(laserObj);
    }

    private void SetLaserState(LineRenderer outerBeam, LineRenderer coreBeam, EdgeCollider2D edgeCol, bool visible, bool damaging)
    {
        outerBeam.enabled = visible;
        coreBeam.enabled = visible;
        edgeCol.enabled = visible && damaging;

        if (!visible) return;

        if (damaging)
        {
            outerBeam.startWidth = 0.42f;
            outerBeam.endWidth = 0.36f;
            outerBeam.startColor = new Color(0.12f, 0.52f, 1f, 0.92f);
            outerBeam.endColor = new Color(0.25f, 0.78f, 1f, 0.92f);

            coreBeam.startWidth = 0.15f;
            coreBeam.endWidth = 0.12f;
            coreBeam.startColor = Color.white;
            coreBeam.endColor = new Color(0.75f, 0.95f, 1f, 1f);
        }
        else
        {
            outerBeam.startWidth = 0.07f;
            outerBeam.endWidth = 0.07f;
            outerBeam.startColor = new Color(0.2f, 0.65f, 1f, 0.45f);
            outerBeam.endColor = new Color(0.2f, 0.65f, 1f, 0.45f);

            coreBeam.startWidth = 0.025f;
            coreBeam.endWidth = 0.025f;
            coreBeam.startColor = new Color(0.9f, 0.98f, 1f, 0.55f);
            coreBeam.endColor = new Color(0.9f, 0.98f, 1f, 0.55f);
        }
    }

    private void SpawnHarassingEnergyBullets(int count)
    {
        Vector2 arenaCenter = new Vector2((arenaMinX + arenaMaxX) * 0.5f, (arenaMinY + arenaMaxY) * 0.5f);

        for (int i = 0; i < count; i++)
        {
            int edge = Random.Range(0, 4);
            Vector3 spawnPos = edge switch
            {
                0 => new Vector3(Random.Range(arenaMinX, arenaMaxX), arenaMaxY, 0f),
                1 => new Vector3(Random.Range(arenaMinX, arenaMaxX), arenaMinY, 0f),
                2 => new Vector3(arenaMinX, Random.Range(arenaMinY, arenaMaxY), 0f),
                _ => new Vector3(arenaMaxX, Random.Range(arenaMinY, arenaMaxY), 0f)
            };

            Vector2 toCenter = (arenaCenter - (Vector2)spawnPos).normalized;
            float baseAngle = Mathf.Atan2(toCenter.y, toCenter.x) * Mathf.Rad2Deg;
            float finalRad = (baseAngle + Random.Range(-38f, 38f)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(finalRad), Mathf.Sin(finalRad));

            SpawnDarkEnergyBullet(spawnPos, dir, Random.Range(5.2f, 7.2f), new Color(1f, 0.22f, 0.25f, 1f));
        }
    }

    // =========================================================================
    // PATTERN 4: Spider Web Puddle + Dark Energy Homing Bullets
    // =========================================================================
    private IEnumerator WebPuddleAndHomingRoutine(Transform playerTarget)
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        int puddleCount = isBoss ? 6 : 5;
        int homingCount = isBoss ? 3 : 2;
        float homingSpeed = isBoss ? 5.6f : 4.5f;
        int sideBulletCount = isBoss ? 7 : 4;
        float sideMinSpeed = isBoss ? 5.2f : 4.0f;
        float sideMaxSpeed = isBoss ? 7.0f : 5.4f;
        float waveInterval = isBoss ? 0.95f : 1.20f;

        for (int i = 0; i < puddleCount; i++)
        {
            float px = Random.Range(arenaMinX + 1.0f, arenaMaxX - 1.0f);
            float py = Random.Range(arenaMinY + 0.9f, arenaMaxY - 1.2f);
            CreateWebPuddle(new Vector3(px, py, 0f), Random.Range(1.45f, 1.95f));
        }

        float arenaCenterX = (arenaMinX + arenaMaxX) * 0.5f;
        float baseAnchorY = GetAnchorPosition().y;
        float elapsed = 0f;
        float waveTimer = waveInterval;

        while (elapsed < 9.8f)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            waveTimer += dt;

            float swayRangeX = isBoss ? 3.2f : 2.6f;
            float speedFreq = isBoss ? 1.55f : 1.25f;
            float moveX = arenaCenterX + Mathf.Sin(elapsed * speedFreq) * swayRangeX;
            float moveY = Mathf.Clamp(baseAnchorY - 0.35f + Mathf.Cos(elapsed * (speedFreq * 1.6f)) * 0.65f, 0.5f, arenaMaxY - 0.6f);
            transform.position = Vector3.Lerp(transform.position, new Vector3(moveX, moveY, 0f), dt * 6.5f);

            if (waveTimer >= waveInterval)
            {
                waveTimer = 0f;

                if (playerTarget != null)
                {
                    for (int h = 0; h < homingCount; h++)
                    {
                        float offsetX = (h - (homingCount - 1) * 0.5f) * 0.7f;
                        Vector3 spawnPos = transform.position + new Vector3(offsetX, -0.3f, 0f);
                        Vector2 initDir = (playerTarget.position - spawnPos).normalized;

                        PooledBullet hom = SpawnDarkEnergyBullet(spawnPos, initDir, homingSpeed, new Color(0.55f, 0.85f, 1f, 1f));
                        if (hom != null)
                        {
                            hom.isHoming = true;
                            hom.homingTarget = playerTarget;
                            hom.turnRateDegPerSec = isBoss ? 175f : 150f;
                            hom.homingRemaining = Random.Range(3.0f, 4.0f);
                            hom.maxLife = 5.5f;
                        }
                    }
                }

                for (int r = 0; r < sideBulletCount; r++)
                {
                    bool fromLeft = Random.value > 0.5f;
                    float sx = fromLeft ? arenaMinX : arenaMaxX;
                    float sy = Random.Range(arenaMinY + 0.3f, arenaMaxY - 0.3f);
                    Vector2 dir = fromLeft ? Vector2.right : Vector2.left;
                    SpawnDarkEnergyBullet(new Vector3(sx, sy, 0f), dir, Random.Range(sideMinSpeed, sideMaxSpeed), Color.white);
                }
            }

            yield return null;
        }

        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.28f));
    }

    private void CreateWebPuddle(Vector3 pos, float diameter)
    {
        GameObject puddle = new GameObject("WebPuddle");
        puddle.transform.position = pos;

        SpriteRenderer sr = puddle.AddComponent<SpriteRenderer>();
        Sprite webSprite = spiderWebPuddleSprite != null ? spiderWebPuddleSprite : GetWebPuddleSprite();
        sr.sprite = webSprite;
        sr.sortingOrder = -5;

        puddle.transform.localScale = GetNormalizedScale(webSprite, diameter, diameter);

        CircleCollider2D col = puddle.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = (webSprite != null ? Mathf.Min(webSprite.bounds.size.x, webSprite.bounds.size.y) * 0.45f : 0.45f);

        puddle.AddComponent<WebPuddleZone>();
        activeHazardObjects.Add(puddle);
    }

    // =========================================================================
    // SHARED PATTERNS (Blackout Circle, Dark Slash, Giant Sword)
    // =========================================================================
    private IEnumerator BlackoutCircleStarRoutine()
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        int starPoints = isBoss ? 10 : 6;
        float bulletSpeed = isBoss ? 4.3f : 3.3f;
        float fireInterval = isBoss ? 0.48f : 0.62f;

        Vector2 circleCenter = new Vector2(-3.0f, -1.1f);
        float circleRadius = 2.45f;

        activeBlackoutOverlay = new GameObject("BlackoutCircleOverlay");
        activeBlackoutOverlay.transform.position = new Vector3(circleCenter.x, circleCenter.y, 0f);
        SpriteRenderer maskSr = activeBlackoutOverlay.AddComponent<SpriteRenderer>();
        maskSr.sprite = GetBlackoutCircleSprite();
        maskSr.sortingOrder = 14;

        PlayerHeartController heart = BattleManager.Instance != null
            ? BattleManager.Instance.playerHeart
            : FindFirstObjectByType<PlayerHeartController>();

        if (heart != null)
        {
            heart.SetCircleConstraint(true, circleCenter, circleRadius - 0.25f);
        }

        yield return new WaitForSeconds(0.6f);

        float elapsed = 0.6f;
        float starAngleOffset = 0f;

        while (elapsed < 10f)
        {
            Vector3 burstOrigin = new Vector3(circleCenter.x, circleCenter.y + 0.35f, 0f);

            for (int i = 0; i < starPoints; i++)
            {
                float angleDeg = starAngleOffset + (360f / starPoints) * i;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

                PooledBullet b = SpawnDarkEnergyBullet(burstOrigin, dir, bulletSpeed, Color.white);
                if (b != null)
                {
                    b.hasCircleBound = true;
                    b.circleCenter = circleCenter;
                    b.circleMaxRadius = circleRadius;
                }
            }

            starAngleOffset += isBoss ? 19f : 24f;
            yield return new WaitForSeconds(fireInterval);
            elapsed += fireInterval;
        }
    }

    private IEnumerator CornerDiagonalSlashesRoutine()
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        float slashSpeed = isBoss ? 14.8f : 11.5f;
        float minDelay = isBoss ? 0.35f : 0.48f;
        float maxDelay = isBoss ? 0.52f : 0.72f;

        Vector2[] corners = new Vector2[]
        {
            new Vector2(arenaMinX + 0.3f, arenaMaxY - 0.3f),
            new Vector2(arenaMaxX - 0.3f, arenaMaxY - 0.3f),
            new Vector2(arenaMinX + 0.3f, arenaMinY + 0.3f),
            new Vector2(arenaMaxX - 0.3f, arenaMinY + 0.3f)
        };

        Vector2 arenaCenter = new Vector2((arenaMinX + arenaMaxX) * 0.5f, (arenaMinY + arenaMaxY) * 0.5f);

        float elapsed = 0f;
        while (elapsed < 10f)
        {
            int[] order = { 0, 1, 2, 3 };
            for (int i = 0; i < order.Length; i++)
            {
                int swapIdx = Random.Range(i, order.Length);
                (order[i], order[swapIdx]) = (order[swapIdx], order[i]);
            }

            for (int i = 0; i < order.Length; i++)
            {
                if (elapsed >= 9.5f) break;

                Vector2 spawnCorner = corners[order[i]];
                Vector2 dirToOpposite = (arenaCenter - spawnCorner).normalized;
                SpawnCornerSlash(spawnCorner, dirToOpposite, slashSpeed);

                if (isBoss)
                {
                    int oppositeIdx = 3 - order[i];
                    Vector2 oppCorner = corners[oppositeIdx];
                    SpawnCornerSlash(oppCorner, (arenaCenter - oppCorner).normalized, slashSpeed);
                }

                float staggerDelay = Random.Range(minDelay, maxDelay);
                yield return new WaitForSeconds(staggerDelay);
                elapsed += staggerDelay;
            }
        }
    }

    private void SpawnCornerSlash(Vector2 startPos, Vector2 direction, float speed)
    {
        GameObject slash = new GameObject("CornerDiagonalSlash");
        slash.transform.position = new Vector3(startPos.x, startPos.y, 0f);
        slash.tag = "Bullet";

        bool hasCustomSlash = darkSlashSprite != null;
        Sprite slashArt = hasCustomSlash ? darkSlashSprite : GetCrescentSlashSprite();

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sprite = slashArt;
        sr.sortingOrder = 7;

        slash.transform.localScale = GetNormalizedScale(slashArt, 2.4f, 2.4f);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float offset = hasCustomSlash ? slashAngleOffset : 0f;
        slash.transform.rotation = Quaternion.Euler(0f, 0f, angle + offset);

        CircleCollider2D col = slash.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = slashArt != null ? Mathf.Min(slashArt.bounds.size.x, slashArt.bounds.size.y) * 0.38f : 0.38f;

        slash.AddComponent<PersistentHazardTag>();
        CornerSlashMover mover = slash.AddComponent<CornerSlashMover>();
        mover.direction = direction;
        mover.telegraphDuration = 0.35f;
        mover.slashSpeed = speed;
        mover.useCustomSpriteTint = hasCustomSlash;

        activeHazardObjects.Add(slash);
        Destroy(slash, 2.2f);
    }

    // =========================================================================
    // OVERHAULED GIANT SHADOW SWORDS (Lebar & Panjang Terpisah + Hitbox Lebar)
    // =========================================================================
    private IEnumerator FallingShadowSwordsRoutine()
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        int columns = Mathf.Max(3, isBoss ? bossSwordColumns : normalSwordColumns);
        float fallSpeed = isBoss ? 17.5f : 14.0f;
        float waveInterval = isBoss ? 1.05f : 1.25f;

        float totalWidth = arenaMaxX - arenaMinX;
        float colWidth = totalWidth / columns;
        float effectiveBladeWidth = Mathf.Clamp(giantSwordWidth, 0.8f, colWidth * 0.95f);
        float effectiveSwordHeight = Mathf.Max(2.5f, giantSwordHeight);

        float elapsed = 0f;
        int waveParity = 0;

        while (elapsed < 10f)
        {
            for (int c = 0; c < columns; c++)
            {
                if (c % 2 == waveParity)
                {
                    float xPos = arenaMinX + (c + 0.5f) * colWidth;
                    SpawnGiantShadowSword(xPos, effectiveBladeWidth, effectiveSwordHeight, fallSpeed);
                }
            }

            waveParity = 1 - waveParity;
            yield return new WaitForSeconds(waveInterval);
            elapsed += waveInterval;
        }
    }

    private void SpawnGiantShadowSword(float xPos, float targetBladeWidth, float targetHeight, float fallSpeed)
    {
        GameObject sword = new GameObject("GiantShadowSword");
        sword.transform.position = new Vector3(xPos, arenaMaxY + (targetHeight * 0.38f), 0f);
        sword.tag = "Bullet";

        bool hasCustomSword = giantSwordSprite != null;
        Sprite swordArt = hasCustomSword ? giantSwordSprite : GetShadowSwordSprite();

        SpriteRenderer sr = sword.AddComponent<SpriteRenderer>();
        sr.sprite = swordArt;
        sr.sortingOrder = 6;

        float bladeRatio = hasCustomSword ? Mathf.Clamp(giantSwordBladeWidthRatio, 0.15f, 1.0f) : 0.85f;
        float spriteW = swordArt != null ? swordArt.bounds.size.x : 1f;
        float spriteH = swordArt != null ? swordArt.bounds.size.y : 1f;

        float scaleX = (spriteW * bladeRatio) > 0.0001f
            ? targetBladeWidth / (spriteW * bladeRatio)
            : targetBladeWidth;
        float scaleY = spriteH > 0.0001f
            ? targetHeight / spriteH
            : targetHeight;

        sword.transform.localScale = new Vector3(scaleX, scaleY, 1f);

        BoxCollider2D col = sword.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(spriteW * bladeRatio * 0.92f, spriteH * 0.88f);
        col.offset = new Vector2(0f, -spriteH * 0.03f);

        GameObject warnLine = CreateSwordLaneTelegraph(xPos, targetBladeWidth * 0.92f);

        sword.AddComponent<PersistentHazardTag>();
        FallingSwordMover mover = sword.AddComponent<FallingSwordMover>();
        mover.telegraphTime = 0.45f;
        mover.fallSpeed = fallSpeed;
        mover.destroyBelowY = arenaMinY - (targetHeight * 0.65f);
        mover.warningLineObj = warnLine;

        activeHazardObjects.Add(sword);
    }

    private GameObject CreateSwordLaneTelegraph(float xPos, float laneWidth)
    {
        GameObject lineObj = new GameObject("GiantSwordTelegraph");
        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.sharedMaterial = GetLaserMaterial();
        lr.useWorldSpace = true;
        lr.sortingOrder = 4;
        lr.positionCount = 2;
        lr.SetPosition(0, new Vector3(xPos, arenaMaxY, 0f));
        lr.SetPosition(1, new Vector3(xPos, arenaMinY, 0f));
        lr.startWidth = laneWidth;
        lr.endWidth = laneWidth;
        lr.startColor = new Color(0.55f, 0.35f, 0.95f, 0.16f);
        lr.endColor = new Color(0.55f, 0.35f, 0.95f, 0.08f);

        activeHazardObjects.Add(lineObj);
        return lineObj;
    }

    // =========================================================================
    // PATTERN 1: Burst + Side Bullets (Stinger untuk Bee / Dark Energy untuk Servant & Lainnya)
    // =========================================================================
    private IEnumerator BurstAndSideRoutine(Transform playerTarget, bool useTimeStop)
    {
        PlayerHeartController heart = BattleManager.Instance != null
            ? BattleManager.Instance.playerHeart
            : FindFirstObjectByType<PlayerHeartController>();

        if (useTimeStop && heart != null) heart.FreezeMovement(3f);

        bool useBeeStinger = IsBeeMob() && stingerSprite != null;
        float arenaCenterX = (arenaMinX + arenaMaxX) * 0.5f;
        float baseAnchorY = GetAnchorPosition().y;
        float elapsed = 0f;
        float attackCycleTimer = 0.45f;
        int subStep = 0;
        bool midFreezeTriggered = false;

        while (elapsed < 9.8f)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            attackCycleTimer += dt;

            if (useTimeStop && !midFreezeTriggered && elapsed >= 5f)
            {
                midFreezeTriggered = true;
                if (heart != null) heart.FreezeMovement(3f);
            }

            float hoverX = arenaCenterX + Mathf.Sin(elapsed * 1.85f) * 2.9f;
            float hoverY = Mathf.Clamp(baseAnchorY + Mathf.Sin(elapsed * 3.7f) * 0.55f, 0.6f, arenaMaxY - 0.6f);
            transform.position = Vector3.Lerp(transform.position, new Vector3(hoverX, hoverY, 0f), dt * 7f);

            if (subStep == 0 && attackCycleTimer >= 0.45f)
            {
                attackCycleTimer = 0f;
                subStep = 1;

                if (playerTarget != null)
                {
                    Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
                    float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;

                    for (int i = -1; i <= 1; i++)
                    {
                        float angle = (baseAngle + i * 18f) * Mathf.Deg2Rad;
                        Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                        if (useBeeStinger)
                            SpawnStingerBullet(transform.position, dir, 4.8f);
                        else
                            SpawnDarkEnergyBullet(transform.position, dir, 4.8f, Color.white);
                    }
                }
            }
            else if (subStep == 1 && attackCycleTimer >= 0.65f)
            {
                attackCycleTimer = 0f;
                subStep = 0;

                for (int j = 0; j < 2; j++)
                {
                    bool fromLeft = Random.value > 0.5f;
                    float spawnX = fromLeft ? arenaMinX : arenaMaxX;
                    float spawnY = Random.Range(arenaMinY + 0.4f, arenaMaxY - 0.4f);
                    Vector2 dir = fromLeft ? Vector2.right : Vector2.left;

                    if (useBeeStinger)
                        SpawnStingerBullet(new Vector3(spawnX, spawnY, 0f), dir, Random.Range(4.2f, 5.4f));
                    else
                        SpawnDarkEnergyBullet(new Vector3(spawnX, spawnY, 0f), dir, Random.Range(4.2f, 5.4f), Color.white);
                }
            }

            yield return null;
        }

        if (defaultAnchor != null)
            yield return StartCoroutine(SmoothMoveTo(GetAnchorPosition(), 0.28f));
    }

    // =========================================================================
    // OBJECT POOLING & CUSTOM BULLET SPAWNERS (Dark Energy + Trail & Stinger)
    // =========================================================================
    public void PrewarmBulletPool(int count)
    {
        if (bulletPrefab == null) return;
        for (int i = 0; i < count; i++)
        {
            GameObject go = Instantiate(bulletPrefab, Vector3.zero, Quaternion.identity, poolContainer);
            go.tag = "Bullet";
            if (go.TryGetComponent(out Rigidbody2D rb))
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = false;
            }
            PooledBullet p = go.AddComponent<PooledBullet>();
            p.ownerPool = this;
            p.spriteRenderer = go.GetComponent<SpriteRenderer>();
            if (p.spriteRenderer != null) p.defaultSprite = p.spriteRenderer.sprite;
            p.defaultScale = go.transform.localScale;
            go.SetActive(false);
            bulletPool.Enqueue(p);
        }
    }

    public void EraseBulletsInCone(Vector2 origin, Vector2 forwardDir, float radius, float halfAngleDeg)
    {
        float sqrRadius = radius * radius;
        Vector2 normForward = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : Vector2.up;

        for (int i = activeBullets.Count - 1; i >= 0; i--)
        {
            PooledBullet b = activeBullets[i];
            if (b == null || !b.gameObject.activeSelf) continue;

            Vector2 toBullet = (Vector2)b.transform.position - origin;
            if (toBullet.sqrMagnitude <= sqrRadius)
            {
                float angle = Vector2.Angle(normForward, toBullet.normalized);
                if (angle <= halfAngleDeg)
                {
                    ReturnBulletToPool(b, i);
                }
            }
        }
    }

    private PooledBullet SpawnDarkEnergyBullet(Vector3 pos, Vector2 direction, float speed, Color fallbackTint)
    {
        PooledBullet b = SpawnPooledBullet(pos, direction, speed, fallbackTint);
        if (b == null) return null;

        if (darkEnergySprite != null && b.spriteRenderer != null)
        {
            b.spriteRenderer.sprite = darkEnergySprite;
            b.spriteRenderer.color = Color.white;
            b.transform.localScale = GetUniformNormalizedScale(darkEnergySprite, darkEnergySize);
            b.spinSprite = true;
            b.spinSpeed = 240f;
            b.rotateToDirection = false;
        }

        if (darkEnergyTrailSprite != null)
        {
            EnsureBulletTrail(b);
            b.trailRenderer.sprite = darkEnergyTrailSprite;
            b.trailRenderer.color = Color.white;
            b.trailObj.transform.localScale = GetUniformNormalizedScale(darkEnergyTrailSprite, darkEnergyTrailSize);
            b.trailBackOffset = trailBackOffset;
            b.trailAngleOffset = trailAngleOffset;

            Vector2 normDir = direction.normalized;
            b.trailObj.transform.position = pos - (Vector3)(normDir * trailBackOffset);
            float dirAngle = Mathf.Atan2(normDir.y, normDir.x) * Mathf.Rad2Deg;
            b.trailObj.transform.rotation = Quaternion.Euler(0f, 0f, dirAngle + trailAngleOffset);
            b.trailObj.SetActive(true);
        }

        return b;
    }

    private PooledBullet SpawnStingerBullet(Vector3 pos, Vector2 direction, float speed)
    {
        PooledBullet b = SpawnPooledBullet(pos, direction, speed, Color.white);
        if (b == null) return null;

        if (stingerSprite != null && b.spriteRenderer != null)
        {
            b.spriteRenderer.sprite = stingerSprite;
            b.spriteRenderer.color = Color.white;
            b.transform.localScale = GetUniformNormalizedScale(stingerSprite, stingerSize);
            b.spinSprite = false;
            b.rotateToDirection = true;
            b.directionAngleOffset = stingerAngleOffset;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            b.transform.rotation = Quaternion.Euler(0f, 0f, angle + stingerAngleOffset);
        }

        return b;
    }

    private void EnsureBulletTrail(PooledBullet b)
    {
        if (b.trailObj != null) return;

        GameObject trail = new GameObject("DarkEnergyTrail");
        trail.transform.SetParent(b.transform, false);

        SpriteRenderer tr = trail.AddComponent<SpriteRenderer>();
        if (b.spriteRenderer != null)
        {
            tr.sortingLayerID = b.spriteRenderer.sortingLayerID;
            tr.sortingOrder = b.spriteRenderer.sortingOrder - 1;
        }
        else
        {
            tr.sortingOrder = 4;
        }

        b.trailObj = trail;
        b.trailRenderer = tr;
    }

    private PooledBullet SpawnPooledBullet(Vector3 pos, Vector2 direction, float speed, Color tint)
    {
        if (bulletPrefab == null) return null;

        PooledBullet pooled = null;
        while (bulletPool.Count > 0 && pooled == null)
        {
            pooled = bulletPool.Dequeue();
        }

        if (pooled == null)
        {
            GameObject go = Instantiate(bulletPrefab, pos, Quaternion.identity, poolContainer);
            go.tag = "Bullet";

            if (go.TryGetComponent(out Rigidbody2D rb))
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = false;
            }

            pooled = go.AddComponent<PooledBullet>();
            pooled.ownerPool = this;
            pooled.spriteRenderer = go.GetComponent<SpriteRenderer>();
            if (pooled.spriteRenderer != null)
                pooled.defaultSprite = pooled.spriteRenderer.sprite;
            pooled.defaultScale = go.transform.localScale;
        }

        pooled.transform.position = pos;
        pooled.transform.rotation = Quaternion.identity;
        pooled.transform.localScale = pooled.defaultScale;
        pooled.direction = direction.normalized;
        pooled.speed = speed;
        pooled.lifeTimer = 0f;
        pooled.maxLife = 4.2f;
        pooled.isHoming = false;
        pooled.homingTarget = null;
        pooled.hasCircleBound = false;
        pooled.spinSprite = false;
        pooled.rotateToDirection = false;

        if (pooled.trailObj != null) pooled.trailObj.SetActive(false);

        if (pooled.spriteRenderer != null)
        {
            if (pooled.defaultSprite != null) pooled.spriteRenderer.sprite = pooled.defaultSprite;
            pooled.spriteRenderer.color = tint;
        }

        pooled.gameObject.SetActive(true);
        activeBullets.Add(pooled);
        return pooled;
    }

    public void ReturnBulletToPool(PooledBullet bullet)
    {
        if (bullet == null) return;
        int idx = activeBullets.IndexOf(bullet);
        if (idx >= 0) activeBullets.RemoveAt(idx);

        if (bullet.trailObj != null) bullet.trailObj.SetActive(false);
        bullet.transform.rotation = Quaternion.identity;
        bullet.spinSprite = false;
        bullet.rotateToDirection = false;

        if (bullet.gameObject.activeSelf)
        {
            bullet.gameObject.SetActive(false);
            bulletPool.Enqueue(bullet);
        }
    }

    private void ReturnBulletToPool(PooledBullet bullet, int activeIndex)
    {
        activeBullets.RemoveAt(activeIndex);
        if (bullet != null)
        {
            if (bullet.trailObj != null) bullet.trailObj.SetActive(false);
            bullet.transform.rotation = Quaternion.identity;
            bullet.spinSprite = false;
            bullet.rotateToDirection = false;

            if (bullet.gameObject.activeSelf)
            {
                bullet.gameObject.SetActive(false);
                bulletPool.Enqueue(bullet);
            }
        }
    }

    private void ReturnAllBulletsToPool()
    {
        for (int i = activeBullets.Count - 1; i >= 0; i--)
        {
            PooledBullet b = activeBullets[i];
            if (b != null)
            {
                if (b.trailObj != null) b.trailObj.SetActive(false);
                b.transform.rotation = Quaternion.identity;
                b.spinSprite = false;
                b.rotateToDirection = false;
                b.gameObject.SetActive(false);
                bulletPool.Enqueue(b);
            }
        }
        activeBullets.Clear();
    }

    // =========================================================================
    // PROCEDURAL SPRITE & MATERIAL GENERATORS (Fallback Jika Slot Kosong)
    // =========================================================================
    private Material GetLaserMaterial()
    {
        if (cachedLaserMaterial != null) return cachedLaserMaterial;
        Shader lineShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
        cachedLaserMaterial = new Material(lineShader);
        return cachedLaserMaterial;
    }

    private Sprite GetBlackoutCircleSprite()
    {
        if (cachedBlackoutCircleSprite != null) return cachedBlackoutCircleSprite;
        int size = 512;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        float holeRadius = 78.4f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                if (dist < holeRadius - 2f)
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                else if (dist <= holeRadius + 2f)
                    tex.SetPixel(x, y, new Color(0.25f, 0.2f, 0.35f, 0.9f));
                else
                    tex.SetPixel(x, y, new Color(0.03f, 0.03f, 0.05f, 0.97f));
            }
        }
        tex.Apply();
        cachedBlackoutCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedBlackoutCircleSprite;
    }

    private Sprite GetWebPuddleSprite()
    {
        if (cachedWebPuddleSprite != null) return cachedWebPuddleSprite;
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        float maxR = size * 0.46f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x - center, y - center);
                float dist = p.magnitude;
                if (dist > maxR)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    float angle = Mathf.Atan2(p.y, p.x);
                    bool isWebLine = (Mathf.Abs(Mathf.Sin(angle * 4f)) < 0.08f) || (Mathf.Abs((dist % 14f) - 7f) < 1.1f);
                    tex.SetPixel(x, y, isWebLine
                        ? new Color(0.75f, 0.72f, 0.85f, 0.75f)
                        : new Color(0.08f, 0.07f, 0.12f, 0.78f));
                }
            }
        }
        tex.Apply();
        cachedWebPuddleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
        return cachedWebPuddleSprite;
    }

    private Sprite GetShadowSwordSprite()
    {
        if (cachedShadowSwordSprite != null) return cachedShadowSwordSprite;
        int w = 64, h = 256;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float normX = Mathf.Abs((x - w * 0.5f) / (w * 0.5f));
                float taper = y < 48 ? (y / 48f) : 1f;
                if (normX <= taper * 0.85f)
                {
                    Color col = normX < 0.25f
                        ? new Color(0.55f, 0.45f, 0.85f, 0.95f)
                        : new Color(0.09f, 0.08f, 0.14f, 0.95f);
                    tex.SetPixel(x, y, col);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        cachedShadowSwordSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
        return cachedShadowSwordSprite;
    }

    private Sprite GetCrescentSlashSprite()
    {
        if (cachedCrescentSlashSprite != null) return cachedCrescentSlashSprite;
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 c1 = new Vector2(54f, 64f);
        Vector2 c2 = new Vector2(36f, 64f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                bool insideOuter = Vector2.Distance(p, c1) < 52f && x > 54f;
                bool outsideInner = Vector2.Distance(p, c2) > 54f;
                if (insideOuter && outsideInner)
                    tex.SetPixel(x, y, new Color(0.35f, 0.72f, 1f, 0.92f));
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();
        cachedCrescentSlashSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
        return cachedCrescentSlashSprite;
    }

    private void OnDestroy()
    {
        if (cachedLaserMaterial != null) Destroy(cachedLaserMaterial);
        if (cachedBlackoutCircleSprite != null && cachedBlackoutCircleSprite.texture != null)
            Destroy(cachedBlackoutCircleSprite.texture);
        if (cachedWebPuddleSprite != null && cachedWebPuddleSprite.texture != null)
            Destroy(cachedWebPuddleSprite.texture);
        if (cachedShadowSwordSprite != null && cachedShadowSwordSprite.texture != null)
            Destroy(cachedShadowSwordSprite.texture);
        if (cachedCrescentSlashSprite != null && cachedCrescentSlashSprite.texture != null)
            Destroy(cachedCrescentSlashSprite.texture);
    }
}

public class PooledBullet : MonoBehaviour
{
    [HideInInspector] public EnemyController ownerPool;
    [HideInInspector] public SpriteRenderer spriteRenderer;
    [HideInInspector] public Sprite defaultSprite;
    [HideInInspector] public Vector3 defaultScale = Vector3.one;
    [HideInInspector] public GameObject trailObj;
    [HideInInspector] public SpriteRenderer trailRenderer;

    public Vector2 direction;
    public float speed;
    public float lifeTimer;
    public float maxLife = 4.2f;

    public bool isHoming;
    public Transform homingTarget;
    public float turnRateDegPerSec;
    public float homingRemaining;

    public bool hasCircleBound;
    public Vector2 circleCenter;
    public float circleMaxRadius;

    public bool spinSprite;
    public float spinSpeed = 240f;
    public bool rotateToDirection;
    public float directionAngleOffset;
    public float trailBackOffset = 0.24f;
    public float trailAngleOffset = -90f;

    public void ReturnToPool()
    {
        if (ownerPool != null) ownerPool.ReturnBulletToPool(this);
        else gameObject.SetActive(false);
    }
}

public class WebPuddleZone : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent(out PlayerHeartController heart)) heart.EnterSlowZone();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.TryGetComponent(out PlayerHeartController heart)) heart.ExitSlowZone();
    }
}

public class FallingSwordMover : MonoBehaviour
{
    public float telegraphTime = 0.45f;
    public float fallSpeed = 14.0f;
    public float destroyBelowY = -8f;
    public GameObject warningLineObj;

    private float timer = 0f;
    private SpriteRenderer sr;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < telegraphTime)
        {
            if (sr != null) sr.color = new Color(1f, 1f, 1f, 0.65f);
            transform.position += Vector3.up * (0.45f * Time.deltaTime);
            return;
        }

        if (warningLineObj != null)
        {
            Destroy(warningLineObj);
            warningLineObj = null;
        }

        if (sr != null) sr.color = Color.white;
        transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
        if (transform.position.y < destroyBelowY) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (warningLineObj != null) Destroy(warningLineObj);
    }
}

public class CornerSlashMover : MonoBehaviour
{
    public Vector2 direction;
    public float telegraphDuration = 0.35f;
    public float slashSpeed = 11.5f;
    public bool useCustomSpriteTint = false;

    private float timer = 0f;
    private SpriteRenderer sr;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < telegraphDuration)
        {
            if (sr != null)
            {
                sr.color = useCustomSpriteTint
                    ? new Color(1f, 1f, 1f, 0.45f)
                    : new Color(0.4f, 0.8f, 1f, 0.45f);
            }
            return;
        }

        if (sr != null) sr.color = Color.white;
        transform.position += (Vector3)(direction * (slashSpeed * Time.deltaTime));
    }
}

public class PersistentHazardTag : MonoBehaviour { }
public class ContinuousLaserTag : MonoBehaviour { }