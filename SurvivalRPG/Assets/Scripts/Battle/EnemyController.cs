using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyController : MonoBehaviour
{
    private enum MobDifficultyTier { Normal, Sanity, Boss }

    [Header("Data & References")]
    public BattleMobData currentMobData;
    public GameObject bulletPrefab;
    public Transform defaultAnchor;

    [Header("Arena Bounds (Sesuai BattleBoxGroup)")]
    public float arenaMinX = -7.8f;
    public float arenaMaxX = 1.8f;
    public float arenaMinY = -3.8f;
    public float arenaMaxY = 3.8f;

    [HideInInspector] public int currentHP;

    private SpriteRenderer spriteRenderer;
    private Coroutine attackCoroutine;
    private int patternIndex = 0;
    private bool unlockedKeeperPattern4 = false;

    private readonly List<GameObject> activeHazardObjects = new List<GameObject>();
    private GameObject activeBlackoutOverlay;

    // Object Pool & Centralized Batch Updater (Mencegah lag saat bullet sangat banyak)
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

        GameObject poolObj = new GameObject("PooledBulletsContainer");
        poolObj.transform.SetParent(transform.parent, false);
        poolContainer = poolObj.transform;
    }

    private void Update()
    {
        if (activeBullets.Count == 0) return;

        float dt = Time.deltaTime;
        float cullMinX = arenaMinX - 0.8f;
        float cullMaxX = arenaMaxX + 0.8f;
        float cullMinY = arenaMinY - 0.8f;
        float cullMaxY = arenaMaxY + 0.8f;

        for (int i = activeBullets.Count - 1; i >= 0; i--)
        {
            PooledBullet b = activeBullets[i];
            if (b == null || !b.gameObject.activeSelf)
            {
                activeBullets.RemoveAt(i);
                continue;
            }

            b.lifeTimer += dt;
            if (b.lifeTimer >= b.maxLife)
            {
                ReturnBulletToPool(b, i);
                continue;
            }

            // Logika Homing jika bertipe Homing
            if (b.isHoming && b.homingRemaining > 0f && b.homingTarget != null)
            {
                b.homingRemaining -= dt;
                Vector2 desiredDir = ((Vector2)b.homingTarget.position - (Vector2)b.transform.position).normalized;
                float maxRadians = b.turnRateDegPerSec * Mathf.Deg2Rad * dt;
                b.direction = Vector3.RotateTowards(b.direction, desiredDir, maxRadians, 0f).normalized;
            }

            Vector3 nextPos = b.transform.position + (Vector3)(b.direction * (b.speed * dt));
            b.transform.position = nextPos;

            // Cek batas lingkaran untuk Blackout Circle
            if (b.hasCircleBound && Vector2.Distance(nextPos, b.circleCenter) > b.circleMaxRadius)
            {
                ReturnBulletToPool(b, i);
                continue;
            }

            // Culling otomatis begitu peluru keluar dari kotak arena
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
            if (data.enemySprite != null) spriteRenderer.sprite = data.enemySprite;
            spriteRenderer.color = Color.white;
        }

        transform.localScale = new Vector3(data.enemyScale.x, data.enemyScale.y, 1f);
        if (defaultAnchor != null) transform.position = defaultAnchor.position;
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
    // BOSS PHASE 2: UMBRAL ABOMINATION (6 Pola Serangan Intensitas Boss)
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
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        ClearAllHazards();
        ReturnAllBulletsToPool();

        if (BattleManager.Instance != null && BattleManager.Instance.playerHeart != null)
        {
            BattleManager.Instance.playerHeart.SetCircleConstraint(false, Vector2.zero, 0f);
        }

        if (defaultAnchor != null) transform.position = defaultAnchor.position;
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
    // PHASE 2 - PATTERN 5: Fast Double-Combo Ramming
    // =========================================================================
    private IEnumerator FastDoubleRammingRoutine(Transform playerTarget)
    {
        for (int combo = 0; combo < 4; combo++)
        {
            if (playerTarget == null) yield break;

            // Serbuan 1: Vertikal dari atas
            float topStartX = Mathf.Clamp(playerTarget.position.x, arenaMinX + 1.0f, arenaMaxX - 1.0f);
            Vector3 startPos1 = new Vector3(topStartX, arenaMaxY - 0.75f, 0f);
            transform.position = startPos1;

            spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 1f);
            yield return new WaitForSeconds(0.28f);
            spriteRenderer.color = Color.white;

            Vector2 dir1 = (playerTarget.position - startPos1).normalized;
            float t1 = 0f;
            while (t1 < 0.42f)
            {
                t1 += Time.deltaTime;
                transform.position = ClampInsideArena(transform.position + (Vector3)(dir1 * (18.5f * Time.deltaTime)));
                yield return null;
            }

            // Serbuan 2: Horizontal menyambar player
            yield return new WaitForSeconds(0.1f);
            if (playerTarget == null) yield break;

            bool spawnOnLeft = playerTarget.position.x > (arenaMinX + arenaMaxX) * 0.5f;
            float sideX = spawnOnLeft ? arenaMinX + 0.75f : arenaMaxX - 0.75f;
            float sideY = Mathf.Clamp(playerTarget.position.y, arenaMinY + 0.75f, arenaMaxY - 0.75f);
            Vector3 startPos2 = new Vector3(sideX, sideY, 0f);
            transform.position = startPos2;

            spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 1f);
            yield return new WaitForSeconds(0.25f);
            spriteRenderer.color = Color.white;

            Vector2 dir2 = (playerTarget.position - startPos2).normalized;
            float t2 = 0f;
            while (t2 < 0.45f)
            {
                t2 += Time.deltaTime;
                transform.position = ClampInsideArena(transform.position + (Vector3)(dir2 * (19.5f * Time.deltaTime)));
                yield return null;
            }

            if (defaultAnchor != null) transform.position = defaultAnchor.position;
            yield return new WaitForSeconds(0.35f);
        }
    }

    private Vector3 ClampInsideArena(Vector3 pos)
    {
        return new Vector3(
            Mathf.Clamp(pos.x, arenaMinX + 0.5f, arenaMaxX - 0.5f),
            Mathf.Clamp(pos.y, arenaMinY + 0.5f, arenaMaxY - 0.5f),
            pos.z
        );
    }

    // =========================================================================
    // PHASE 2 - PATTERN 6: Free-Moving Boss + 2 Lasers (Dengan Jeda 2 Detik)
    // =========================================================================
    private IEnumerator DualLaserAndRandomBulletsRoutine(Transform playerTarget)
    {
        // Laser 1: Statis menembak lurus ke bawah dari posisi boss
        CreateLaserBeamObject("StaticDownLaser", out LineRenderer staticOuter, out LineRenderer staticCore, out EdgeCollider2D staticCol);

        // Laser 2: Melengkung mengejar arah player dari titik keluar yang sama pada boss
        CreateLaserBeamObject("CurvingAimLaser", out LineRenderer curveOuter, out LineRenderer curveCore, out EdgeCollider2D curveCol);

        float aimAngle = -90f;
        float elapsed = 0f;
        float bulletSpawnTimer = 0f;

        // Durasi siklus laser: 0.65s peringatan -> 1.8s tembak -> 2.0s jeda mati
        float telegraphDuration = 0.65f;
        float fireDuration = 1.8f;
        float cooldownDuration = 2.0f;
        float cyclePeriod = telegraphDuration + fireDuration + cooldownDuration;

        int lastState = -1; // 0 = Telegraph, 1 = Firing, 2 = Cooldown (Off)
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

            // Boss tetap bergerak bebas di area atas-tengah stage
            float moveX = arenaCenterX + Mathf.Sin(elapsed * 1.45f) * 3.1f;
            float moveY = 1.55f + Mathf.Cos(elapsed * 2.1f) * 1.15f;
            Vector3 emitterOrigin = new Vector3(moveX, moveY, 0f);
            transform.position = emitterOrigin;

            // Tentukan fase siklus saat ini
            float cycleTime = elapsed % cyclePeriod;
            int currentState = cycleTime < telegraphDuration ? 0
                             : cycleTime < (telegraphDuration + fireDuration) ? 1
                             : 2;

            // Terapkan perubahan visual & collider hanya saat fase berganti
            if (currentState != lastState)
            {
                lastState = currentState;
                if (currentState == 0)
                {
                    // Mulai bidik awal ke arah posisi player saat ini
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
                    // Laser menyala penuh dan melukai player
                    SetLaserState(staticOuter, staticCore, staticCol, true, true);
                    SetLaserState(curveOuter, curveCore, curveCol, true, true);
                }
                else
                {
                    // Jeda 2 detik: laser mati total agar player aman berpindah posisi
                    SetLaserState(staticOuter, staticCore, staticCol, false, false);
                    SetLaserState(curveOuter, curveCore, curveCol, false, false);
                }
            }

            // Perbarui posisi garis laser hanya saat sedang Telegraph (0) atau Firing (1)
            if (currentState != 2)
            {
                // --- LASER 1: Lurus ke bawah ---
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

                // --- LASER 2: Melengkung mengejar player ---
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

            // Peluru merah acak tetap muncul sepanjang fase untuk merecoki player
            if (bulletSpawnTimer >= 0.36f)
            {
                bulletSpawnTimer = 0f;
                SpawnHarassingRedBullets(3);
            }

            yield return null;
        }

        ClearAllHazards();
        if (defaultAnchor != null) transform.position = defaultAnchor.position;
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
            // Tampilan laser penuh saat menembak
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
            // Garis bidik tipis sebagai peringatan sebelum laser meledak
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

    private void ActivateLaserVisuals(LineRenderer outerBeam, LineRenderer coreBeam, EdgeCollider2D edgeCol)
    {
        edgeCol.enabled = true;
        outerBeam.startWidth = 0.42f;
        outerBeam.endWidth = 0.36f;
        outerBeam.startColor = new Color(0.12f, 0.52f, 1f, 0.92f);
        outerBeam.endColor = new Color(0.25f, 0.78f, 1f, 0.92f);

        coreBeam.startWidth = 0.15f;
        coreBeam.endWidth = 0.12f;
        coreBeam.startColor = Color.white;
        coreBeam.endColor = new Color(0.75f, 0.95f, 1f, 1f);
    }

    private void SpawnHarassingRedBullets(int count)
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

            SpawnPooledBullet(spawnPos, dir, Random.Range(5.2f, 7.2f), new Color(1f, 0.22f, 0.25f, 1f));
        }
    }

    // =========================================================================
    // SHARED PATTERNS (Kecepatan & Jumlah Bullet Disesuaikan Sanity vs Boss)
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

                PooledBullet b = SpawnPooledBullet(burstOrigin, dir, bulletSpeed, Color.white);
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

    private IEnumerator WebPuddleAndHomingRoutine(Transform playerTarget)
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        int puddleCount = isBoss ? 6 : 5;
        int homingCount = isBoss ? 3 : 2;
        float homingSpeed = isBoss ? 5.6f : 4.5f;
        int sideBulletCount = isBoss ? 7 : 4;
        float sideMinSpeed = isBoss ? 5.2f : 4.0f;
        float sideMaxSpeed = isBoss ? 7.0f : 5.4f;
        float waveInterval = isBoss ? 0.95f : 1.25f;

        for (int i = 0; i < puddleCount; i++)
        {
            float px = Random.Range(arenaMinX + 1.0f, arenaMaxX - 1.0f);
            float py = Random.Range(arenaMinY + 0.9f, arenaMaxY - 1.2f);
            CreateWebPuddle(new Vector3(px, py, 0f), Random.Range(1.45f, 1.95f));
        }

        float elapsed = 0f;
        while (elapsed < 10f)
        {
            if (playerTarget != null)
            {
                for (int h = 0; h < homingCount; h++)
                {
                    float offsetX = (h - (homingCount - 1) * 0.5f) * 0.7f;
                    Vector3 spawnPos = transform.position + new Vector3(offsetX, -0.3f, 0f);
                    Vector2 initDir = (playerTarget.position - spawnPos).normalized;

                    PooledBullet hom = SpawnPooledBullet(spawnPos, initDir, homingSpeed, new Color(0.55f, 0.85f, 1f, 1f));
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
                SpawnPooledBullet(new Vector3(sx, sy, 0f), dir, Random.Range(sideMinSpeed, sideMaxSpeed), Color.white);
            }

            yield return new WaitForSeconds(waveInterval);
            elapsed += waveInterval;
        }
    }

    private void CreateWebPuddle(Vector3 pos, float diameter)
    {
        GameObject puddle = new GameObject("WebPuddle");
        puddle.transform.position = pos;
        puddle.transform.localScale = new Vector3(diameter, diameter, 1f);

        SpriteRenderer sr = puddle.AddComponent<SpriteRenderer>();
        sr.sprite = GetWebPuddleSprite();
        sr.sortingOrder = -5;

        CircleCollider2D col = puddle.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.45f;

        puddle.AddComponent<WebPuddleZone>();
        activeHazardObjects.Add(puddle);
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

                // Jika Boss, luncurkan juga tebasan dari sudut berseberangan secara bersamaan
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
        slash.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
        slash.tag = "Bullet";

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sprite = GetCrescentSlashSprite();
        sr.sortingOrder = 7;

        CircleCollider2D col = slash.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.38f;

        slash.AddComponent<PersistentHazardTag>();
        CornerSlashMover mover = slash.AddComponent<CornerSlashMover>();
        mover.direction = direction;
        mover.telegraphDuration = 0.35f;
        mover.slashSpeed = speed;

        activeHazardObjects.Add(slash);
        Destroy(slash, 2.2f);
    }

    private IEnumerator FallingShadowSwordsRoutine()
    {
        bool isBoss = GetDifficultyTier() == MobDifficultyTier.Boss;
        int columns = isBoss ? 9 : 7;
        float fallSpeed = isBoss ? 18.0f : 14.5f;
        float waveInterval = isBoss ? 0.92f : 1.15f;

        float totalWidth = arenaMaxX - arenaMinX;
        float colWidth = totalWidth / columns;
        float swordHeight = 6.2f;

        float elapsed = 0f;
        int waveParity = 0;

        while (elapsed < 10f)
        {
            for (int c = 0; c < columns; c++)
            {
                if (c % 2 == waveParity)
                {
                    float xPos = arenaMinX + (c + 0.5f) * colWidth;
                    SpawnGiantShadowSword(xPos, colWidth * 0.82f, swordHeight, fallSpeed);
                }
            }

            waveParity = 1 - waveParity;
            yield return new WaitForSeconds(waveInterval);
            elapsed += waveInterval;
        }
    }

    private void SpawnGiantShadowSword(float xPos, float width, float height, float fallSpeed)
    {
        GameObject sword = new GameObject("GiantShadowSword");
        sword.transform.position = new Vector3(xPos, arenaMaxY + (height * 0.35f), 0f);
        sword.transform.localScale = new Vector3(width, height, 1f);
        sword.tag = "Bullet";

        SpriteRenderer sr = sword.AddComponent<SpriteRenderer>();
        sr.sprite = GetShadowSwordSprite();
        sr.sortingOrder = 6;

        BoxCollider2D col = sword.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.75f, 0.92f);

        sword.AddComponent<PersistentHazardTag>();
        FallingSwordMover mover = sword.AddComponent<FallingSwordMover>();
        mover.telegraphTime = 0.4f;
        mover.fallSpeed = fallSpeed;
        mover.destroyBelowY = arenaMinY - (height * 0.6f);

        activeHazardObjects.Add(sword);
    }

    // =========================================================================
    // NORMAL MOB PATTERNS (Lebih Lambat & Jumlah Bullet Lebih Sedikit)
    // =========================================================================
    private IEnumerator BurstAndSideRoutine(Transform playerTarget, bool useTimeStop)
    {
        PlayerHeartController heart = BattleManager.Instance != null
            ? BattleManager.Instance.playerHeart
            : FindFirstObjectByType<PlayerHeartController>();

        if (useTimeStop && heart != null) heart.FreezeMovement(3f);

        float elapsed = 0f;
        bool midFreezeTriggered = false;

        while (elapsed < 10f)
        {
            if (useTimeStop && !midFreezeTriggered && elapsed >= 5f)
            {
                midFreezeTriggered = true;
                if (heart != null) heart.FreezeMovement(3f);
            }

            // Normal mob: hanya 3 peluru menyebar dengan kecepatan lambat (3.3f)
            if (playerTarget != null)
            {
                Vector2 toPlayer = (playerTarget.position - transform.position).normalized;
                float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;

                for (int i = -1; i <= 1; i++)
                {
                    float angle = (baseAngle + i * 18f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    SpawnPooledBullet(transform.position, dir, 3.3f, Color.white);
                }
            }

            yield return new WaitForSeconds(0.85f);
            elapsed += 0.85f;

            // Normal mob: hanya 2 peluru dari samping dengan kecepatan lambat (2.8f - 3.8f)
            for (int j = 0; j < 2; j++)
            {
                bool fromLeft = Random.value > 0.5f;
                float spawnX = fromLeft ? arenaMinX : arenaMaxX;
                float spawnY = Random.Range(arenaMinY + 0.4f, arenaMaxY - 0.4f);
                Vector2 dir = fromLeft ? Vector2.right : Vector2.left;
                SpawnPooledBullet(new Vector3(spawnX, spawnY, 0f), dir, Random.Range(2.8f, 3.8f), Color.white);
            }

            yield return new WaitForSeconds(1.05f);
            elapsed += 1.05f;
        }
    }

    private IEnumerator PackRammingRoutine(Transform playerTarget)
    {
        Vector2[] waveStartOffsets = new Vector2[]
        {
            new Vector2(-3f, 2.8f),
            new Vector2(-7.2f, -1.2f),
            new Vector2(1.2f, 1.5f)
        };

        for (int wave = 0; wave < waveStartOffsets.Length; wave++)
        {
            if (playerTarget == null) yield break;

            Vector3 startPos = new Vector3(waveStartOffsets[wave].x, waveStartOffsets[wave].y, 0f);
            transform.position = startPos;

            Vector2 dashDir = (playerTarget.position - startPos).normalized;
            Vector2 perpendicular = new Vector2(-dashDir.y, dashDir.x);

            ClearAllHazards();
            float spacing = 1.55f;
            GameObject leftMember = CreatePackMember(startPos + (Vector3)(perpendicular * spacing));
            GameObject rightMember = CreatePackMember(startPos - (Vector3)(perpendicular * spacing));

            SetPackTint(new Color(1f, 0.45f, 0.45f, 1f));
            yield return new WaitForSeconds(0.65f);
            SetPackTint(Color.white);

            // Normal mob: kecepatan ramming lebih lambat (8.4f)
            float dashTime = 0.95f;
            float dashSpeed = 8.4f;
            float t = 0f;

            while (t < dashTime)
            {
                t += Time.deltaTime;
                Vector3 step = (Vector3)(dashDir * (dashSpeed * Time.deltaTime));
                transform.position += step;
                if (leftMember != null) leftMember.transform.position += step;
                if (rightMember != null) rightMember.transform.position += step;
                yield return null;
            }

            ClearAllHazards();
            yield return new WaitForSeconds(0.55f);
        }

        if (defaultAnchor != null) transform.position = defaultAnchor.position;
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

    private IEnumerator SingleRammingRoutine(Transform playerTarget)
    {
        for (int i = 0; i < 3; i++)
        {
            if (playerTarget == null) yield break;

            Vector2 dashDir = (playerTarget.position - transform.position).normalized;
            yield return new WaitForSeconds(0.6f);

            // Normal mob: kecepatan ramming lebih lambat (7.8f)
            float t = 0f;
            while (t < 0.85f)
            {
                t += Time.deltaTime;
                transform.position += (Vector3)(dashDir * (7.8f * Time.deltaTime));
                yield return null;
            }

            if (defaultAnchor != null) transform.position = defaultAnchor.position;
            yield return new WaitForSeconds(0.6f);
        }
    }

    // =========================================================================
    // OBJECT POOLING UNTUK BULLET HELL RINGAN TANPA GC SPIKE
    // =========================================================================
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

            // Nonaktifkan simulasi fisika Rigidbody2D pada peluru biasa agar jauh lebih ringan
            if (go.TryGetComponent(out Rigidbody2D rb))
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = false;
            }

            pooled = go.AddComponent<PooledBullet>();
            pooled.ownerPool = this;
            pooled.spriteRenderer = go.GetComponent<SpriteRenderer>();
        }

        pooled.transform.position = pos;
        pooled.direction = direction.normalized;
        pooled.speed = speed;
        pooled.lifeTimer = 0f;
        pooled.maxLife = 4.2f;
        pooled.isHoming = false;
        pooled.homingTarget = null;
        pooled.hasCircleBound = false;

        if (pooled.spriteRenderer != null) pooled.spriteRenderer.color = tint;

        pooled.gameObject.SetActive(true);
        activeBullets.Add(pooled);
        return pooled;
    }

    public void ReturnBulletToPool(PooledBullet bullet)
    {
        if (bullet == null) return;
        int idx = activeBullets.IndexOf(bullet);
        if (idx >= 0) activeBullets.RemoveAt(idx);

        if (bullet.gameObject.activeSelf)
        {
            bullet.gameObject.SetActive(false);
            bulletPool.Enqueue(bullet);
        }
    }

    private void ReturnBulletToPool(PooledBullet bullet, int activeIndex)
    {
        activeBullets.RemoveAt(activeIndex);
        if (bullet != null && bullet.gameObject.activeSelf)
        {
            bullet.gameObject.SetActive(false);
            bulletPool.Enqueue(bullet);
        }
    }

    private void ReturnAllBulletsToPool()
    {
        for (int i = activeBullets.Count - 1; i >= 0; i--)
        {
            PooledBullet b = activeBullets[i];
            if (b != null)
            {
                b.gameObject.SetActive(false);
                bulletPool.Enqueue(b);
            }
        }
        activeBullets.Clear();
    }

    // =========================================================================
    // PROCEDURAL SPRITE & MATERIAL GENERATORS (Cached Sekali Pakai)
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
}

