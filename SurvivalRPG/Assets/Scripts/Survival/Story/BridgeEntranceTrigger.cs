using UnityEngine;

namespace Game.Survival.Story
{
    public class BridgeEntranceTrigger : MonoBehaviour
    {
        [Tooltip("BridgewatcherNPCController to notify when the player enters the bridge entrance. Auto-resolved from parent if empty.")]
        [SerializeField] private BridgewatcherNPCController _bridgewatcher;

        [Tooltip("Tag required on the entering player Collider2D.")]
        [SerializeField] private string _playerTag = "Player";

        private void Awake()
        {
            if (_bridgewatcher == null)
            {
                _bridgewatcher = GetComponentInParent<BridgewatcherNPCController>();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_playerTag) && !other.CompareTag(_playerTag))
            {
                return;
            }

            _bridgewatcher?.TriggerFromBridge(other.transform);
        }
    }
}
