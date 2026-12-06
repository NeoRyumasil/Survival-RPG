using Game.Survival.Story;
using UnityEngine;

namespace Game.Survival.Audio
{
    public class PlayerFootstepAudio : MonoBehaviour
    {
        private const float VelocityEpsilonSqr = 0.000001f;

        [Header("References")]
        [Tooltip("Optional Rigidbody2D used to read linearVelocity. Auto-assigned if empty.")]
        [SerializeField] private Rigidbody2D _rb;

        [Header("Footstep Settings")]
        [Tooltip("Time interval in seconds between consecutive footstep sounds while moving.")]
        [SerializeField, Min(0.05f)] private float _stepInterval = 0.38f;

        [Tooltip("Minimum movement speed required to play footsteps.")]
        [SerializeField, Min(0f)] private float _movementThreshold = 0.05f;

        private Vector3 _lastPosition;
        private float _stepTimer;

        private void Reset()
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
            }
        }

        private void Awake()
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
            }

            _lastPosition = transform.position;
        }

        private void OnValidate()
        {
            _stepInterval = Mathf.Max(0.05f, _stepInterval);
            _movementThreshold = Mathf.Max(0f, _movementThreshold);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _stepTimer = 0f;
        }

        private void Update()
        {
            if (Time.timeScale == 0f ||
                (DialogueUIController.Instance != null && DialogueUIController.Instance.IsDialogueActive))
            {
                _stepTimer = 0f;
                _lastPosition = transform.position;
                return;
            }

            Vector2 velocity = ReadMovementVelocity();
            _lastPosition = transform.position;

            bool isMoving = velocity.sqrMagnitude > _movementThreshold * _movementThreshold;
            if (!isMoving)
            {
                _stepTimer = _stepInterval * 0.6f;
                return;
            }

            _stepTimer += Time.deltaTime;
            if (_stepTimer >= _stepInterval)
            {
                _stepTimer = 0f;
                SurvivalAudioManager.Instance?.PlayFootstep();
            }
        }

        private Vector2 ReadMovementVelocity()
        {
            Vector2 velocity = _rb != null ? _rb.linearVelocity : Vector2.zero;

            if (velocity.sqrMagnitude <= VelocityEpsilonSqr && Time.deltaTime > 0f)
            {
                Vector3 displacement = transform.position - _lastPosition;
                if (displacement.sqrMagnitude > 0f)
                {
                    velocity = (Vector2)(displacement / Time.deltaTime);
                }
            }

            return velocity;
        }
    }
}
