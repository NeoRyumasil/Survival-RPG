using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace Game.Survival.Environment
{
    [Serializable]
    public struct WeightedProp
    {
        [Tooltip("Prop prefab eligible to be scattered.")]
        public GameObject prefab;

        [Tooltip("Relative spawn weight (1-100). Higher values spawn more frequently.")]
        [Range(1, 100)] public int weight;
    }

    [Serializable]
    public struct ExclusionZone
    {
        [Tooltip("Center Transform of the zone kept clear of props (e.g., Player Spawn or Bridge entrance).")]
        public Transform center;

        [Tooltip("Clearance radius around the center point where no props will spawn.")]
        [Min(0f)] public float radius;
    }

    public class PropScatterGenerator : MonoBehaviour
    {
        private const float MinScale = 0.05f;
        private const int DefaultPropWeight = 10;
        private const int MaxAttemptsPerProp = 30;
        private const int MinMaxAttempts = 100;
        private const float ZoneCenterGizmoRadius = 0.15f;

        [Header("Spawn Area")]
        [Tooltip("PolygonCollider2D defining the interior landmass where props may be scattered.")]
        [SerializeField] private PolygonCollider2D _spawnArea;

        [Header("Prop Pool & Density")]
        [Tooltip("Weighted list of prop prefabs to scatter inside the spawn area.")]
        [SerializeField] private List<WeightedProp> _propPool = new List<WeightedProp>();

        [Tooltip("Target number of props to generate.")]
        [SerializeField, Min(0)] private int _targetCount = 40;

        [Tooltip("Minimum distance required between any two generated props.")]
        [SerializeField, Min(0f)] private float _minDistanceBetweenProps = 1.5f;

        [Header("Variation")]
        [Tooltip("Random uniform scale range (min, max) applied to generated props.")]
        [SerializeField] private Vector2 _scaleRange = new Vector2(0.85f, 1.15f);

        [Tooltip("Randomly flips generated prop SpriteRenderers horizontally.")]
        [SerializeField] private bool _randomFlipX = true;

        [Header("Exclusion Zones")]
        [Tooltip("Circular areas kept clear of scattered props (e.g., Player Spawn and Bridge access).")]
        [SerializeField] private List<ExclusionZone> _exclusionZones = new List<ExclusionZone>();

        private void OnValidate()
        {
            _targetCount = Mathf.Max(0, _targetCount);
            _minDistanceBetweenProps = Mathf.Max(0f, _minDistanceBetweenProps);
            _scaleRange.x = Mathf.Max(MinScale, _scaleRange.x);
            _scaleRange.y = Mathf.Max(_scaleRange.x, _scaleRange.y);

            if (_propPool != null)
            {
                for (int i = 0; i < _propPool.Count; i++)
                {
                    WeightedProp entry = _propPool[i];
                    entry.weight = Mathf.Clamp(entry.weight <= 0 ? DefaultPropWeight : entry.weight, 1, 100);
                    _propPool[i] = entry;
                }
            }

            if (_exclusionZones != null)
            {
                for (int i = 0; i < _exclusionZones.Count; i++)
                {
                    ExclusionZone zone = _exclusionZones[i];
                    zone.radius = Mathf.Max(0f, zone.radius);
                    _exclusionZones[i] = zone;
                }
            }
        }

        [ContextMenu("Generate Random Props")]
        public void GenerateProps()
        {
            if (!ValidateReferences(out List<WeightedProp> validProps, out int totalWeight))
            {
                return;
            }

            Physics2D.SyncTransforms();
            Bounds bounds = _spawnArea.bounds;

            if (bounds.size.x <= 0f || bounds.size.y <= 0f)
            {
                Debug.LogWarning("[PropScatterGenerator] Spawn Area bounds are empty. Ensure the PolygonCollider2D is active and has valid points.", this);
                return;
            }

#if UNITY_EDITOR
            int undoGroup = -1;
            if (!Application.isPlaying)
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("Generate Random Props");
                undoGroup = Undo.GetCurrentGroup();
            }
#endif

            ClearProps();

            List<Vector2> placedPositions = new List<Vector2>(_targetCount);
            float minDistSqr = _minDistanceBetweenProps * _minDistanceBetweenProps;
            int maxAttempts = Mathf.Max(MinMaxAttempts, _targetCount * MaxAttemptsPerProp);
            int attempts = 0;

            while (placedPositions.Count < _targetCount && attempts < maxAttempts)
            {
                attempts++;

                Vector2 candidate = new Vector2(
                    Random.Range(bounds.min.x, bounds.max.x),
                    Random.Range(bounds.min.y, bounds.max.y));

                if (!_spawnArea.OverlapPoint(candidate))
                {
                    continue;
                }

                if (IsInsideExclusionZone(candidate))
                {
                    continue;
                }

                if (IsTooCloseToPlacedProps(candidate, placedPositions, minDistSqr))
                {
                    continue;
                }

                GameObject selectedPrefab = SelectWeightedPrefab(validProps, totalWeight);
                if (selectedPrefab == null)
                {
                    continue;
                }

                Vector3 spawnPosition = new Vector3(candidate.x, candidate.y, transform.position.z);
                SpawnRandomizedProp(selectedPrefab, spawnPosition, placedPositions.Count);
                placedPositions.Add(candidate);
            }

            if (placedPositions.Count < _targetCount)
            {
                Debug.LogWarning(
                    $"[PropScatterGenerator] Placed {placedPositions.Count}/{_targetCount} props after {attempts} attempts. " +
                    "Consider reducing Target Count or Min Distance Between Props.",
                    this);
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Undo.CollapseUndoOperations(undoGroup);
                if (gameObject.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(gameObject.scene);
                }
            }
#endif
        }

        [ContextMenu("Clear Props")]
        public void ClearProps()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;

                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
#if UNITY_EDITOR
                    Undo.DestroyObjectImmediate(child);
#else
                    DestroyImmediate(child);
#endif
                }
            }

