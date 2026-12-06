using Game.Survival.Story;
using UnityEngine;

namespace Game.Survival.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class ProximityLoopAudio : MonoBehaviour
    {
        private const float VolumeStopThreshold = 0.001f;

        [Header("Audio Clip")]
        [Tooltip("Looping 2D audio clip played when the player is within Max Distance (e.g., Bees buzzing, Campfire crackling).")]
        [SerializeField] private AudioClip _loopClip;

        [Header("Proximity Attenuation")]
        [Tooltip("Maximum volume reached when the player is within Min Distance.")]
        [SerializeField, Range(0f, 1f)] private float _maxVolume = 0.6f;

        [Tooltip("Distance at which volume reaches Max Volume.")]
        [SerializeField, Min(0f)] private float _minDistance = 1.5f;

        [Tooltip("Maximum distance at which the loop remains audible.")]
        [SerializeField, Min(0.1f)] private float _maxDistance = 8f;

        [Tooltip("Smoothing speed for volume fade changes.")]
        [SerializeField, Min(0.1f)] private float _volumeSmoothSpeed = 8f;

        [Tooltip("Tag used to locate and cache the player Transform.")]
        [SerializeField] private string _playerTag = "Player";

        private AudioSource _audioSource;
        private Transform _playerTransform;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.spatialBlend = 0f;
            _audioSource.loop = true;
            _audioSource.playOnAwake = false;
            _audioSource.clip = _loopClip;
            _audioSource.volume = 0f;

            CachePlayerTransform();
        }

        private void Start()
        {
            if (_playerTransform == null)
            {
                CachePlayerTransform();
            }
        }

        private void OnValidate()
        {
            _maxVolume = Mathf.Clamp01(_maxVolume);
            _minDistance = Mathf.Max(0f, _minDistance);
            _maxDistance = Mathf.Max(_minDistance + 0.1f, _maxDistance);
            _volumeSmoothSpeed = Mathf.Max(0.1f, _volumeSmoothSpeed);
        }

        private void Update()
        {
            if (_audioSource == null || _loopClip == null)
            {
                return;
            }

            bool isPausedOrDialogue = Time.timeScale == 0f ||
                (DialogueUIController.Instance != null && DialogueUIController.Instance.IsDialogueActive);

            float targetVolume = 0f;
            if (!isPausedOrDialogue && _playerTransform != null)
            {
                float distance = Vector2.Distance(transform.position, _playerTransform.position);
                if (distance <= _maxDistance)
                {
                    targetVolume = Mathf.InverseLerp(_maxDistance, _minDistance, distance) * _maxVolume;
                }
            }

            float step = Time.unscaledDeltaTime * _volumeSmoothSpeed;

            if (targetVolume > VolumeStopThreshold)
            {
                if (_audioSource.clip != _loopClip)
                {
                    _audioSource.clip = _loopClip;
                }

                if (!_audioSource.isPlaying)
                {
                    _audioSource.Play();
                }

                _audioSource.volume = Mathf.MoveTowards(_audioSource.volume, targetVolume, step);
            }
            else if (_audioSource.isPlaying)
            {
                _audioSource.volume = Mathf.MoveTowards(_audioSource.volume, 0f, step);
                if (_audioSource.volume <= VolumeStopThreshold)
                {
                    _audioSource.volume = 0f;
                    _audioSource.Pause();
                }
            }
        }

        private void CachePlayerTransform()
        {
            if (string.IsNullOrEmpty(_playerTag))
            {
                return;
            }

            GameObject playerObject = GameObject.FindGameObjectWithTag(_playerTag);
            if (playerObject != null)
            {
                _playerTransform = playerObject.transform;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, _minDistance);

            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, _maxDistance);
        }
    }
}
