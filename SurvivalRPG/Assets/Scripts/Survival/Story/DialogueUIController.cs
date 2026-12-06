using System;
using System.Collections;
using Game.Survival.Cycle;
using Game.Survival.Player.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using PlayerMovement = Game.Survival.Player.PlayerMovement;

namespace Game.Survival.Story
{
    public struct DialogueChoice
    {
        public string label;
        public Action onSelected;

        public DialogueChoice(string label, Action onSelected)
        {
            this.label = label;
            this.onSelected = onSelected;
        }
    }

    public class DialogueUIController : MonoBehaviour
    {
        private const float NameBoxHorizontalPadding = 15f;

        public static DialogueUIController Instance { get; private set; }

        [Header("UI References")]
        [Tooltip("Root panel GameObject of the dialogue box shown during active dialogue.")]
        [SerializeField] private GameObject _dialoguePanel;

        [Tooltip("Optional RectTransform of the speaker name box container.")]
        [SerializeField] private RectTransform _nameBoxRect;

        [Tooltip("When enabled, flips Name Box horizontal anchor/pivot to left or right based on speaker side.")]
        [SerializeField] private bool _flipNameBoxBySide = true;

        [Tooltip("Optional TextMeshPro label displaying the current speaker's name.")]
        [SerializeField] private TMP_Text _speakerNameText;

        [Tooltip("TextMeshPro label displaying the dialogue line content.")]
        [SerializeField] private TMP_Text _contentText;

        [Tooltip("Optional continue prompt indicator shown once the current line finishes typing.")]
        [SerializeField] private GameObject _continueIndicator;

        [Tooltip("Optional Survival HUD root hidden while dialogue is active so it does not overlap portraits.")]
        [SerializeField] private GameObject _hudRoot;

        [Header("Portraits")]
        [Tooltip("Optional portrait Image on the left side; automatically hidden when leftPortrait is null.")]
        [SerializeField] private Image _leftPortraitImage;

        [Tooltip("Optional portrait Image on the right side; automatically hidden when rightPortrait is null.")]
        [SerializeField] private Image _rightPortraitImage;

        [Tooltip("Tint color applied to the currently speaking portrait.")]
        [SerializeField] private Color _activePortraitColor = Color.white;

        [Tooltip("Dimmed tint color applied to the non-speaking portrait.")]
        [SerializeField] private Color _inactivePortraitColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        [Header("Choice Buttons (Optional)")]
        [Tooltip("Container GameObject holding the dialogue choice buttons.")]
        [SerializeField] private GameObject _choiceContainer;

        [Tooltip("First choice button displayed at the end of a choice dialogue.")]
        [SerializeField] private Button _choiceButton1;

        [Tooltip("TextMeshPro label for the first choice button.")]
        [SerializeField] private TMP_Text _choiceButton1Text;

        [Tooltip("Second choice button displayed at the end of a choice dialogue.")]
        [SerializeField] private Button _choiceButton2;

        [Tooltip("TextMeshPro label for the second choice button.")]
        [SerializeField] private TMP_Text _choiceButton2Text;

        [Header("Typewriter & Pause Settings")]
        [Tooltip("Delay in real-time seconds between revealed characters (0 reveals immediately).")]
        [SerializeField, Min(0f)] private float _typingSpeed = 0.03f;

        [Tooltip("When enabled, pauses Time.timeScale (sets to 0) while dialogue is active and restores it afterward.")]
        [SerializeField] private bool _pauseTimeDuringDialogue = true;