#if UNITY_EDITOR
            if (!Application.isPlaying && gameObject.scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
#endif
        }

        private bool ValidateReferences(out List<WeightedProp> validProps, out int totalWeight)
        {
            validProps = new List<WeightedProp>();
            totalWeight = 0;

            if (_spawnArea == null)
            {
                Debug.LogWarning("[PropScatterGenerator] Cannot generate props: Spawn Area (PolygonCollider2D) is not assigned.", this);
                return false;
            }

            if (!_spawnArea.enabled || !_spawnArea.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("[PropScatterGenerator] Cannot generate props: Spawn Area (PolygonCollider2D) must be active and enabled for OverlapPoint sampling.", this);
                return false;
            }

            if (_targetCount <= 0)
            {
                Debug.LogWarning("[PropScatterGenerator] Target Count is 0; no props generated.", this);
                return false;
            }

            if (_propPool != null)
            {
                for (int i = 0; i < _propPool.Count; i++)
                {
                    WeightedProp entry = _propPool[i];
                    if (entry.prefab != null && entry.weight > 0)
                    {
                        validProps.Add(entry);
                        totalWeight += entry.weight;
                    }
                }
            }

            if (validProps.Count == 0 || totalWeight <= 0)
            {
                Debug.LogWarning("[PropScatterGenerator] Cannot generate props: Prop Pool is empty or has no valid prefabs with positive weight.", this);
                return false;
            }

            return true;
        }

        private bool IsInsideExclusionZone(Vector2 point)
        {
            if (_exclusionZones == null)
            {
                return false;
            }

            for (int i = 0; i < _exclusionZones.Count; i++)
            {
                ExclusionZone zone = _exclusionZones[i];
                if (zone.center == null || zone.radius <= 0f)
                {
                    continue;
                }

                Vector2 zoneCenter = zone.center.position;
                if ((point - zoneCenter).sqrMagnitude < zone.radius * zone.radius)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTooCloseToPlacedProps(Vector2 candidate, List<Vector2> placedPositions, float minDistSqr)
        {
            if (minDistSqr <= 0f)
            {
                return false;
            }

            for (int i = 0; i < placedPositions.Count; i++)
            {
                if ((candidate - placedPositions[i]).sqrMagnitude < minDistSqr)
                {
                    return true;
                }
            }

            return false;
        }

        private static GameObject SelectWeightedPrefab(List<WeightedProp> validProps, int totalWeight)
        {
            int roll = Random.Range(0, totalWeight);
            int cumulative = 0;

            for (int i = 0; i < validProps.Count; i++)
            {
                cumulative += validProps[i].weight;
                if (roll < cumulative)
                {
                    return validProps[i].prefab;
                }
            }

            return validProps[validProps.Count - 1].prefab;
        }

        private void SpawnRandomizedProp(GameObject prefab, Vector3 spawnPosition, int index)
        {
            GameObject instance = InstantiateProp(prefab, spawnPosition);
            if (instance == null)
            {
                return;
            }

            instance.name = $"{prefab.name}_{index:D3}";

            float randomScale = Random.Range(_scaleRange.x, _scaleRange.y);
            Vector3 baseScale = prefab.transform.localScale;
            instance.transform.localScale = new Vector3(
                baseScale.x * randomScale,
                baseScale.y * randomScale,
                baseScale.z);

            SpriteRenderer spriteRenderer = null;
            if (_randomFlipX)
            {
                spriteRenderer = instance.GetComponentInChildren<SpriteRenderer>();
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = Random.value >= 0.5f;
                }
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                if (spriteRenderer != null)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(spriteRenderer);
                }
            }
#endif
        }

        private GameObject InstantiateProp(GameObject prefab, Vector3 worldPosition)
        {
            GameObject instance = null;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                instance = PrefabUtility.InstantiatePrefab(prefab, transform) as GameObject;
                if (instance != null)
                {
                    instance.transform.position = worldPosition;
                    instance.transform.rotation = Quaternion.identity;
                    Undo.RegisterCreatedObjectUndo(instance, "Generate Prop");
                    return instance;
                }
            }
#endif

            instance = Instantiate(prefab, worldPosition, Quaternion.identity, transform);

#if UNITY_EDITOR
            if (!Application.isPlaying && instance != null)
            {
                Undo.RegisterCreatedObjectUndo(instance, "Generate Prop");
            }
#endif

            return instance;
        }

        private void OnDrawGizmosSelected()
        {
            if (_exclusionZones == null)
            {
                return;
            }

            for (int i = 0; i < _exclusionZones.Count; i++)
            {
                ExclusionZone zone = _exclusionZones[i];
                if (zone.center == null)
                {
                    continue;
                }

                Vector3 centerPos = zone.center.position;

                Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.85f);
                Gizmos.DrawWireSphere(centerPos, zone.radius);

                Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.4f);
                Gizmos.DrawSphere(centerPos, ZoneCenterGizmoRadius);
            }
        }
    }
}
