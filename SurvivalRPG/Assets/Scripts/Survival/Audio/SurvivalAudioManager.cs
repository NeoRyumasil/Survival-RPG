using System.Collections;
using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Audio
{
    public class SurvivalAudioManager : MonoBehaviour
    {
        public static SurvivalAudioManager Instance { get; private set; }

        [Header("Managers")]
        [Tooltip("DayCycleManager driving phase BGM transitions. Auto-found if empty.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Header("Audio Sources (Auto-Created if Empty)")]
        [SerializeField] private AudioSource _bgmSource;
        [SerializeField] private AudioSource _ambienceSource;
        [SerializeField] private AudioSource _sfxSource;

        [Header("BGM Clips")]
        [SerializeField] private AudioClip _dayBgm;
        [Tooltip("Falls back to Day BGM if unassigned.")]
        [SerializeField] private AudioClip _duskBgm;
        [Tooltip("Falls back to Day BGM if unassigned.")]
        [SerializeField] private AudioClip _nightBgm;
        [SerializeField] private AudioClip _voidBgm;

        [Header("Ambience Clips")]
        [SerializeField] private AudioClip _overworldAmbience;
        [SerializeField] private AudioClip _voidAmbience;

        [Header("SFX Clips")]
        [SerializeField] private AudioClip _footstepClip;
        [SerializeField] private AudioClip[] _monsterGrowlClips;
        [SerializeField] private AudioClip[] _lowSanityClips;
        [SerializeField] private AudioClip _uiClickClip;

        [Header("Volume Controls")]
        [SerializeField, Range(0f, 1f)] private float _bgmVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _ambienceVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float _sfxVolume = 0.8f;

        [Header("Transitions")]
        [SerializeField, Min(0f)] private float _defaultFadeDuration = 1.2f;

        private Coroutine _bgmFadeCoroutine;
        private Coroutine _ambienceFadeCoroutine;
        private bool _isInVoidZone;
        private bool _isSubscribed;

        public bool IsInVoidZone => _isInVoidZone;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[SurvivalAudioManager] Multiple SurvivalAudioManager instances detected in the scene.", this);
            }
            else
            {
                Instance = this;
            }

            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            EnsureAudioSources();
        }

        private void OnValidate()
        {
            _bgmVolume = Mathf.Clamp01(_bgmVolume);
            _ambienceVolume = Mathf.Clamp01(_ambienceVolume);
            _sfxVolume = Mathf.Clamp01(_sfxVolume);
            _defaultFadeDuration = Mathf.Max(0f, _defaultFadeDuration);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            TimeOfDay initialPhase = _dayCycleManager != null ? _dayCycleManager.CurrentPhase : TimeOfDay.Day;
            PlayBgm(GetPhaseBgm(initialPhase), _defaultFadeDuration);

            if (_overworldAmbience != null)
            {
                PlayAmbience(_overworldAmbience, _defaultFadeDuration);
            }
        }

        /// <summary>
        /// Smoothly crossfades BGM to the specified clip using unscaled real time.
        /// </summary>
        public void PlayBgm(AudioClip clip, float fadeDuration = 1.2f)
        {
            if (_bgmSource == null)
            {
                return;
            }

            if (clip == null)
            {
                StopBgm(fadeDuration);
                return;
            }

            if (_bgmSource.clip == clip && _bgmSource.isPlaying)
            {
                return;
            }

            if (_bgmFadeCoroutine != null)
            {
                StopCoroutine(_bgmFadeCoroutine);
                _bgmFadeCoroutine = null;
            }

            if (fadeDuration <= 0f || !isActiveAndEnabled)
            {
                _bgmSource.clip = clip;
                _bgmSource.volume = _bgmVolume;
                _bgmSource.Play();
                return;
            }

            _bgmFadeCoroutine = StartCoroutine(FadeToClipRoutine(_bgmSource, clip, _bgmVolume, fadeDuration, () => _bgmFadeCoroutine = null));
        }

        /// <summary>
        /// Smoothly fades out and stops the active BGM track.
        /// </summary>
        public void StopBgm(float fadeDuration = 1.2f)
        {
            if (_bgmSource == null)
            {
                return;
            }

            if (_bgmFadeCoroutine != null)
            {
                StopCoroutine(_bgmFadeCoroutine);
                _bgmFadeCoroutine = null;
            }

            if (fadeDuration <= 0f || !_bgmSource.isPlaying || !isActiveAndEnabled)
            {
                _bgmSource.Stop();
                _bgmSource.volume = 0f;
                return;
            }

            _bgmFadeCoroutine = StartCoroutine(FadeOutAndStopRoutine(_bgmSource, fadeDuration, () => _bgmFadeCoroutine = null));
        }

        /// <summary>
        /// Smoothly crossfades environmental ambience to the specified clip using unscaled real time.
        /// </summary>
        public void PlayAmbience(AudioClip clip, float fadeDuration = 1.2f)
        {
            if (_ambienceSource == null)
            {
                return;
            }

            if (clip == null)
            {
                StopAmbience(fadeDuration);
                return;
            }

            if (_ambienceSource.clip == clip && _ambienceSource.isPlaying)
            {
                return;
            }

            if (_ambienceFadeCoroutine != null)
            {
                StopCoroutine(_ambienceFadeCoroutine);
                _ambienceFadeCoroutine = null;
            }

            if (fadeDuration <= 0f || !isActiveAndEnabled)
            {
                _ambienceSource.clip = clip;
                _ambienceSource.volume = _ambienceVolume;
                _ambienceSource.Play();
                return;
            }

            _ambienceFadeCoroutine = StartCoroutine(FadeToClipRoutine(_ambienceSource, clip, _ambienceVolume, fadeDuration, () => _ambienceFadeCoroutine = null));
        }

        /// <summary>
        /// Smoothly fades out and stops the active ambience track.
        /// </summary>
        public void StopAmbience(float fadeDuration = 1.2f)
        {
            if (_ambienceSource == null)
            {
                return;
            }

            if (_ambienceFadeCoroutine != null)
            {
                StopCoroutine(_ambienceFadeCoroutine);
                _ambienceFadeCoroutine = null;
            }

            if (fadeDuration <= 0f || !_ambienceSource.isPlaying || !isActiveAndEnabled)
            {
                _ambienceSource.Stop();
                _ambienceSource.volume = 0f;
                return;
            }

            _ambienceFadeCoroutine = StartCoroutine(FadeOutAndStopRoutine(_ambienceSource, fadeDuration, () => _ambienceFadeCoroutine = null));
        }

        /// <summary>
        /// Plays a one-shot SFX clip with optional volume scaling and slight random pitch variation.
        /// </summary>
        public void PlaySfx(AudioClip clip, float volume = 1f, float pitchJitter = 0.08f)
        {
            if (_sfxSource == null || clip == null)
            {
                return;
            }

            float jitter = Mathf.Abs(pitchJitter);
            _sfxSource.pitch = jitter > 0f ? 1f + Random.Range(-jitter, jitter) : 1f;
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume) * _sfxVolume);
        }

        /// <summary>
        /// Switches between Overworld day-cycle audio and Void biome audio.
        /// </summary>
        public void SetVoidZone(bool inVoid)
        {
            if (_isInVoidZone == inVoid)
            {
                return;
            }

            _isInVoidZone = inVoid;

            if (_isInVoidZone)
            {
                if (_voidBgm != null)
                {
                    PlayBgm(_voidBgm, _defaultFadeDuration);
                }

                if (_voidAmbience != null)
                {
                    PlayAmbience(_voidAmbience, _defaultFadeDuration);
                }
            }
            else
            {
                TimeOfDay currentPhase = _dayCycleManager != null ? _dayCycleManager.CurrentPhase : TimeOfDay.Day;
                PlayBgm(GetPhaseBgm(currentPhase), _defaultFadeDuration);

                if (_overworldAmbience != null)
                {
                    PlayAmbience(_overworldAmbience, _defaultFadeDuration);
                }
                else
                {
                    StopAmbience(_defaultFadeDuration);
                }
            }
        }

        public void PlayFootstep()
        {
            PlaySfx(_footstepClip, 0.7f, 0.08f);
        }

        public void PlayRandomMonsterGrowl()
        {
            AudioClip clip = GetRandomValidClip(_monsterGrowlClips);
            PlaySfx(clip, 1f, 0.08f);
        }

        public void PlayRandomLowSanitySfx()
        {
            AudioClip clip = GetRandomValidClip(_lowSanityClips);
            PlaySfx(clip, 0.9f, 0.06f);
        }

        public void PlayUiClick()
        {
            PlaySfx(_uiClickClip, 0.8f, 0.04f);
        }

        private void EnsureAudioSources()
        {
            if (_bgmSource == null)
            {
                _bgmSource = CreateChildAudioSource("BGM_Source", loop: true);
            }
            else
            {
                ConfigureAudioSource(_bgmSource, loop: true);
            }

            if (_ambienceSource == null)
            {
                _ambienceSource = CreateChildAudioSource("Ambience_Source", loop: true);
            }
            else
            {
                ConfigureAudioSource(_ambienceSource, loop: true);
            }

            if (_sfxSource == null)
            {
                _sfxSource = CreateChildAudioSource("SFX_Source", loop: false);
            }
            else
            {
                ConfigureAudioSource(_sfxSource, loop: false);
            }
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            ConfigureAudioSource(source, loop);
            return source;
        }

        private static void ConfigureAudioSource(AudioSource source, bool loop)
        {
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed || _dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnPhaseChanged += HandlePhaseChanged;
            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_dayCycleManager != null)
            {
                _dayCycleManager.OnPhaseChanged -= HandlePhaseChanged;
            }

            _isSubscribed = false;
        }

        private void HandlePhaseChanged(TimeOfDay newPhase)
        {
            if (_isInVoidZone)
            {
                return;
            }

            PlayBgm(GetPhaseBgm(newPhase), _defaultFadeDuration);
        }

        private AudioClip GetPhaseBgm(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Day => _dayBgm,
                TimeOfDay.Dusk => _duskBgm != null ? _duskBgm : _dayBgm,
                TimeOfDay.Night => _nightBgm != null ? _nightBgm : _dayBgm,
                _ => _dayBgm
            };
        }

        private static AudioClip GetRandomValidClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            int validCount = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    validCount++;
                }
            }

            if (validCount == 0)
            {
                return null;
            }

            int targetIndex = Random.Range(0, validCount);
            int current = 0;

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null)
                {
                    continue;
                }

                if (current == targetIndex)
                {
                    return clips[i];
                }

                current++;
            }

            return null;
        }

        private static IEnumerator FadeToClipRoutine(
            AudioSource source,
            AudioClip nextClip,
            float targetVolume,
            float fadeDuration,
            System.Action onFinished)
        {
            const float stepSeconds = 0.02f;
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(stepSeconds);

            bool hadActiveClip = source.isPlaying && source.volume > 0.001f;
            float halfDuration = hadActiveClip ? fadeDuration * 0.5f : fadeDuration;

            if (hadActiveClip && halfDuration > 0f)
            {
                float startVolume = source.volume;
                float elapsed = 0f;

                while (elapsed < halfDuration)
                {
                    elapsed += stepSeconds;
                    source.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / halfDuration));
                    yield return wait;
                }

                source.volume = 0f;
                source.Stop();
            }

            source.clip = nextClip;
            source.volume = 0f;
            source.Play();

            if (halfDuration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < halfDuration)
                {
                    elapsed += stepSeconds;
                    source.volume = Mathf.Lerp(0f, targetVolume, Mathf.Clamp01(elapsed / halfDuration));
                    yield return wait;
                }
            }

            source.volume = targetVolume;
            onFinished?.Invoke();
        }

        private static IEnumerator FadeOutAndStopRoutine(
            AudioSource source,
            float fadeDuration,
            System.Action onFinished)
        {
            const float stepSeconds = 0.02f;
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(stepSeconds);

            float startVolume = source.volume;
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += stepSeconds;
                source.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / fadeDuration));
                yield return wait;
            }

            source.volume = 0f;
            source.Stop();
            source.clip = null;
            onFinished?.Invoke();
        }
    }
}
