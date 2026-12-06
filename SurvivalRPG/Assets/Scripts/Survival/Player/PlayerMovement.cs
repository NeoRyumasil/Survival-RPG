using Game.Survival.Player.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Survival.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMovement : MonoBehaviour
    {
        private const float MovementThresholdSqr = 0.0001f;

        [Header("Movement")]
        [Tooltip("Overworld movement speed in units per second.")]
        [SerializeField, Min(0f)] private float _moveSpeed = 5f;

        [Header("Input")]
        [Tooltip("2D Move InputActionReference (e.g., from IA_Survival.inputactions). Takes priority when assigned.")]
        [SerializeField] private InputActionReference _moveActionRef;

        [Tooltip("Customizable inline InputAction (Vector2) editable in the Inspector when Move Action Ref is unassigned.")]
        [SerializeField] private InputAction _customMoveAction = new InputAction(
            name: "Move",
            type: InputActionType.Value,
            expectedControlType: "Vector2");

        private Rigidbody2D _rb;
        private InputAction _activeMoveAction;
        private bool _isMovementEnabled = true;

        public Vector2 MoveInput { get; private set; }

        public bool IsMoving => MoveInput.sqrMagnitude > MovementThresholdSqr;

        public bool IsMovementEnabled => _isMovementEnabled;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _activeMoveAction = ResolveMoveAction();
        }

        private void OnValidate()
        {
            _moveSpeed = Mathf.Max(0f, _moveSpeed);
        }

        private void OnEnable()
        {
            _activeMoveAction = ResolveMoveAction();
            _activeMoveAction?.Enable();
        }

        private void OnDisable()
        {
            _activeMoveAction?.Disable();
            MoveInput = Vector2.zero;

            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
        }

        private void Update()
        {
            if (IsMovementBlocked() || _activeMoveAction == null)
            {
                MoveInput = Vector2.zero;
                return;
            }

            Vector2 rawInput = _activeMoveAction.ReadValue<Vector2>();
            MoveInput = rawInput.sqrMagnitude > 1f ? rawInput.normalized : rawInput;
        }

        private void FixedUpdate()
        {
            if (IsMovementBlocked())
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            _rb.linearVelocity = MoveInput * _moveSpeed;
        }

        private bool IsMovementBlocked()
        {
            return !_isMovementEnabled
                || Time.timeScale == 0f
                || (InventoryController.Instance != null && InventoryController.Instance.IsOpen);
        }

        public void SetMovementEnabled(bool isEnabled)
        {
            _isMovementEnabled = isEnabled;

            if (!_isMovementEnabled)
            {
                MoveInput = Vector2.zero;

                if (_rb != null)
                {
                    _rb.linearVelocity = Vector2.zero;
                }
            }
        }

        private InputAction ResolveMoveAction()
        {
            return _moveActionRef != null && _moveActionRef.action != null
                ? _moveActionRef.action
                : _customMoveAction;
        }
    }
}
