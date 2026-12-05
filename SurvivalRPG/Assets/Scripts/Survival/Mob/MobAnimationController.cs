using UnityEngine;

namespace Game.Survival.Mob
{
    public enum MobAnimationMode
    {
        TwoDirectionalFlip = 0,
        FourDirectionalBlendTree = 1
    }

    public class MobAnimationController : MonoBehaviour
    {
        private const float VelocityEpsilonSqr = 0.000001f;

        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");

        [Header("Mode")]
        [Tooltip("TwoDirectionalFlip flips SpriteRenderer.flipX horizontally; FourDirectionalBlendTree drives MoveX/MoveY Blend Trees.")]
        [SerializeField] private MobAnimationMode _animationMode = MobAnimationMode.TwoDirectionalFlip;

        [Header("References")]
        [Tooltip("Animator controlling mob clips or Blend Trees (compatible with AnimatorOverrideController). Auto-assigned if empty.")]
        [SerializeField] private Animator _animator;

        [Tooltip("SpriteRenderer flipped horizontally in TwoDirectionalFlip mode. Auto-assigned if empty.")]
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Tooltip("Optional Rigidbody2D used to read linearVelocity automatically.")]
        [SerializeField] private Rigidbody2D _rb;

        [Header("Settings")]
        [Tooltip("True if the default sprite artwork faces right (used in TwoDirectionalFlip mode).")]
        [SerializeField] private bool _facesRightByDefault = true;

        [Tooltip("Minimum movement speed required to treat the mob as moving.")]
        [SerializeField, Min(0f)] private float _movementThreshold = 0.05f;

        [Tooltip("When enabled, automatically reads movement each frame in Update().")]
        [SerializeField] private bool _autoReadMovement = true;

        private Vector2 _lastMoveDirection = Vector2.down;
        private Vector3 _lastPosition;

        public Vector2 LastMoveDirection => _lastMoveDirection;

        private void Reset()
        {
            CacheComponents();
        }

        private void Awake()
        {
            CacheComponents();
            _lastPosition = transform.position;
        }

        private void OnValidate()
        {
            _movementThreshold = Mathf.Max(0f, _movementThreshold);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
        }

        private void Start()
        {
            _lastPosition = transform.position;
            UpdateAnimation(Vector2.zero);
        }

        private void Update()
        {
            if (!_autoReadMovement)
            {
                return;
            }

            Vector2 moveVelocity = ReadMovementVelocity();
            UpdateAnimation(moveVelocity);
            _lastPosition = transform.position;
        }

        public void UpdateAnimation(Vector2 moveDirection)
        {
            bool isMoving = moveDirection.sqrMagnitude > _movementThreshold * _movementThreshold;

            if (_animationMode == MobAnimationMode.TwoDirectionalFlip)
            {
                if (Mathf.Abs(moveDirection.x) > _movementThreshold && _spriteRenderer != null)
                {
                    _spriteRenderer.flipX = _facesRightByDefault
                        ? (moveDirection.x < 0f)
                        : (moveDirection.x > 0f);
                }
            }

            if (_animator == null || _animator.runtimeAnimatorController == null || !_animator.isActiveAndEnabled)
            {
                return;
            }

            _animator.SetBool(IsMovingHash, isMoving);

            if (_animationMode == MobAnimationMode.FourDirectionalBlendTree)
            {
                if (isMoving)
                {
                    _lastMoveDirection = moveDirection.normalized;
                }

                _animator.SetFloat(MoveXHash, _lastMoveDirection.x);
                _animator.SetFloat(MoveYHash, _lastMoveDirection.y);
            }
        }

        private void CacheComponents()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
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
