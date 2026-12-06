using UnityEngine;

namespace Game.Survival.Player
{
    public class PlayerAnimationController : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

        [Header("References")]
        [Tooltip("Animator controlling the 4-directional Idle/Walk Blend Trees. Auto-assigned from this GameObject if empty.")]
        [SerializeField] private Animator _animator;

        [Tooltip("Optional Rigidbody2D used to read linearVelocity automatically when Read From Rigidbody is enabled.")]
        [SerializeField] private Rigidbody2D _rb;

        [Header("Settings")]
        [Tooltip("Minimum speed or input magnitude required to treat the player as moving.")]
        [SerializeField, Min(0f)] private float _movementThreshold = 0.05f;

        [Tooltip("When enabled, automatically reads Rigidbody2D.linearVelocity in Update().")]
        [SerializeField] private bool _readFromRigidbody = true;

        private Vector2 _lastMoveDirection = Vector2.down;

        public Vector2 LastMoveDirection => _lastMoveDirection;

        private void Reset()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
            }
        }

        private void Awake()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
            }
        }

        private void OnValidate()
        {
            _movementThreshold = Mathf.Max(0f, _movementThreshold);
        }

        private void Start()
        {
            UpdateAnimation(Vector2.zero);
        }

        private void Update()
        {
            if (_readFromRigidbody && _rb != null)
            {
                UpdateAnimation(_rb.linearVelocity);
            }
        }

        public void UpdateAnimation(Vector2 moveDirection)
        {
            if (_animator == null)
            {
                return;
            }

            bool isMoving = moveDirection.sqrMagnitude > _movementThreshold * _movementThreshold;
            _animator.SetBool(IsMovingHash, isMoving);

            if (isMoving)
            {
                _lastMoveDirection = moveDirection.normalized;
            }

            _animator.SetFloat(MoveXHash, _lastMoveDirection.x);
            _animator.SetFloat(MoveYHash, _lastMoveDirection.y);
        }
    }
}