        [Header("Optional Gameplay & Input References")]
        [Tooltip("Optional DayCycleManager paused during dialogue. Auto-resolved if empty.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Tooltip("Optional PlayerMovement locked during dialogue. Auto-resolved if empty.")]
        [SerializeField] private PlayerMovement _playerMovement;

        [Tooltip("Optional InputActionReference (e.g., Interact or Submit) to advance dialogue in addition to Space/Enter/Left Click.")]
        [SerializeField] private InputActionReference _advanceDialogueActionRef;

        private DialogueData _currentData;
        private Action _onCompleteCallback;
        private DialogueChoice _choiceOption1;
        private DialogueChoice _choiceOption2;
        private Coroutine _typingCoroutine;
        private InputAction _advanceAction;
        private int _currentLineIndex;
        private int _inputOpenedFrame = -1;
        private int _dialogueSessionId;
        private bool _isTyping;
        private bool _hasPendingChoices;
        private bool _isWaitingForChoice;
        private bool _hasAppliedPause;
        private float _previousTimeScale = 1f;
        private bool _wasDayCyclePausedBeforeDialogue;
        private bool _wasMovementEnabledBeforeDialogue = true;
        private bool _wasHudActiveBeforeDialogue = true;

        public bool IsDialogueActive { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[DialogueUIController] Multiple DialogueUIController instances detected in the scene.", this);
            }
            else
            {
                Instance = this;
            }

            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            if (_playerMovement == null)
            {
                _playerMovement = FindFirstObjectByType<PlayerMovement>();
            }

            if (_dialoguePanel != null && !IsDialogueActive)
            {
                _dialoguePanel.SetActive(false);
            }

            if (_leftPortraitImage != null && !IsDialogueActive)
            {
                _leftPortraitImage.gameObject.SetActive(false);
            }

            if (_rightPortraitImage != null && !IsDialogueActive)
            {
                _rightPortraitImage.gameObject.SetActive(false);
            }

            if (_continueIndicator != null)
            {
                _continueIndicator.SetActive(false);
            }

            HideChoices();
        }

        private void OnValidate()
        {
            _typingSpeed = Mathf.Max(0f, _typingSpeed);
        }

        private void OnEnable()
        {
            if (_advanceDialogueActionRef != null && _advanceDialogueActionRef.action != null)
            {
                _advanceAction = _advanceDialogueActionRef.action;
                _advanceAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_advanceAction != null)
            {
                _advanceAction.Disable();
                _advanceAction = null;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_hasAppliedPause)
            {
                RestoreDialoguePause();
            }
        }

        private void Update()
        {
            if (!IsDialogueActive || _isWaitingForChoice || Time.frameCount == _inputOpenedFrame)
            {
                return;
            }

            if (WasAdvanceInputPressed())
            {
                AdvanceDialogue();
            }
        }

        public void StartDialogue(DialogueData data, Action onComplete = null)
        {
            BeginDialogueInternal(data, onComplete, hasChoices: false, default, default);
        }

        /// <summary>
        /// Starts a dialogue sequence that presents two selectable choice buttons after the final line finishes typing.
        /// </summary>
        public void StartDialogueWithChoices(DialogueData data, DialogueChoice option1, DialogueChoice option2)
        {
            BeginDialogueInternal(data, null, hasChoices: true, option1, option2);
        }

        private void BeginDialogueInternal(
            DialogueData data,
            Action onComplete,
            bool hasChoices,
            DialogueChoice option1,
            DialogueChoice option2)
        {
            if (data == null)
            {
                Debug.LogWarning("[DialogueUIController] StartDialogue called with null DialogueData.", this);
                return;
            }

            if (data.lines == null || data.lines.Count == 0)
            {
                Debug.LogWarning($"[DialogueUIController] DialogueData '{data.name}' contains no lines.", this);
                if (!string.IsNullOrWhiteSpace(data.storyId))
                {
                    StoryProgressManager.MarkCompleted(data.storyId);
                }

                onComplete?.Invoke();
                return;
            }

            StopTypingCoroutine();
            HideChoices();

            _dialogueSessionId++;
            _currentData = data;
            _onCompleteCallback = onComplete;
            _hasPendingChoices = hasChoices;
            _choiceOption1 = option1;
            _choiceOption2 = option2;
            _currentLineIndex = 0;
            _inputOpenedFrame = Time.frameCount;

            if (!IsDialogueActive)
            {
                IsDialogueActive = true;
                ApplyDialoguePause();
            }

            if (_dialoguePanel != null)
            {
                _dialoguePanel.SetActive(true);
            }

            DisplayCurrentLine();
        }

        /// <summary>
        /// Completes the current typewriter line if typing, or advances to the next line / closes dialogue.
        /// </summary>
        public void AdvanceDialogue()
        {
            if (!IsDialogueActive || _isWaitingForChoice || _currentData == null)
            {
                return;
            }

            if (_isTyping)
            {
                CompleteTypingImmediate();
                return;
            }

            _currentLineIndex++;
            if (_currentLineIndex < _currentData.lines.Count)
            {
                DisplayCurrentLine();
            }
            else
            {
                FinishDialogue();
            }
        }

        private void DisplayCurrentLine()
        {
            DialogueLine line = _currentData.lines[_currentLineIndex];
            PortraitSpeakerSide activeSide = line.activeSide;
            bool hasSpeakerName = !string.IsNullOrWhiteSpace(line.speakerName);

            if (_speakerNameText != null)
            {
                _speakerNameText.text = hasSpeakerName ? line.speakerName : string.Empty;
            }

            if (_nameBoxRect != null)
            {
                _nameBoxRect.gameObject.SetActive(hasSpeakerName);

                if (hasSpeakerName && _flipNameBoxBySide)
                {
                    ApplyNameBoxSide(activeSide);
                }
            }

            bool isLeftActive = activeSide == PortraitSpeakerSide.Left || activeSide == PortraitSpeakerSide.Both;
            bool isRightActive = activeSide == PortraitSpeakerSide.Right || activeSide == PortraitSpeakerSide.Both;

            UpdatePortrait(_leftPortraitImage, line.leftPortrait, isLeftActive);
            UpdatePortrait(_rightPortraitImage, line.rightPortrait, isRightActive);

            if (_continueIndicator != null)
            {
                _continueIndicator.SetActive(false);
            }

            HideChoices();
            StopTypingCoroutine();

            string content = line.content ?? string.Empty;
            if (_contentText == null)
            {
                _isTyping = false;
                OnLineTypingFinished();
                return;
            }

            if (_typingSpeed <= 0f || content.Length == 0)
            {
                _contentText.text = content;
                _contentText.maxVisibleCharacters = int.MaxValue;
                _isTyping = false;
                OnLineTypingFinished();
                return;
            }

            _typingCoroutine = StartCoroutine(TypeLineRoutine(content));
        }

        private IEnumerator TypeLineRoutine(string fullContent)
        {
            _isTyping = true;
            _contentText.text = fullContent;
            _contentText.ForceMeshUpdate();

            int totalCharacters = _contentText.textInfo.characterCount;
            if (totalCharacters <= 0)
            {
                totalCharacters = fullContent.Length;
            }

            _contentText.maxVisibleCharacters = 0;

            for (int visible = 1; visible <= totalCharacters; visible++)
            {
                _contentText.maxVisibleCharacters = visible;
                yield return new WaitForSecondsRealtime(_typingSpeed);
            }

            _contentText.maxVisibleCharacters = int.MaxValue;
            _isTyping = false;
            _typingCoroutine = null;

            OnLineTypingFinished();
        }

        private void CompleteTypingImmediate()
        {
            StopTypingCoroutine();

            if (_contentText != null)
            {
                _contentText.maxVisibleCharacters = int.MaxValue;
            }

            _isTyping = false;
            OnLineTypingFinished();
        }

        private void OnLineTypingFinished()
        {
            bool isLastLine = _currentData != null && _currentLineIndex >= _currentData.lines.Count - 1;
            if (_hasPendingChoices && isLastLine && _choiceContainer != null)
            {
                ShowChoices();
                return;
            }

            if (_continueIndicator != null)
            {
                _continueIndicator.SetActive(true);
            }
        }

        private void ShowChoices()
        {
            _isWaitingForChoice = true;

            if (_continueIndicator != null)
            {
                _continueIndicator.SetActive(false);
            }

            if (_choiceButton1Text != null)
            {
                _choiceButton1Text.text = _choiceOption1.label ?? string.Empty;
            }

            if (_choiceButton2Text != null)
            {
                _choiceButton2Text.text = _choiceOption2.label ?? string.Empty;
            }

            if (_choiceButton1 != null)
            {
                _choiceButton1.onClick.RemoveAllListeners();
                Action callback1 = _choiceOption1.onSelected;
                _choiceButton1.onClick.AddListener(() => HandleChoiceSelected(callback1));
            }

            if (_choiceButton2 != null)
            {
                _choiceButton2.onClick.RemoveAllListeners();
                Action callback2 = _choiceOption2.onSelected;
                _choiceButton2.onClick.AddListener(() => HandleChoiceSelected(callback2));
            }

            if (_choiceContainer != null)
            {
                _choiceContainer.SetActive(true);
            }
        }

        private void HideChoices()
        {
            _isWaitingForChoice = false;

            if (_choiceButton1 != null)
            {
                _choiceButton1.onClick.RemoveAllListeners();
            }

            if (_choiceButton2 != null)
            {
                _choiceButton2.onClick.RemoveAllListeners();
            }

            if (_choiceContainer != null)
            {
                _choiceContainer.SetActive(false);
            }
        }

        private void HandleChoiceSelected(Action onSelected)
        {
            if (!_isWaitingForChoice)
            {
                return;
            }

            DialogueData completedData = _currentData;
            HideChoices();
            _hasPendingChoices = false;

            if (completedData != null && !string.IsNullOrWhiteSpace(completedData.storyId))
            {
                StoryProgressManager.MarkCompleted(completedData.storyId);
            }

            int sessionBeforeCallback = _dialogueSessionId;
            onSelected?.Invoke();

            // Close dialogue cleanly only if the choice callback did not chain into another dialogue
            if (_dialogueSessionId == sessionBeforeCallback)
            {
                FinishDialogue(markCompleted: false);
            }
        }

        private void FinishDialogue(bool markCompleted = true)
        {
            StopTypingCoroutine();
            HideChoices();

            DialogueData completedData = _currentData;
            Action callback = _onCompleteCallback;

            _currentData = null;
            _onCompleteCallback = null;
            _hasPendingChoices = false;
            _currentLineIndex = 0;
            _isTyping = false;
            IsDialogueActive = false;

            if (_continueIndicator != null)
            {
                _continueIndicator.SetActive(false);
            }

            if (_leftPortraitImage != null)
            {
                _leftPortraitImage.gameObject.SetActive(false);
            }

            if (_rightPortraitImage != null)
            {
                _rightPortraitImage.gameObject.SetActive(false);
            }

            if (_dialoguePanel != null)
            {
                _dialoguePanel.SetActive(false);
            }

            if (markCompleted && completedData != null && !string.IsNullOrWhiteSpace(completedData.storyId))
            {
                StoryProgressManager.MarkCompleted(completedData.storyId);
            }

            RestoreDialoguePause();
            callback?.Invoke();
        }

        private void ApplyDialoguePause()
        {
            if (_hasAppliedPause)
            {
                return;
            }

            _previousTimeScale = Time.timeScale;
            _wasDayCyclePausedBeforeDialogue = _dayCycleManager != null && _dayCycleManager.IsPaused;
            _wasMovementEnabledBeforeDialogue = _playerMovement == null || _playerMovement.IsMovementEnabled;
            _wasHudActiveBeforeDialogue = _hudRoot != null && _hudRoot.activeSelf;

            if (_pauseTimeDuringDialogue)
            {
                Time.timeScale = 0f;
            }

            if (_hudRoot != null)
            {
                _hudRoot.SetActive(false);
            }

            _dayCycleManager?.Pause();
            _playerMovement?.SetMovementEnabled(false);

            _hasAppliedPause = true;
        }

        private void RestoreDialoguePause()
        {
            if (!_hasAppliedPause)
            {
                return;
            }

            bool isInventoryOpen = InventoryController.Instance != null && InventoryController.Instance.IsOpen;

            if (_pauseTimeDuringDialogue && !isInventoryOpen)
            {
                Time.timeScale = _previousTimeScale;
            }

            if (_hudRoot != null && _wasHudActiveBeforeDialogue)
            {
                _hudRoot.SetActive(true);
            }

            if (_dayCycleManager != null && !_wasDayCyclePausedBeforeDialogue && !isInventoryOpen)
            {
                _dayCycleManager.Resume();
            }

            if (_playerMovement != null && _wasMovementEnabledBeforeDialogue && !isInventoryOpen)
            {
                _playerMovement.SetMovementEnabled(true);
            }

            _hasAppliedPause = false;
        }

        private bool WasAdvanceInputPressed()
        {
            if (_advanceAction != null && _advanceAction.WasPressedThisFrame())
            {
                return true;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.spaceKey.wasPressedThisFrame ||
                 keyboard.enterKey.wasPressedThisFrame ||
                 keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        private void UpdatePortrait(Image portraitImage, Sprite sprite, bool isActive)
        {
            if (portraitImage == null)
            {
                return;
            }

            bool hasPortrait = sprite != null;
            portraitImage.sprite = sprite;
            portraitImage.gameObject.SetActive(hasPortrait);

            if (hasPortrait)
            {
                portraitImage.color = isActive ? _activePortraitColor : _inactivePortraitColor;
            }
        }

        private void ApplyNameBoxSide(PortraitSpeakerSide activeSide)
        {
            Vector2 anchorMin = _nameBoxRect.anchorMin;
            Vector2 anchorMax = _nameBoxRect.anchorMax;
            Vector2 pivot = _nameBoxRect.pivot;
            Vector2 anchoredPosition = _nameBoxRect.anchoredPosition;

            if (activeSide == PortraitSpeakerSide.Right)
            {
                anchorMin.x = 1f;
                anchorMax.x = 1f;
                pivot.x = 1f;
                anchoredPosition.x = -NameBoxHorizontalPadding;
            }
            else
            {
                anchorMin.x = 0f;
                anchorMax.x = 0f;
                pivot.x = 0f;
                anchoredPosition.x = NameBoxHorizontalPadding;
            }

            _nameBoxRect.anchorMin = anchorMin;
            _nameBoxRect.anchorMax = anchorMax;
            _nameBoxRect.pivot = pivot;
            _nameBoxRect.anchoredPosition = anchoredPosition;
        }

        private void StopTypingCoroutine()
        {
            if (_typingCoroutine != null)
            {
                StopCoroutine(_typingCoroutine);
                _typingCoroutine = null;
            }
        }
    }
}
