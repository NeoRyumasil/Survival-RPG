using System.Collections;
using System.Collections.Generic;
using Game.Data.Shared;
using Game.Data.Shared.Player;
using Game.Survival.Player.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Survival.Story
{
    public class GuideNPCController : MonoBehaviour
    {
        private static readonly string[] PostTutorialLines =
        {
            "How's the <b>Dark Sword</b> treating you? If it ever starts humming back at the shadows, come tell me right away!",
            "If you ever wander near the bridge, watch out for someone mysterious. Don't let the mask spook you—they just don't like folks crossing over before they're ready.",
            "So whenever your thoughts start getting loud, remember what that sweet stuff is good for. Keep your head clear if you want to stay in one piece.",
            "Keep something on you to mend your wounds and something sweet for your nerves, alright, Bruce? I'd hate to lose my best field partner!"
        };

        [Header("Speaker & Portraits")]
        [Tooltip("Player portrait displayed on the left side during Guide dialogues.")]
        [SerializeField] private Sprite _playerPortrait;

        [Tooltip("Guide (Beatrice / Bea) portrait displayed on the right side during Guide dialogues.")]
        [SerializeField] private Sprite _guidePortrait;

        [Tooltip("Full speaker name shown during initial introduction lines.")]
        [SerializeField] private string _speakerName = "Beatrice";

        [Tooltip("Short speaker name used after Beatrice introduces herself as Bea.")]
        [SerializeField] private string _nickname = "Bea";

        [Header("Behavior & Interaction")]
        [Tooltip("Automatically runs Intro + Quest 1 Offer on first scene start when Guide quest has not started yet.")]
        [SerializeField] private bool _autoTriggerIntroOnStart = true;

        [Tooltip("Delay in real-time seconds before auto-triggering the intro dialogue on Start.")]
        [SerializeField, Min(0f)] private float _autoIntroDelay = 0.3f;

        [Tooltip("Optional world-space prompt (e.g., 'E' icon) shown when the player enters the NPC's trigger area.")]
        [SerializeField] private GameObject _interactPrompt;

        [Tooltip("Tag required on the entering player collider.")]
        [SerializeField] private string _playerTag = "Player";

        [Tooltip("Optional Interact InputActionReference (e.g., Player/Interact from InputSurvival). Falls back to Keyboard E / Gamepad South.")]
        [SerializeField] private InputActionReference _interactActionRef;

        [Header("Inventory & Quest Items")]
        [Tooltip("Shared PlayerInventory ScriptableObject checked and rewarded during Guide quests.")]
        [SerializeField] private PlayerInventory _playerInventory;

        [Tooltip("Morsel ItemData required for Quest 1.")]
        [SerializeField] private ItemData _morselItem;

        [Tooltip("Honey ItemData required for Quest 1.")]
        [SerializeField] private ItemData _honeyItem;

        [Tooltip("Knife ItemData rewarded upon completing Quest 1.")]
        [SerializeField] private ItemData _knifeItem;

        [Tooltip("Dark Sword ItemData rewarded upon completing Quest 2.")]
        [SerializeField] private ItemData _darkSwordItem;

        private InputAction _interactAction;
        private DialogueUIController _cachedDialogueUI;
        private DialogueData _activeRuntimeDialogue;
        private bool _isPlayerInRange;
        private int _lastPostTutorialIndex = -1;

        private void Awake()
        {
            CacheDialogueUI();
        }

        private void OnValidate()
        {
            _autoIntroDelay = Mathf.Max(0f, _autoIntroDelay);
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

        private void OnDestroy()
        {
            DestroyActiveRuntimeDialogue();
        }

        private void Start()
        {
            CacheDialogueUI();
            SetInteractPromptVisible(false);

            if (_autoTriggerIntroOnStart && StoryProgressManager.CurrentGuideStage == GuideQuestStage.NotStarted)
            {
                StartCoroutine(AutoTriggerIntroRoutine());
            }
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
            SetInteractPromptVisible(false);
        }

        /// <summary>
        /// Runs the appropriate Beatrice (The Guide) dialogue and quest progression for the current GuideQuestStage.
        /// </summary>
        public void Interact()
        {
            DialogueUIController dialogueUI = GetDialogueUI();
            if (dialogueUI == null || dialogueUI.IsDialogueActive)
            {
                return;
            }

            switch (StoryProgressManager.CurrentGuideStage)
            {
                case GuideQuestStage.NotStarted:
                    PlayIntroAndQuest1Offer(dialogueUI);
                    break;

                case GuideQuestStage.Quest1InProgress:
                    HandleQuest1Interaction(dialogueUI);
                    break;

                case GuideQuestStage.Quest2InProgress:
                    HandleQuest2Interaction(dialogueUI);
                    break;

                case GuideQuestStage.Completed:
                    PlayNextPostTutorialLine(dialogueUI);
                    break;
            }
        }

        private IEnumerator AutoTriggerIntroRoutine()
        {
            if (_autoIntroDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(_autoIntroDelay);
            }

            if (StoryProgressManager.CurrentGuideStage == GuideQuestStage.NotStarted && !IsDialogueActive())
            {
                Interact();
            }
        }

        private void PlayIntroAndQuest1Offer(DialogueUIController dialogueUI)
        {
            string introName = string.IsNullOrWhiteSpace(_speakerName) ? "Beatrice" : _speakerName;
            string beaName = GetPostIntroSpeakerName();

            List<DialogueLine> lines = new List<DialogueLine>
            {
                // Character Introduction
                CreateGuideLine(introName, "Hey! You're finally awake! Come on, shake it off... you look okay. Mostly."),
                CreateGuideLine(introName, "I'm <b>Beatrice</b>! Folks usually just call me <b>Bea</b>, whichever's easier. And you are... <b>Bruce</b>? Nice to meet you, Bruce!"),
                CreateGuideLine(beaName, "I used to be a librarian back home, reading everything I could get my hands on. Then <b>\"He\"</b> showed up and promised me everything if I came here with him. How was I supposed to say no to that?"),
                CreateGuideLine(beaName, "Anyway, stick with me for a bit and I'll show you how to stay alive out here."),

                // Quest 1 Offer
                CreateGuideLine(beaName, "First things first, Bruce. You're going to take hits out here, and this place will mess with your head if you let it. You need supplies."),
                CreateGuideLine(beaName, "Think you can bring me a <b>Morsel</b> and some <b>Honey</b>?"),
                CreateGuideLine(beaName, "Keep an eye on the grass for long ears. Quick little things, so cut them off instead of chasing them in circles. Trust me, it'll patch you right back up when you take a hit."),
                CreateGuideLine(beaName, "Also, just follow the buzzing. Careful, though—they've got nasty tempers and pointy ends. Sounds weird, I know, but a taste of something sweet does wonders when your head starts spinning."),
                CreateGuideLine(beaName, "Bring both back to me and I'll trade you something way better than your bare hands!")
            };

            StartRuntimeDialogue(dialogueUI, "guide_intro_quest1", lines, () =>
            {
                StoryProgressManager.CurrentGuideStage = GuideQuestStage.Quest1InProgress;
            });
        }

        private void HandleQuest1Interaction(DialogueUIController dialogueUI)
        {
            string beaName = GetPostIntroSpeakerName();
            bool hasMorsel = HasRequiredItem(_morselItem, 1);
            bool hasHoney = HasRequiredItem(_honeyItem, 1);

            if (!hasMorsel || !hasHoney)
            {
                List<DialogueLine> reminderLines = new List<DialogueLine>
                {
                    CreateGuideLine(beaName, "No luck yet? Watch for long ears in the grass if you want something to mend your wounds, and listen for buzzing if you want something sweet for your nerves.")
                };

                StartRuntimeDialogue(dialogueUI, string.Empty, reminderLines);
                return;
            }

            if (_playerInventory != null)
            {
                _playerInventory.RemoveItem(_morselItem, 1);
                _playerInventory.RemoveItem(_honeyItem, 1);

                if (_knifeItem != null)
                {
                    _playerInventory.AddItem(_knifeItem, 1);
                }
            }

            StoryProgressManager.CurrentGuideStage = GuideQuestStage.Quest2InProgress;

            List<DialogueLine> lines = new List<DialogueLine>
            {
                // Quest 1 Completed
                CreateGuideLine(beaName, "Yes! You actually got both! A fresh <b>Morsel</b> and golden <b>Honey</b>—you're catching on fast!"),
                CreateGuideLine(beaName, "Alright, fair trade. Here, take this <b>Knife</b>."),
                CreateGuideLine(beaName, "I'm not much of a fighter myself, so it's way better off in your hands. Keep it close, okay?"),

                // Sanity Tips
                CreateGuideLine(beaName, "Oh, wait—before you run off, one quick heads-up."),
                CreateGuideLine(beaName, "If you let your nerves fray for too long, the world starts looking... wrong. Whispers creep in, shadows stretch where they shouldn't, and eventually, they stop just watching."),
                CreateGuideLine(beaName, "So whenever your thoughts start getting loud, remember what that sweet stuff is good for. Keep your head clear if you want to stay in one piece."),
                CreateGuideLine(beaName, "...Though between you and me, I've always wondered what actually steps out of the dark when you stop fighting it."),

                // Quest 2 Offer
                CreateGuideLine(beaName, "Actually, speaking of shadows... I have a wild favor to ask. And yeah, <i>I know I just</i> told you to keep your head on straight."),
                CreateGuideLine(beaName, "My notes only have scraps on two things out here. Nobody ever sees them with a calm mind."),
                CreateGuideLine(beaName, "From what I've pieced together, they only come sniffing around when someone's hanging by a thread... right when the whispers start getting close."),
                CreateGuideLine(beaName, "You've got that <b>Knife</b> now, Bruce. Think you could lay off the sweet stuff, let the shadows close in, and take down one of each for me?"),
                CreateGuideLine(beaName, "I know it sounds crazy, I'm sorry! Just keep something in your pocket to patch yourself up first. Pull this off, and I've got a seriously dangerous prize with your name on it.")
            };

            StartRuntimeDialogue(dialogueUI, "guide_quest1_complete_quest2_offer", lines);
        }

        private void HandleQuest2Interaction(DialogueUIController dialogueUI)
        {
            string beaName = GetPostIntroSpeakerName();

            if (!StoryProgressManager.DefeatedLurkWeaver || !StoryProgressManager.DefeatedNightWalker)
            {
                List<DialogueLine> reminderLines = new List<DialogueLine>
                {
                    CreateGuideLine(beaName, "Still haven't spotted them? You're probably still thinking a little <i>too</i> straight, Bruce. Wait until the world starts whispering back, that's when they come out to play.")
                };

                StartRuntimeDialogue(dialogueUI, string.Empty, reminderLines);
                return;
            }

            if (_playerInventory != null && _darkSwordItem != null)
            {
                _playerInventory.AddItem(_darkSwordItem, 1);
            }

            StoryProgressManager.CurrentGuideStage = GuideQuestStage.Completed;

            List<DialogueLine> lines = new List<DialogueLine>
            {
                CreateGuideLine(beaName, "Whoa—you actually pulled it off?! Catch your breath—hang on, let me jot this down before I forget!"),
                CreateGuideLine(beaName, "Anyway, a deal's a deal. Here—take this <b>Dark Sword</b>."),
                CreateGuideLine(beaName, "Found it tucked away a while back. Hits like a truck, though it feels a little cold when you swing it, so don't get careless. Still, if anyone can handle it, it's you, Bruce!")
            };

            StartRuntimeDialogue(dialogueUI, "guide_quest2_complete", lines);
        }

        private void PlayNextPostTutorialLine(DialogueUIController dialogueUI)
        {
            string beaName = GetPostIntroSpeakerName();
            int count = PostTutorialLines.Length;
            int index;

            if (count > 1 && _lastPostTutorialIndex >= 0 && _lastPostTutorialIndex < count)
            {
                index = (_lastPostTutorialIndex + Random.Range(1, count)) % count;
            }
            else
            {
                index = Random.Range(0, count);
            }

            _lastPostTutorialIndex = index;

            List<DialogueLine> lines = new List<DialogueLine>
            {
                CreateGuideLine(beaName, PostTutorialLines[index])
            };

            StartRuntimeDialogue(dialogueUI, string.Empty, lines);
        }

        private void StartRuntimeDialogue(
            DialogueUIController dialogueUI,
            string storyId,
            List<DialogueLine> lines,
            System.Action onComplete = null)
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

        private DialogueLine CreateGuideLine(string speaker, string content)
        {
            return new DialogueLine
            {
                speakerName = speaker,
                leftPortrait = _playerPortrait,
                rightPortrait = _guidePortrait,
                activeSide = PortraitSpeakerSide.Right,
                content = content
            };
        }

        private string GetPostIntroSpeakerName()
        {
            if (!string.IsNullOrWhiteSpace(_nickname))
            {
                return _nickname;
            }

            return string.IsNullOrWhiteSpace(_speakerName) ? "Bea" : _speakerName;
        }

        private bool HasRequiredItem(ItemData requiredItem, int requiredQuantity)
        {
            if (_playerInventory == null || requiredItem == null || requiredQuantity <= 0)
            {
                return false;
            }

            IReadOnlyList<InventorySlot> items = _playerInventory.Items;
            int totalQuantity = 0;

            for (int i = 0; i < items.Count; i++)
            {
                InventorySlot slot = items[i];
                if (slot != null && slot.Item == requiredItem)
                {
                    totalQuantity += slot.Quantity;
                    if (totalQuantity >= requiredQuantity)
                    {
                        return true;
                    }
                }
            }

            return false;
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