public class PooledBullet : MonoBehaviour
{
    [HideInInspector] public EnemyController ownerPool;
    [HideInInspector] public SpriteRenderer spriteRenderer;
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
    public float telegraphTime = 0.4f;
    public float fallSpeed = 14.5f;
    public float destroyBelowY = -8f;

    private float timer = 0f;
    private SpriteRenderer sr;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < telegraphTime)
        {
            if (sr != null) sr.color = new Color(1f, 1f, 1f, 0.55f);
            return;
        }

        if (sr != null) sr.color = Color.white;
        transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
        if (transform.position.y < destroyBelowY) Destroy(gameObject);
    }
}

public class CornerSlashMover : MonoBehaviour
{
    public Vector2 direction;
    public float telegraphDuration = 0.35f;
    public float slashSpeed = 11.5f;

    private float timer = 0f;
    private SpriteRenderer sr;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < telegraphDuration)
        {
            if (sr != null) sr.color = new Color(0.4f, 0.8f, 1f, 0.45f);
            return;
        }

        if (sr != null) sr.color = Color.white;
        transform.position += (Vector3)(direction * (slashSpeed * Time.deltaTime));
    }
}

public class PersistentHazardTag : MonoBehaviour { }
public class ContinuousLaserTag : MonoBehaviour { }