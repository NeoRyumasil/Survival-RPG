using System;
using System.Collections.Generic;
using Game.Data.Shared;
using Game.Data.Shared.Mobs;
using Game.Survival.Cycle;
using Game.Survival.Player.Inventory;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Survival.Story
{
    public class KeeperNPCController : MonoBehaviour
    {
        private const string ClosingChallengeLine =
            "I've played host long enough, Bruce. If you want the way home, come and take it.";

        [Header("Speaker & Portraits")]
        [Tooltip("Player portrait displayed on the left side during Keeper dialogues.")]
        [SerializeField] private Sprite _playerPortrait;

        [Tooltip("The Keeper (Damian) portrait displayed on the right side during dialogues.")]
        [SerializeField] private Sprite _keeperPortrait;

        [Tooltip("Speaker name displayed in the dialogue name box.")]
        [SerializeField] private string _speakerName = "Damian";

        [Header("NPC Interaction")]
        [Tooltip("Optional world-space prompt (e.g., 'E' icon) shown when the player enters range and Auto Trigger On Enter is false.")]
        [SerializeField] private GameObject _interactPrompt;

        [Tooltip("When true, starts the dialogue immediately upon entering the trigger without pressing E.")]
        [SerializeField] private bool _autoTriggerOnEnter = false;

        [Tooltip("Tag required on the entering player Collider2D.")]
        [SerializeField] private string _playerTag = "Player";

        [Tooltip("Optional Interact InputActionReference (e.g., Player/Interact from InputSurvival). Falls back to Keyboard E / Gamepad South.")]
        [SerializeField] private InputActionReference _interactActionRef;

        [Header("Boss Battle Encounter")]
        [Tooltip("Boss MobData asset for Phase 1 (assign TheKeeper.asset).")]
        [SerializeField] private MobData _bossMobData;

        [Tooltip("Shared BattleContext populated before loading the Battle scene.")]
        [SerializeField] private BattleContext _battleContext;

        [Tooltip("Optional DayCycleManager to pause before entering battle. Auto-resolved if empty.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Battle scene name to load after dialogue finishes.")]
        [SerializeField] private string _battleSceneName = "BattleScene";

        [Tooltip("When enabled, loads Battle Scene after the intro/challenge dialogue finishes.")]
        [SerializeField] private bool _loadBattleScene = true;

        [Header("Events")]
        [Tooltip("Optional Inspector hook invoked right before transitioning into the Boss Battle (e.g., BGM change or transition VFX).")]
        [SerializeField] private UnityEvent _onBeforeBossBattle;

        private InputAction _interactAction;
        private DialogueUIController _cachedDialogueUI;
        private DialogueData _activeRuntimeDialogue;
        private Transform _playerTransform;
        private bool _isPlayerInRange;
        private bool _isTransitioningToBattle;

        private void Awake()
        {
            CacheReferences();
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
            CacheReferences();
            SetInteractPromptVisible(false);
        }

        private void OnDestroy()
        {
            DestroyActiveRuntimeDialogue();
        }

        private void Update()
        {
            bool interactionBlocked = IsDialogueActive() || IsGameplayPaused() || _isTransitioningToBattle;
            bool showPrompt = !_autoTriggerOnEnter && _isPlayerInRange && !interactionBlocked;
            SetInteractPromptVisible(showPrompt);

            if (_autoTriggerOnEnter || !_isPlayerInRange || interactionBlocked)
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
            _playerTransform = other.transform;

            if (_autoTriggerOnEnter)
            {
                Interact();
            }
            else
            {
                SetInteractPromptVisible(!IsDialogueActive() && !_isTransitioningToBattle);
            }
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
            SetInteractPromptVisible(false);
        }

        public void Interact()
        {
            if (_isTransitioningToBattle)
            {
                return;
            }

            DialogueUIController dialogueUI = GetDialogueUI();
            if (dialogueUI == null || dialogueUI.IsDialogueActive)
            {
                return;
            }

            string speaker = GetSpeakerName();

            if (!StoryProgressManager.HasMetKeeper)
            {
                List<DialogueLine> introLines = new List<DialogueLine>
                {
                    CreateKeeperLine(speaker, "...Ah. There you are, <b>Bruce</b>. I wondered how long it would take you to trace the strings back to this throne."),
                    CreateKeeperLine(speaker, "Do forgive the mess. I am <b>Damian</b>—though I imagine you've already heard plenty about <b>\"Me\"</b>."),
                    CreateKeeperLine(speaker, "I built that machine in your attic to make history. Instead, it trapped me here... and endless peace gets dreadfully boring."),
                    CreateKeeperLine(speaker, "So I reshaped this place, pulled <b>Them</b> in to break the silence, and sent my shadows to test you. Yet here you stand."),
                    CreateKeeperLine(speaker, ClosingChallengeLine)
                };

                StartRuntimeDialogue(dialogueUI, "keeper_intro", introLines, () =>
                {
                    StoryProgressManager.HasMetKeeper = true;
                    StartBossBattle();
                });
            }
            else
            {
                List<DialogueLine> rematchLines = new List<DialogueLine>
                {
                    CreateKeeperLine(speaker, ClosingChallengeLine)
                };

                StartRuntimeDialogue(dialogueUI, string.Empty, rematchLines, StartBossBattle);
            }
        }

        private void StartBossBattle()
        {
            if (_isTransitioningToBattle)
            {
                return;
            }

            _isTransitioningToBattle = true;
            SetInteractPromptVisible(false);

            _onBeforeBossBattle?.Invoke();
            _dayCycleManager?.Pause();

            Vector3 playerPosition = _playerTransform != null ? _playerTransform.position : transform.position;
            if (_battleContext != null)
            {
                _battleContext.SetEncounter(_bossMobData, playerPosition);
            }
            else
            {
                Debug.LogWarning("[KeeperNPCController] BattleContext is not assigned.", this);
            }

            string bossName = _bossMobData != null ? _bossMobData.MobName : GetSpeakerName();
            Debug.Log($"[Boss Battle Trigger] Encountered {bossName}!");

            if (_loadBattleScene && !string.IsNullOrWhiteSpace(_battleSceneName))
            {
                if (Application.CanStreamedLevelBeLoaded(_battleSceneName))
                {
                    SceneManager.LoadScene(_battleSceneName);
                }
                else
                {
                    Debug.LogWarning(
                        $"[KeeperNPCController] Battle scene '{_battleSceneName}' is not in Build Settings; skipping SceneManager.LoadScene.",
                        this);
                    _isTransitioningToBattle = false;
                }
            }
            else
            {
                _isTransitioningToBattle = false;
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

        private void DestroyActiveRuntimeDialogue()
        {
            if (_activeRuntimeDialogue != null)
            {
                Destroy(_activeRuntimeDialogue);
                _activeRuntimeDialogue = null;
            }
        }

        private DialogueLine CreateKeeperLine(string speaker, string content)
        {
            return new DialogueLine
            {
                speakerName = speaker,
                leftPortrait = _playerPortrait,
                rightPortrait = _keeperPortrait,
                activeSide = PortraitSpeakerSide.Right,
                content = content
            };
        }

        private string GetSpeakerName()
        {
            return string.IsNullOrWhiteSpace(_speakerName) ? "Damian" : _speakerName;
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

        private void CacheReferences()
        {
            if (_cachedDialogueUI == null)
            {
                _cachedDialogueUI = DialogueUIController.Instance != null
                    ? DialogueUIController.Instance
                    : FindFirstObjectByType<DialogueUIController>();
            }

            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_playerTransform == null && !string.IsNullOrEmpty(_playerTag))
            {
                GameObject playerObject = GameObject.FindWithTag(_playerTag);
                if (playerObject != null)
                {
                    _playerTransform = playerObject.transform;
                }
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
