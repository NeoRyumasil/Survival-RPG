using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerHeartController : MonoBehaviour
{
    [Header("Movement Speed (Touhou Style)")]
    public float normalMoveSpeed = 7.5f;
    public float focusMoveSpeed = 3.2f;
    public GameObject focusHitboxDot;

    [Header("Combat & Spawn")]
    public float laserTickInterval = 0.15f;
    public Transform spawnPoint;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveInput;
    private bool isPhaseShieldActive;
    private bool isFrozen;
    private bool abilityUsedThisBattle;
    private float speedMultiplier = 1f;
    private int activeSlowZones = 0;

    private Coroutine freezeCoroutine;
    private Coroutine hitFlashCoroutine;

    // Melacak cooldown per objek hazard (bukan global) agar serangan cepat/bersamaan tetap masuk semua
    private readonly Dictionary<int, float> hazardNextHitTime = new Dictionary<int, float>();

    // Batas lingkaran saat fase Blackout Circle
    private bool hasCircleClamp;
    private Vector2 circleCenter;
    private float circleMaxRadius;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
    }

    public void ResetForNewBattle()
    {
        abilityUsedThisBattle = false;
        speedMultiplier = 1f;
        activeSlowZones = 0;
        hasCircleClamp = false;
        ResetPosition();
    }

    public void ResetPosition()
    {
        if (freezeCoroutine != null) StopCoroutine(freezeCoroutine);
        if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);

        isFrozen = false;
        activeSlowZones = 0;
        hasCircleClamp = false;
        isPhaseShieldActive = false;
        speedMultiplier = 1f;
        hazardNextHitTime.Clear();

        transform.position = spawnPoint != null ? spawnPoint.position : new Vector3(-3f, -0.2f, 0f);
        UpdateVisualTint();
        if (focusHitboxDot != null) focusHitboxDot.SetActive(false);
    }

    public void SetCircleConstraint(bool active, Vector2 center, float radius)
    {
        hasCircleClamp = active;
        circleCenter = center;
        circleMaxRadius = radius;
        if (active)
        {
            transform.position = new Vector3(center.x, center.y - (radius * 0.45f), 0f);
        }
    }

    public void EnterSlowZone()
    {
        activeSlowZones++;
        UpdateVisualTint();
    }

    public void ExitSlowZone()
    {
        activeSlowZones = Mathf.Max(0, activeSlowZones - 1);
        UpdateVisualTint();
    }

    public void FreezeMovement(float duration)
    {
        if (freezeCoroutine != null) StopCoroutine(freezeCoroutine);
        freezeCoroutine = StartCoroutine(FreezeRoutine(duration));
    }

    private IEnumerator FreezeRoutine(float duration)
    {
        isFrozen = true;
        rb.linearVelocity = Vector2.zero;
        UpdateVisualTint();

        yield return new WaitForSeconds(duration);

        isFrozen = false;
        UpdateVisualTint();
        freezeCoroutine = null;
    }

    private void UpdateVisualTint()
    {
        if (spriteRenderer == null) return;
        if (isPhaseShieldActive)
            spriteRenderer.color = new Color(0.4f, 0.9f, 1f, 0.65f);
        else if (isFrozen)
            spriteRenderer.color = new Color(0.45f, 0.85f, 1f, 1f);
        else if (activeSlowZones > 0)
            spriteRenderer.color = new Color(0.75f, 0.55f, 0.95f, 1f);
        else
            spriteRenderer.color = Color.white;
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (isFrozen)
        {
            moveInput = Vector2.zero;
            return;
        }

        float x = 0f;
        float y = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;

        moveInput = new Vector2(x, y).normalized;

        bool isFocusing = Keyboard.current.leftShiftKey.isPressed;
        if (focusHitboxDot != null) focusHitboxDot.SetActive(isFocusing);

        if (Keyboard.current.xKey.wasPressedThisFrame && !abilityUsedThisBattle)
        {
            if (BattleManager.Instance != null && BattleManager.Instance.TryActivateAccessoryAbility(this))
            {
                abilityUsedThisBattle = true;
            }
        }
    }

    private void FixedUpdate()
    {
        if (isFrozen)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        bool isFocusing = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        float baseSpeed = isFocusing ? focusMoveSpeed : normalMoveSpeed;
        float puddleSlowFactor = activeSlowZones > 0 ? 0.45f : 1f;

        rb.linearVelocity = moveInput * (baseSpeed * speedMultiplier * puddleSlowFactor);

        if (hasCircleClamp)
        {
            Vector2 pos = rb.position;
            Vector2 offset = pos - circleCenter;
            if (offset.magnitude > circleMaxRadius)
            {
                rb.position = circleCenter + offset.normalized * circleMaxRadius;
            }
        }
    }

    public void ActivateSpeedBoost(float multiplier, float duration)
    {
        StartCoroutine(SpeedBoostRoutine(multiplier, duration));
    }

    private IEnumerator SpeedBoostRoutine(float multiplier, float duration)
    {
        speedMultiplier = multiplier;
        if (spriteRenderer != null && !isFrozen) spriteRenderer.color = Color.green;
        yield return new WaitForSeconds(duration);
        speedMultiplier = 1f;
        UpdateVisualTint();
    }

    public void ActivatePhaseShield(float duration)
    {
        StartCoroutine(PhaseShieldRoutine(duration));
    }

    private IEnumerator PhaseShieldRoutine(float duration)
    {
        isPhaseShieldActive = true;
        UpdateVisualTint();
        yield return new WaitForSeconds(duration);
        isPhaseShieldActive = false;
        UpdateVisualTint();
    }

    public void EraseNearbyBullets(float radius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Bullet")) continue;
            if (hit.GetComponent<PersistentHazardTag>() != null) continue;

            if (hit.TryGetComponent(out PooledBullet pooled))
                pooled.ReturnToPool();
            else
                Destroy(hit.gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHazardContact(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        HandleHazardContact(other);
    }

    private void HandleHazardContact(Collider2D other)
    {
        // Kebal hanya jika skill aktif aksesoris Night Plate (Phase Shield) sedang menyala
        if (isPhaseShieldActive) return;

        if (!other.CompareTag("Bullet") && !other.CompareTag("Enemy")) return;

        bool isPersistent = other.GetComponent<PersistentHazardTag>() != null || other.CompareTag("Enemy");

        if (!isPersistent)
        {
            // Peluru biasa: langsung hilang dan beri damage tanpa jeda sama sekali
            if (other.TryGetComponent(out PooledBullet pooled))
                pooled.ReturnToPool();
            else
                Destroy(other.gameObject);

            ApplyDamageAndFlash();
            return;
        }

        // Serangan menembus (Slash, Sword, Ramming) atau Laser:
        // Gunakan timer per objek (InstanceID) sehingga objek berbeda langsung memberi damage bersamaan
        int hazardId = other.GetInstanceID();
        if (hazardNextHitTime.TryGetValue(hazardId, out float nextAllowedTime) && Time.time < nextAllowedTime)
        {
            return;
        }

        bool isContinuousLaser = other.GetComponent<ContinuousLaserTag>() != null;
        float perObjectInterval = isContinuousLaser ? laserTickInterval : 0.45f;
        hazardNextHitTime[hazardId] = Time.time + perObjectInterval;

        ApplyDamageAndFlash();
    }

    private void ApplyDamageAndFlash()
    {
        if (BattleManager.Instance != null)
            BattleManager.Instance.DamagePlayerFromCurrentEnemy();

        if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = StartCoroutine(HitVisualFlash());
    }

    private IEnumerator HitVisualFlash()
    {
        if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 0.7f);
        yield return new WaitForSeconds(0.08f);
        UpdateVisualTint();
        hitFlashCoroutine = null;
    }
}