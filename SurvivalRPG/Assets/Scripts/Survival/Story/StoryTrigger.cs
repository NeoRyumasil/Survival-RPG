using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Survival.Story
{
    public enum TriggerMode
    {
        OnSceneStart = 0,
        OnTriggerEnter2D = 1,
        Manual = 2
    }

    public class StoryTrigger : MonoBehaviour
    {
        [Header("Story Configuration")]
        [Tooltip("DialogueData asset played when this trigger activates.")]
        [SerializeField] private DialogueData _dialogueData;

        [Tooltip("Determines when this story dialogue is triggered.")]
        [SerializeField] private TriggerMode _triggerMode = TriggerMode.OnTriggerEnter2D;

        [Tooltip("If enabled, checks StoryProgressManager so this storyId plays only once per session.")]
        [SerializeField] private bool _playOnlyOnce = true;

        [Tooltip("Delay in real-time seconds before starting dialogue (used only for OnSceneStart).")]
        [SerializeField, Min(0f)] private float _startDelay = 0.3f;

        [Tooltip("Tag required on the entering Collider2D (used only for OnTriggerEnter2D).")]
        [SerializeField] private string _playerTag = "Player";

        [Header("Events")]
        [Tooltip("Invoked after the triggered dialogue finishes.")]
        [SerializeField] private UnityEvent _onDialogueFinished;

        private bool _hasTriggeredInInstance;

        private void OnValidate()
        {
            _startDelay = Mathf.Max(0f, _startDelay);
        }

        private void Start()
        {
            if (_triggerMode == TriggerMode.OnSceneStart && CanTrigger())
            {
                StartCoroutine(TriggerAfterDelayRoutine());
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggerMode != TriggerMode.OnTriggerEnter2D || other == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_playerTag) && !other.CompareTag(_playerTag))
            {
                return;
            }

            TriggerStory();
        }

        public void TriggerStory()
        {
            if (!CanTrigger())
            {
                return;
            }

            DialogueUIController controller = DialogueUIController.Instance != null
                ? DialogueUIController.Instance
                : FindFirstObjectByType<DialogueUIController>();

            if (controller == null)
            {
                Debug.LogWarning("[StoryTrigger] Cannot trigger story: no DialogueUIController found in the scene.", this);
                return;
            }

            if (controller.IsDialogueActive)
            {
                return;
            }

            _hasTriggeredInInstance = true;
            controller.StartDialogue(_dialogueData, HandleDialogueFinished);
        }

        private bool CanTrigger()
        {
            if (_dialogueData == null)
            {
                return false;
            }

            if (_playOnlyOnce)
            {
                if (_hasTriggeredInInstance)
                {
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(_dialogueData.storyId) &&
                    StoryProgressManager.HasCompleted(_dialogueData.storyId))
                {
                    return false;
                }
            }

            return true;
        }

        private IEnumerator TriggerAfterDelayRoutine()
        {
            if (_startDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(_startDelay);
            }

            TriggerStory();
        }

        private void HandleDialogueFinished()
        {
            _onDialogueFinished?.Invoke();
        }
    }
}
