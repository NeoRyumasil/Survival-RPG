using UnityEngine;

namespace Game.Survival.Audio
{
    public class AudioZoneTrigger : MonoBehaviour
    {
        [Tooltip("Tag required on the entering player Collider2D.")]
        [SerializeField] private string _playerTag = "Player";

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

            SurvivalAudioManager.Instance?.SetVoidZone(true);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_playerTag) && !other.CompareTag(_playerTag))
            {
                return;
            }

            SurvivalAudioManager.Instance?.SetVoidZone(false);
        }
    }
}
