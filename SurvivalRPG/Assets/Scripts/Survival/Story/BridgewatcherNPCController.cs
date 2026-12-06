using System;
using System.Collections.Generic;
using Game.Survival.Player.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Survival.Story
{
    public class BridgewatcherNPCController : MonoBehaviour
    {
        private const string CrossBridgeChoiceLabel = "Cross The Bridge";
        private const string GoBackChoiceLabel = "Go Back and Prepare";

        [Header("Speaker & Portraits")]
        [Tooltip("Player portrait displayed on the left side during Bridgewatcher dialogues.")]
        [SerializeField] private Sprite _playerPortrait;

        [Tooltip("Bridgewatcher (Betty) portrait displayed on the right side during dialogues.")]
        [SerializeField] private Sprite _bridgewatcherPortrait;

        [Tooltip("Speaker name displayed in the dialogue name box.")]
        [SerializeField] private string _speakerName = "Betty";

        [Header("NPC Interaction")]
        [Tooltip("Optional world-space prompt (e.g., 'E' icon) shown when the player enters the NPC interaction collider.")]
        [SerializeField] private GameObject _interactPrompt;

        [Tooltip("Optional Interact InputActionReference (e.g., Player/Interact from InputSurvival). Falls back to Keyboard E / Gamepad South.")]
        [SerializeField] private InputActionReference _interactActionRef;

        [Header("Bridge Barrier & Turn Back")]
        [Tooltip("Solid barrier GameObject blocking the bridge entrance until the player chooses to cross.")]
        [SerializeField] private GameObject _bridgeBarrier;

        [Tooltip("Optional safe Transform on the Grass side where the player is moved if they choose to prepare.")]
        [SerializeField] private Transform _turnBackPoint;

        [Tooltip("Fallback distance pushed back along -X if Turn Back Point is unassigned.")]
        [SerializeField, Min(0f)] private float _pushBackDistance = 1.5f;

        [Tooltip("Cooldown in seconds after turning back from the bridge trigger before it can activate again.")]
        [SerializeField, Min(0f)] private float _retriggerCooldown = 0.6f;

        [Tooltip("Tag required on the entering player Collider2D.")]
        [SerializeField] private string _playerTag = "Player";

        private InputAction _interactAction;
        private DialogueUIController _cachedDialogueUI;
        private DialogueData _activeRuntimeDialogue;
        private Transform _playerInRangeTransform;
        private Transform _triggeredPlayerTransform;
        private bool _isPlayerInRange;
        private float _cooldownEndUnscaledTime;

        private void Awake()
        {
            CacheDialogueUI();
        }

        private void OnValidate()
        {
            _pushBackDistance = Mathf.Max(0f, _pushBackDistance);
            _retriggerCooldown = Mathf.Max(0f, _retriggerCooldown);
        }

        private void OnEnable()
        {
            if (_interactActionRef != null && _interactActionRef.action != null)
            {
                _interactAction = _interactActionRef.action;
                _interactAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_interactAction != null)
            {
                _interactAction.Disable();
                _interactAction = null;
            }
        }

        private void Start()
        {
            CacheDialogueUI();
            SetInteractPromptVisible(false);

            if (StoryProgressManager.HasCrossedBridge && _bridgeBarrier != null)
            {
                _bridgeBarrier.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            DestroyActiveRuntimeDialogue();
        }

        private void Update()
        {
            bool interactionBlocked = IsDialogueActive() || IsGameplayPaused();
            SetInteractPromptVisible(_isPlayerInRange && !interactionBlocked);

            if (!_isPlayerInRange || interactionBlocked)
            {
                return;
            }

            if (WasInteractPressedThisFrame())
            {
                Interact();
            }
        }

        private static bool IsGameplayPaused()
        {
            return Time.timeScale == 0f
                || (InventoryController.Instance != null && InventoryController.Instance.IsOpen);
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

            _isPlayerInRange = true;
            _playerInRangeTransform = other.transform;
            SetInteractPromptVisible(!IsDialogueActive());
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

            _isPlayerInRange = false;
            _playerInRangeTransform = null;
            SetInteractPromptVisible(false);
        }

        /// <summary>
        /// Initiates manual interaction with Betty (no push-back on decline; plays post-crossing line if already crossed).
        /// </summary>
        public void Interact()
        {
            DialogueUIController dialogueUI = GetDialogueUI();
            if (dialogueUI == null || dialogueUI.IsDialogueActive)
            {
                return;
            }

            if (StoryProgressManager.HasCrossedBridge)
            {
                PlayPostCrossedLine(dialogueUI);
                return;
            }

            _triggeredPlayerTransform = _playerInRangeTransform;
            TriggerBridgeCheck(dialogueUI, pushBackOnDecline: false);
        }

        /// <summary>
        /// Invoked by BridgeEntranceTrigger when the player steps onto the bridge entrance; pushes back on decline.
        /// </summary>
        public void TriggerFromBridge(Transform playerTransform)
        {
            if (StoryProgressManager.HasCrossedBridge || Time.unscaledTime < _cooldownEndUnscaledTime)
            {
                return;
            }

            DialogueUIController dialogueUI = GetDialogueUI();
            if (dialogueUI == null || dialogueUI.IsDialogueActive)
            {
                return;
            }

            _triggeredPlayerTransform = playerTransform;
            TriggerBridgeCheck(dialogueUI, pushBackOnDecline: true);
        }

        private void TriggerBridgeCheck(DialogueUIController dialogueUI, bool pushBackOnDecline)
        {
            StoryProgressManager.BridgeAttemptCount++;
            int attempt = StoryProgressManager.BridgeAttemptCount;

            List<DialogueLine> promptLines = BuildAttemptLines(attempt);
            DialogueChoice crossChoice = new DialogueChoice(
                CrossBridgeChoiceLabel,
                () => PlayCrossBridgeResponse(dialogueUI));
            DialogueChoice goBackChoice = new DialogueChoice(
                GoBackChoiceLabel,
                () => PlayGoBackResponse(dialogueUI, pushBackOnDecline));

            StartRuntimeDialogueWithChoices(dialogueUI, string.Empty, promptLines, crossChoice, goBackChoice);
        }

        private List<DialogueLine> BuildAttemptLines(int attempt)
        {
            string speaker = GetSpeakerName();

            if (attempt <= 1)
            {
                return new List<DialogueLine>
                {
                    CreateBridgewatcherLine(speaker, "Easy now. One more step, and you won't be able to pretend you wandered here by mistake."),
                    CreateBridgewatcherLine(speaker, "You may call me <b>Betty</b>. I watch over this bridge... and I make sure travelers understand the cost of crossing it."),
                    CreateBridgewatcherLine(speaker, "For years, I knocked on doors that never opened, begging strangers to take what I carried. Then <b>\"He\"</b> came along, bought every last thing I owned, and gave me quiet freedom in return. Funny how one good bargain changes everything."),
                    CreateBridgewatcherLine(speaker, "Beyond these planks, the air grows heavier, and the things waiting ahead won't be nearly as polite as I am. So tell me, Bruce—are you truly ready for what's on the other side?")
                };
            }

            if (attempt == 2)
            {
                return new List<DialogueLine>
                {
                    CreateBridgewatcherLine(speaker, "Back already? Let's see... yes, you do look a little steadier than before. Ready to cross, or do you still need a moment?")
                };
            }

            return new List<DialogueLine>
            {
                CreateBridgewatcherLine(speaker, "Still weighing the cost? No judgment from me. Step across whenever your mind is made up.")
            };
        }

        private void PlayCrossBridgeResponse(DialogueUIController dialogueUI)
        {
            string speaker = GetSpeakerName();
            List<DialogueLine> responseLines = new List<DialogueLine>
            {
                CreateBridgewatcherLine(speaker, "My, how bold. I do admire someone who doesn't hesitate."),
                CreateBridgewatcherLine(speaker, "Very well—the path is yours. Walk steadily, Bruce... and if you find <b>Damian</b> waiting at the end of it, do give him my regards.")
            };

            StartRuntimeDialogue(dialogueUI, "bridgewatcher_crossed", responseLines, () =>
            {
                StoryProgressManager.HasCrossedBridge = true;

                if (_bridgeBarrier != null)
                {
                    _bridgeBarrier.SetActive(false);
                }
            });
        }

        private void PlayGoBackResponse(DialogueUIController dialogueUI, bool pushBackOnDecline)
        {
            string speaker = GetSpeakerName();
            List<DialogueLine> responseLines = new List<DialogueLine>
            {
                CreateBridgewatcherLine(speaker, "A wise choice. Only fools walk blindly into a bad trade."),
                CreateBridgewatcherLine(speaker, "Take your time. Check your blade, pack something for your wounds and your nerves, and come back when you're certain. I'm in no rush.")
            };

            StartRuntimeDialogue(dialogueUI, string.Empty, responseLines, () =>
            {
                if (pushBackOnDecline)
                {
                    MovePlayerBack();
                    _cooldownEndUnscaledTime = Time.unscaledTime + _retriggerCooldown;
                }
            });
        }

        private void PlayPostCrossedLine(DialogueUIController dialogueUI)
        {
            string speaker = GetSpeakerName();
            List<DialogueLine> lines = new List<DialogueLine>
            {
                CreateBridgewatcherLine(speaker, "The path is yours. Walk steadily, Bruce... and if you find <b>Damian</b> waiting at the end of it, do give him my regards.")
            };

            StartRuntimeDialogue(dialogueUI, string.Empty, lines);
        }

        private void MovePlayerBack()
        {
            if (_triggeredPlayerTransform == null)
            {
                return;
            }

            Vector3 targetPosition = _turnBackPoint != null
                ? _turnBackPoint.position
                : _triggeredPlayerTransform.position + new Vector3(-_pushBackDistance, 0f, 0f);

            _triggeredPlayerTransform.position = targetPosition;

            if (_triggeredPlayerTransform.TryGetComponent(out Rigidbody2D rb))
            {
                rb.position = targetPosition;
                rb.linearVelocity = Vector2.zero;
            }
        }

        private void StartRuntimeDialogue(
            DialogueUIController dialogueUI,
            string storyId,
            List<DialogueLine> lines,
            Action onComplete = null)
        {
            DestroyActiveRuntimeDialogue();
            _activeRuntimeDialogue = DialogueData.CreateRuntime(storyId, lines);
            dialogueUI.StartDialogue(_activeRuntimeDialogue, onComplete);
        }

        private void StartRuntimeDialogueWithChoices(
            DialogueUIController dialogueUI,
            string storyId,
            List<DialogueLine> lines,
            DialogueChoice option1,
            DialogueChoice option2)
        {
            DestroyActiveRuntimeDialogue();
            _activeRuntimeDialogue = DialogueData.CreateRuntime(storyId, lines);
            dialogueUI.StartDialogueWithChoices(_activeRuntimeDialogue, option1, option2);
        }

        private void DestroyActiveRuntimeDialogue()
        {
            if (_activeRuntimeDialogue != null)
            {
                Destroy(_activeRuntimeDialogue);
                _activeRuntimeDialogue = null;
            }
        }

        private DialogueLine CreateBridgewatcherLine(string speaker, string content)
        {
            return new DialogueLine
            {
                speakerName = speaker,
                leftPortrait = _playerPortrait,
                rightPortrait = _bridgewatcherPortrait,
                activeSide = PortraitSpeakerSide.Right,
                content = content
            };
        }

        private string GetSpeakerName()
        {
            return string.IsNullOrWhiteSpace(_speakerName) ? "Betty" : _speakerName;
        }

        private bool WasInteractPressedThisFrame()
        {
            if (_interactAction != null && _interactAction.WasPressedThisFrame())
            {
                return true;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                return true;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        private void CacheDialogueUI()
        {
            if (_cachedDialogueUI == null)
            {
                _cachedDialogueUI = DialogueUIController.Instance != null
                    ? DialogueUIController.Instance
                    : FindFirstObjectByType<DialogueUIController>();
            }
        }

        private bool IsDialogueActive()
        {
            DialogueUIController dialogueUI = GetDialogueUI();
            return dialogueUI != null && dialogueUI.IsDialogueActive;
        }

        private DialogueUIController GetDialogueUI()
        {
            if (DialogueUIController.Instance != null)
            {
                _cachedDialogueUI = DialogueUIController.Instance;
            }

            return _cachedDialogueUI;
        }

        private void SetInteractPromptVisible(bool visible)
        {
            if (_interactPrompt != null && _interactPrompt.activeSelf != visible)
            {
                _interactPrompt.SetActive(visible);
            }
        }
    }
}
