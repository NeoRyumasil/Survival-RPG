using System.Collections;
using UnityEngine;

public class BattleAudioManager : MonoBehaviour
{
    public static BattleAudioManager Instance { get; private set; }

    [Header("BGM Clips")]
    public AudioClip bgmNormalBattle;
    public AudioClip bgmSanityBattle;
    public AudioClip bgmBossPhase1;
    public AudioClip bgmBossPhase2;
    public AudioClip bgmVictory;

    [Header("Skill & Combat SFX")]
    public AudioClip sfxBasicSlash;
    public AudioClip sfxShadowStrike;
    public AudioClip sfxDeliriumWhip;
    public AudioClip sfxTumorCharge;
    public AudioClip sfxTumorExplode;

    [Header("Bullet Hell & Accessory SFX")]
    public AudioClip sfxPlayerHit;
    public AudioClip sfxFreeHitBlock;
    public AudioClip sfxAccessoryActivate;
    public AudioClip sfxTimeStop;
    public AudioClip sfxConeErase;
    public AudioClip sfxUseItem;
    public AudioClip sfxBossDialogue;

    [Range(0f, 1f)] public float bgmVolume = 0.65f;
    [Range(0f, 1f)] public float sfxVolume = 0.85f;

    private AudioSource bgmSource;
    private AudioSource[] sfxPool;
    private int sfxCursor = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.volume = bgmVolume;

        // Pool 8 AudioSource agar SFX tidak mengalokasikan komponen baru saat bullet hell
        sfxPool = new AudioSource[8];
        for (int i = 0; i < sfxPool.Length; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            sfxPool[i] = src;
        }
    }

    public void PlayBattleBGM(AudioClip clip, float fadeTime = 0.35f)
    {
        if (clip == null || bgmSource.clip == clip) return;
        StartCoroutine(SwitchBGMRoutine(clip, fadeTime));
    }

    private IEnumerator SwitchBGMRoutine(AudioClip nextClip, float fadeTime)
    {
        float half = Mathf.Max(0.05f, fadeTime * 0.5f);
        float startVol = bgmSource.volume;

        if (bgmSource.isPlaying)
        {
            for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
            {
                bgmSource.volume = Mathf.Lerp(startVol, 0f, t / half);
                yield return null;
            }
        }

        bgmSource.clip = nextClip;
        bgmSource.Play();

        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            bgmSource.volume = Mathf.Lerp(0f, bgmVolume, t / half);
            yield return null;
        }
        bgmSource.volume = bgmVolume;
    }

    public void PlaySFX(AudioClip clip, float pitchVariation = 0.05f)
    {
        if (clip == null || sfxPool == null) return;
        AudioSource src = sfxPool[sfxCursor];
        sfxCursor = (sfxCursor + 1) % sfxPool.Length;

        src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        src.PlayOneShot(clip, sfxVolume);
    }
}