using System;
using System.Collections;
using System.Collections.Generic;
using Game.Survival.Cycle;
using UnityEngine;

namespace Game.Survival.Environment
{
    [Serializable]
    public class SpritePhaseTarget
    {
        [Tooltip("Optional label for easier identification in the Inspector (e.g., Ocean, Grass, Bridge).")]
        public string label;

        [Tooltip("Primary SpriteRenderer whose sprite changes per TimeOfDay phase.")]
        public SpriteRenderer targetRenderer;

        public Sprite daySprite;
        public Sprite duskSprite;
        public Sprite nightSprite;

        public Sprite GetSprite(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Day => daySprite,
                TimeOfDay.Dusk => duskSprite,
                TimeOfDay.Night => nightSprite,
                _ => daySprite
            };
        }
    }

    [Serializable]
    public class ColorPhaseTarget
    {
        [Tooltip("Optional label for easier identification in the Inspector (e.g., Shoreline Strip).")]
        public string label;

        [Tooltip("SpriteRenderer whose color tint transitions per TimeOfDay phase.")]
        public SpriteRenderer targetRenderer;

        public Color dayColor = Color.white;
        public Color duskColor = new Color(0.85f, 0.55f, 0.4f, 1f);
        public Color nightColor = new Color(0.25f, 0.3f, 0.5f, 1f);

        public Color GetColor(TimeOfDay phase)
        {
            return phase switch
            {
                TimeOfDay.Day => dayColor,
                TimeOfDay.Dusk => duskColor,
                TimeOfDay.Night => nightColor,
                _ => dayColor
            };
        }
    }

    public class EnvironmentDayCycleController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("DayCycleManager driving phase changes. Resolved automatically if unassigned.")]
        [SerializeField] private DayCycleManager _dayCycleManager;

        [Header("Phase Targets")]
        [Tooltip("SpriteRenderers that crossfade between Day, Dusk, and Night sprites.")]
        [SerializeField] private List<SpritePhaseTarget> _spriteTargets = new List<SpritePhaseTarget>();

        [Tooltip("SpriteRenderers that transition color tints between Day, Dusk, and Night.")]
        [SerializeField] private List<ColorPhaseTarget> _colorTargets = new List<ColorPhaseTarget>();

        [Header("Transition")]
        [Tooltip("Crossfade duration in seconds when transitioning between phases.")]
        [SerializeField, Min(0f)] private float _transitionDuration = 2f;

        private readonly List<SpriteRenderer> _spriteOverlays = new List<SpriteRenderer>();
        private Coroutine _transitionCoroutine;
        private bool _isSubscribed;

        private void Awake()
        {
            if (_dayCycleManager == null)
            {
                _dayCycleManager = FindFirstObjectByType<DayCycleManager>();
            }

            InitializeSpriteOverlays();
        }

        private void OnValidate()
        {
            _transitionDuration = Mathf.Max(0f, _transitionDuration);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            StopActiveTransition(commitOverlays: false);
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void Start()
        {
            if (_dayCycleManager != null)
            {
                ApplyPhase(_dayCycleManager.CurrentPhase, instant: true);
            }
        }
        public void ApplyPhase(TimeOfDay targetPhase, bool instant = false)
        {
            StopActiveTransition(commitOverlays: !instant);

            if (instant || _transitionDuration <= 0f || !isActiveAndEnabled)
            {
                ApplyPhaseImmediate(targetPhase);
                return;
            }

            _transitionCoroutine = StartCoroutine(TransitionToPhaseRoutine(targetPhase));
        }

        private void SubscribeEvents()
        {
            if (_isSubscribed || _dayCycleManager == null)
            {
                return;
            }

            _dayCycleManager.OnPhaseChanged += HandlePhaseChanged;
            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_dayCycleManager != null)
            {
                _dayCycleManager.OnPhaseChanged -= HandlePhaseChanged;
            }

            _isSubscribed = false;
        }

        private void HandlePhaseChanged(TimeOfDay newPhase)
        {
            ApplyPhase(newPhase, instant: false);
        }

        private void InitializeSpriteOverlays()
        {
            _spriteOverlays.Clear();

            if (_spriteTargets == null)
            {
                return;
            }

            for (int i = 0; i < _spriteTargets.Count; i++)
            {
                SpritePhaseTarget target = _spriteTargets[i];
                SpriteRenderer overlay = null;

                if (target != null && target.targetRenderer != null)
                {
                    overlay = CreateOverlayRenderer(target.targetRenderer);
                }

                _spriteOverlays.Add(overlay);
            }
        }

        private static SpriteRenderer CreateOverlayRenderer(SpriteRenderer source)
        {
            GameObject overlayObject = new GameObject($"{source.name}_PhaseOverlay");
            Transform overlayTransform = overlayObject.transform;
            overlayTransform.SetParent(source.transform, false);
            overlayTransform.localPosition = Vector3.zero;
            overlayTransform.localRotation = Quaternion.identity;
            overlayTransform.localScale = Vector3.one;

            SpriteRenderer overlay = overlayObject.AddComponent<SpriteRenderer>();
            CopyRendererProperties(source, overlay);
            overlayObject.SetActive(false);

            return overlay;
        }

        private static void CopyRendererProperties(SpriteRenderer source, SpriteRenderer destination)
        {
            destination.drawMode = source.drawMode;
            destination.size = source.size;
            destination.tileMode = source.tileMode;
            destination.flipX = source.flipX;
            destination.flipY = source.flipY;
            destination.sortingLayerID = source.sortingLayerID;
            destination.sortingOrder = source.sortingOrder;
            destination.maskInteraction = source.maskInteraction;
            destination.spriteSortPoint = source.spriteSortPoint;
            destination.sharedMaterial = source.sharedMaterial;
        }

        private void ApplyPhaseImmediate(TimeOfDay targetPhase)
        {
            if (_spriteTargets != null)
            {
                for (int i = 0; i < _spriteTargets.Count; i++)
                {
                    SpritePhaseTarget target = _spriteTargets[i];
                    if (target == null || target.targetRenderer == null)
                    {
                        continue;
                    }

                    Sprite nextSprite = target.GetSprite(targetPhase);
                    if (nextSprite != null)
                    {
                        target.targetRenderer.sprite = nextSprite;
                    }

                    SpriteRenderer overlay = GetOverlayAt(i);
                    if (overlay != null)
                    {
                        overlay.gameObject.SetActive(false);
                    }
                }
            }

            if (_colorTargets != null)
            {
                for (int i = 0; i < _colorTargets.Count; i++)
                {
                    ColorPhaseTarget target = _colorTargets[i];
                    if (target == null || target.targetRenderer == null)
                    {
                        continue;
                    }

                    target.targetRenderer.color = target.GetColor(targetPhase);
                }
            }
        }

        private IEnumerator TransitionToPhaseRoutine(TimeOfDay targetPhase)
        {
            int spriteCount = _spriteTargets != null ? _spriteTargets.Count : 0;
            Sprite[] targetSprites = new Sprite[spriteCount];
            float[] targetOverlayAlphas = new float[spriteCount];
            bool[] activeSpriteFades = new bool[spriteCount];

            for (int i = 0; i < spriteCount; i++)
            {
                SpritePhaseTarget target = _spriteTargets[i];
                SpriteRenderer overlay = GetOverlayAt(i);

                if (target == null || target.targetRenderer == null || overlay == null)
                {
                    continue;
                }

                Sprite nextSprite = target.GetSprite(targetPhase);
                if (nextSprite == null || target.targetRenderer.sprite == nextSprite)
                {
                    overlay.gameObject.SetActive(false);
                    continue;
                }

                CopyRendererProperties(target.targetRenderer, overlay);
                overlay.sprite = nextSprite;

                Color baseColor = target.targetRenderer.color;
                targetOverlayAlphas[i] = baseColor.a;
                baseColor.a = 0f;
                overlay.color = baseColor;
                overlay.gameObject.SetActive(true);

                targetSprites[i] = nextSprite;
                activeSpriteFades[i] = true;
            }

            int colorCount = _colorTargets != null ? _colorTargets.Count : 0;
            Color[] startColors = new Color[colorCount];
            Color[] endColors = new Color[colorCount];

            for (int i = 0; i < colorCount; i++)
            {
                ColorPhaseTarget target = _colorTargets[i];
                if (target == null || target.targetRenderer == null)
                {
                    continue;
                }

                startColors[i] = target.targetRenderer.color;
                endColors[i] = target.GetColor(targetPhase);
            }

            float elapsed = 0f;
            while (elapsed < _transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _transitionDuration);

                for (int i = 0; i < spriteCount; i++)
                {
                    if (!activeSpriteFades[i])
                    {
                        continue;
                    }

                    SpriteRenderer overlay = GetOverlayAt(i);
                    if (overlay == null)
                    {
                        continue;
                    }

                    Color overlayColor = overlay.color;
                    overlayColor.a = Mathf.Lerp(0f, targetOverlayAlphas[i], t);
                    overlay.color = overlayColor;
                }

                for (int i = 0; i < colorCount; i++)
                {
                    ColorPhaseTarget target = _colorTargets[i];
                    if (target == null || target.targetRenderer == null)
                    {
                        continue;
                    }

                    target.targetRenderer.color = Color.Lerp(startColors[i], endColors[i], t);
                }

                yield return null;
            }

            for (int i = 0; i < spriteCount; i++)
            {
                if (!activeSpriteFades[i])
                {
                    continue;
                }

                SpritePhaseTarget target = _spriteTargets[i];
                if (target != null && target.targetRenderer != null && targetSprites[i] != null)
                {
                    target.targetRenderer.sprite = targetSprites[i];
                }

                SpriteRenderer overlay = GetOverlayAt(i);
                if (overlay != null)
                {
                    overlay.gameObject.SetActive(false);
                }
            }

            for (int i = 0; i < colorCount; i++)
            {
                ColorPhaseTarget target = _colorTargets[i];
                if (target != null && target.targetRenderer != null)
                {
                    target.targetRenderer.color = endColors[i];
                }
            }

            _transitionCoroutine = null;
        }

        private void StopActiveTransition(bool commitOverlays)
        {
            if (_transitionCoroutine != null)
            {
                StopCoroutine(_transitionCoroutine);
                _transitionCoroutine = null;
            }

            if (_spriteTargets == null)
            {
                return;
            }

            for (int i = 0; i < _spriteTargets.Count; i++)
            {
                SpriteRenderer overlay = GetOverlayAt(i);
                if (overlay == null || !overlay.gameObject.activeSelf)
                {
                    continue;
                }

                if (commitOverlays && overlay.color.a >= 0.5f && overlay.sprite != null)
                {
                    SpritePhaseTarget target = _spriteTargets[i];
                    if (target != null && target.targetRenderer != null)
                    {
                        target.targetRenderer.sprite = overlay.sprite;
                    }
                }

                overlay.gameObject.SetActive(false);
            }
        }

        private SpriteRenderer GetOverlayAt(int index)
        {
            return index >= 0 && index < _spriteOverlays.Count ? _spriteOverlays[index] : null;
        }
    }
}
