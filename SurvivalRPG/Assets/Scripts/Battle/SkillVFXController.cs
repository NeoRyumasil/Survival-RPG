using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SkillVFXController : MonoBehaviour
{
    [Header("Target")]
    public Transform enemyTarget;

    [Header("Attack & Shadow Strike Sprites")]
    public Sprite slashSprite;
    public Sprite shadowAuraSprite;

    [Header("Delirium Frames (Isi 3 Sprite: 1, 2, 3)")]
    public Sprite[] deliriumFrames;
    public float deliriumFrameInterval = 0.08f;

    [Header("Tumor Frames (Isi 5 Sprite: 1-4 Charge, 5 Ledakan)")]
    public Sprite[] tumorFrames;
    public float tumorChargeFrameInterval = 0.12f;

    [Header("Ukuran Efek dalam Unit Arena (Normalisasi Otomatis)")]
    public float slashSize = 2.6f;
    public float tentacleSize = 2.4f;
    public float blackholeSize = 2.6f;
    public float explosionSize = 3.8f;

    [Header("Debug Test (Tekan 1-4 saat Play Mode)")]
    public bool enableDebugTestKeys = true;

    private void Update()
    {
        if (!enableDebugTestKeys) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame)
            PlaySkillVFX("attack", hit => Debug.Log($"[VFX Test] Attack Hit #{hit + 1}"));

        if (kb.digit2Key.wasPressedThisFrame)
            PlaySkillVFX("shadow", hit => Debug.Log($"[VFX Test] Shadow Strike Hit #{hit + 1}"));

        if (kb.digit3Key.wasPressedThisFrame)
            PlaySkillVFX("delirium", hit => Debug.Log($"[VFX Test] Delirium Tentacle #{hit + 1}"));

        if (kb.digit4Key.wasPressedThisFrame)
            PlaySkillVFX("tumor", hit => Debug.Log($"[VFX Test] Tumor Explosion Hit #{hit + 1}"));
    }

    public Coroutine PlaySkillVFX(string skillId, Action<int> onHitCallback, Action onComplete = null)
    {
        return StartCoroutine(ExecuteSkillRoutine(skillId, onHitCallback, onComplete));
    }

    private IEnumerator ExecuteSkillRoutine(string skillId, Action<int> onHitCallback, Action onComplete)
    {
        Vector3 targetPos = enemyTarget != null ? enemyTarget.position : new Vector3(-3f, 2f, 0f);
        string key = string.IsNullOrEmpty(skillId) ? "attack" : skillId.Trim().ToLowerInvariant();

        if (key.Contains("shadow"))
        {
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxShadowStrike);
            Sprite chosenShadow = shadowAuraSprite != null ? shadowAuraSprite : slashSprite;
            GameObject slash = CreateVFXObject("ShadowSlashVFX", chosenShadow, targetPos, slashSize * 1.15f, 12);

            if (shadowAuraSprite == null && slash.TryGetComponent(out SpriteRenderer sr))
                sr.color = new Color(0.75f, 0.45f, 1f, 1f);

            onHitCallback?.Invoke(0);
            yield return AnimateSlash(slash.transform, 0.35f);
            Destroy(slash);
        }
        else if (key.Contains("delirium"))
        {
            float[] xOffsets = { -1.25f, -0.42f, 0.42f, 1.25f };
            for (int i = 0; i < 4; i++)
            {
                BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxDeliriumWhip);
                Vector3 spawnPos = targetPos + new Vector3(xOffsets[i], -0.35f, 0f);
                float tiltZ = (i % 2 == 0) ? -14f : 14f;

                StartCoroutine(PlayDeliriumSingleTentacle(spawnPos, tiltZ));
                onHitCallback?.Invoke(i);

                yield return new WaitForSeconds(0.16f);
            }
            yield return new WaitForSeconds(0.25f);
        }
        else if (key.Contains("tumor"))
        {
            yield return PlayTumorSequence(targetPos, onHitCallback);
        }
        else
        {
            BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxBasicSlash);
            GameObject slash = CreateVFXObject("BasicSlashVFX", slashSprite, targetPos, slashSize, 12);
            onHitCallback?.Invoke(0);
            yield return AnimateSlash(slash.transform, 0.30f);
            Destroy(slash);
        }

        onComplete?.Invoke();
    }

    private IEnumerator PlayDeliriumSingleTentacle(Vector3 pos, float angleZ)
    {
        if (deliriumFrames == null || deliriumFrames.Length == 0) yield break;

        GameObject go = CreateVFXObject("DeliriumTentacleVFX", deliriumFrames[0], pos, tentacleSize, 12);
        go.transform.rotation = Quaternion.Euler(0f, 0f, angleZ);
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();

        for (int f = 0; f < deliriumFrames.Length; f++)
        {
            if (deliriumFrames[f] != null)
            {
                sr.sprite = deliriumFrames[f];
                go.transform.localScale = GetNormalizedScale(deliriumFrames[f], tentacleSize);
            }
            yield return new WaitForSeconds(deliriumFrameInterval);
        }

        float fadeTime = 0.12f;
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            sr.color = new Color(1f, 1f, 1f, 1f - (t / fadeTime));
            yield return null;
        }

        Destroy(go);
    }

    private IEnumerator PlayTumorSequence(Vector3 targetPos, Action<int> onHitCallback)
    {
        if (tumorFrames == null || tumorFrames.Length == 0)
        {
            onHitCallback?.Invoke(0);
            yield break;
        }

        BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxTumorCharge);
        GameObject go = CreateVFXObject("TumorVFX", tumorFrames[0], targetPos, blackholeSize * 0.5f, 12);
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();

        int chargeFrameCount = Mathf.Max(1, tumorFrames.Length - 1);
        float elapsed = 0f;
        float frameTimer = 0f;
        int currentFrame = 0;
        float chargeDuration = 3.0f;

        while (elapsed < chargeDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            frameTimer += dt;

            if (frameTimer >= tumorChargeFrameInterval)
            {
                frameTimer = 0f;
                currentFrame = (currentFrame + 1) % chargeFrameCount;
                if (tumorFrames[currentFrame] != null) sr.sprite = tumorFrames[currentFrame];
            }

            float progress = elapsed / chargeDuration;
            float targetWorldSize = Mathf.Lerp(blackholeSize * 0.55f, blackholeSize, progress) + Mathf.Sin(elapsed * 20f) * 0.12f;
            go.transform.localScale = GetNormalizedScale(sr.sprite, targetWorldSize);
            yield return null;
        }

        BattleAudioManager.Instance?.PlaySFX(BattleAudioManager.Instance.sfxTumorExplode);
        Sprite finalBlastSprite = tumorFrames[tumorFrames.Length - 1];
        if (finalBlastSprite != null) sr.sprite = finalBlastSprite;
        sr.sortingOrder = 13;

        onHitCallback?.Invoke(0);

        float explodeDuration = 0.42f;
        for (float t = 0f; t < explodeDuration; t += Time.deltaTime)
        {
            float p = t / explodeDuration;
            float blastSize = Mathf.Lerp(blackholeSize, explosionSize, p);
            go.transform.localScale = GetNormalizedScale(sr.sprite, blastSize);

            if (p > 0.45f)
            {
                float alpha = 1f - ((p - 0.45f) / 0.55f);
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
            yield return null;
        }

        Destroy(go);
    }

    private Vector3 GetNormalizedScale(Sprite sprite, float targetWorldSize)
    {
        if (sprite == null) return Vector3.one * targetWorldSize;
        Vector2 size = sprite.bounds.size;
        float maxSide = Mathf.Max(size.x, size.y);
        float scale = maxSide > 0.0001f ? targetWorldSize / maxSide : targetWorldSize;
        return new Vector3(scale, scale, 1f);
    }

    private GameObject CreateVFXObject(string objName, Sprite sprite, Vector3 pos, float targetWorldSize, int sortingOrder)
    {
        GameObject go = new GameObject(objName);
        go.transform.position = pos;
        go.transform.localScale = GetNormalizedScale(sprite, targetWorldSize);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        return go;
    }

    private IEnumerator AnimateSlash(Transform mainSlash, float duration)
    {
        float t = 0f;
        Vector3 startScale = mainSlash.localScale * 0.8f;
        Vector3 endScale = mainSlash.localScale * 1.15f;
        mainSlash.rotation = Quaternion.Euler(0f, 0f, 25f);

        while (t < duration)
        {
            t += Time.deltaTime;
            float p = t / duration;
            mainSlash.localScale = Vector3.Lerp(startScale, endScale, p);
            mainSlash.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(25f, -35f, p));
            yield return null;
        }
    }
}