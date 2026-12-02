using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace Game.Survival.Environment
{
    public class TreeBoundaryGenerator : MonoBehaviour
    {
        private const float MinSpacing = 0.1f;
        private const float MinScale = 0.05f;
        private const float MinSegmentLength = 0.0001f;

        [Header("References")]
        [Tooltip("EdgeCollider2D defining the island shoreline / boundary path.")]
        [SerializeField] private EdgeCollider2D _boundaryPath;

        [Tooltip("Tree prefab with SpriteRenderer (Sprite Sort Point: Pivot) and trunk base collider.")]
        [SerializeField] private GameObject _treePrefab;

        [Tooltip("Pool of tree sprites randomly assigned to generated trees.")]
        [SerializeField] private Sprite[] _treeSprites;

        [Header("Placement Settings")]
        [Tooltip("Distance between trees along each boundary segment.")]
        [SerializeField, Min(MinSpacing)] private float _spacing = 1.2f;

        [Tooltip("Number of outward forest layers.")]
        [SerializeField, Min(1)] private int _layers = 2;

        [Tooltip("Outward offset distance between consecutive layers.")]
        [SerializeField, Min(0f)] private float _layerOffset = 1.0f;

        [Tooltip("Random X/Y position jitter applied to each tree for an organic look.")]
        [SerializeField, Min(0f)] private float _positionJitter = 0.35f;

        [Tooltip("Random uniform scale range (min, max) applied to generated trees.")]
        [SerializeField] private Vector2 _scaleRange = new Vector2(0.9f, 1.15f);

        [Tooltip("Flips the outward normal direction if EdgeCollider2D points were drawn in the opposite winding order.")]
        [SerializeField] private bool _invertOutwardDirection = false;

        private void OnValidate()
        {
            _spacing = Mathf.Max(MinSpacing, _spacing);
            _layers = Mathf.Max(1, _layers);
            _layerOffset = Mathf.Max(0f, _layerOffset);
            _positionJitter = Mathf.Max(0f, _positionJitter);
            _scaleRange.x = Mathf.Max(MinScale, _scaleRange.x);
            _scaleRange.y = Mathf.Max(_scaleRange.x, _scaleRange.y);
        }

        [ContextMenu("Generate Random Trees")]
        public void GenerateTrees()
        {
            if (!ValidateReferences(out List<Sprite> validSprites))
            {
                return;
            }

            Vector2[] localPoints = _boundaryPath.points;
            Transform pathTransform = _boundaryPath.transform;

#if UNITY_EDITOR
            int undoGroup = -1;
            if (!Application.isPlaying)
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("Generate Random Trees");
                undoGroup = Undo.GetCurrentGroup();
            }
#endif

            ClearTrees();

            float carryDistance = 0f;
            int spawnedCount = 0;

            for (int i = 0; i < localPoints.Length - 1; i++)
            {
                Vector3 worldStart3D = pathTransform.TransformPoint(localPoints[i]);
                Vector3 worldEnd3D = pathTransform.TransformPoint(localPoints[i + 1]);

                Vector2 worldStart = worldStart3D;
                Vector2 worldEnd = worldEnd3D;
                Vector2 segment = worldEnd - worldStart;
                float segmentLength = segment.magnitude;

                if (segmentLength <= MinSegmentLength)
                {
                    continue;
                }

                Vector2 tangent = segment / segmentLength;
                Vector2 outwardNormal = GetOutwardNormal(tangent);

                float distanceAlongSegment = carryDistance;
                while (distanceAlongSegment <= segmentLength)
                {
                    Vector2 pointOnEdge = worldStart + tangent * distanceAlongSegment;

                    for (int layer = 0; layer < _layers; layer++)
                    {
                        Vector2 layerPosition = pointOnEdge + outwardNormal * (layer * _layerOffset);
                        Vector2 jitter = new Vector2(
                            Random.Range(-_positionJitter, _positionJitter),
                            Random.Range(-_positionJitter, _positionJitter));

                        Vector3 spawnPosition = new Vector3(
                            layerPosition.x + jitter.x,
                            layerPosition.y + jitter.y,
                            transform.position.z);

                        SpawnRandomizedTree(spawnPosition, validSprites, spawnedCount);
                        spawnedCount++;
                    }

                    distanceAlongSegment += _spacing;
                }

                carryDistance = distanceAlongSegment - segmentLength;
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

        [ContextMenu("Clear Trees")]
        public void ClearTrees()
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

        private bool ValidateReferences(out List<Sprite> validSprites)
        {
            validSprites = new List<Sprite>();

            if (_boundaryPath == null)
            {
                Debug.LogWarning("[TreeBoundaryGenerator] Cannot generate trees: Boundary Path (EdgeCollider2D) is not assigned.", this);
                return false;
            }

            if (_boundaryPath.pointCount < 2)
            {
                Debug.LogWarning("[TreeBoundaryGenerator] Cannot generate trees: Boundary Path must contain at least 2 points.", this);
                return false;
            }

            if (_treePrefab == null)
            {
                Debug.LogWarning("[TreeBoundaryGenerator] Cannot generate trees: Tree Prefab is not assigned.", this);
                return false;
            }

            if (_treeSprites != null)
            {
                for (int i = 0; i < _treeSprites.Length; i++)
                {
                    if (_treeSprites[i] != null)
                    {
                        validSprites.Add(_treeSprites[i]);
                    }
                }
            }

            if (validSprites.Count == 0)
            {
                Debug.LogWarning("[TreeBoundaryGenerator] Cannot generate trees: Tree Sprites array is empty or has no valid sprites.", this);
                return false;
            }

            return true;
        }

        private void SpawnRandomizedTree(Vector3 spawnPosition, List<Sprite> validSprites, int index)
        {
            GameObject instance = InstantiateTree(spawnPosition);
            if (instance == null)
            {
                return;
            }

            instance.name = $"{_treePrefab.name}_{index:D3}";

            float randomScale = Random.Range(_scaleRange.x, _scaleRange.y);
            Vector3 baseScale = _treePrefab.transform.localScale;
            instance.transform.localScale = new Vector3(
                baseScale.x * randomScale,
                baseScale.y * randomScale,
                baseScale.z);

            SpriteRenderer spriteRenderer = instance.GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = validSprites[Random.Range(0, validSprites.Count)];
                spriteRenderer.flipX = Random.value >= 0.5f;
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

        private GameObject InstantiateTree(Vector3 worldPosition)
        {
            GameObject instance = null;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                instance = PrefabUtility.InstantiatePrefab(_treePrefab, transform) as GameObject;
                if (instance != null)
                {
                    instance.transform.position = worldPosition;
                    instance.transform.rotation = Quaternion.identity;
                    Undo.RegisterCreatedObjectUndo(instance, "Generate Tree");
                    return instance;
                }
            }
#endif

            instance = Instantiate(_treePrefab, worldPosition, Quaternion.identity, transform);

#if UNITY_EDITOR
            if (!Application.isPlaying && instance != null)
            {
                Undo.RegisterCreatedObjectUndo(instance, "Generate Tree");
            }
#endif

            return instance;
        }

        private Vector2 GetOutwardNormal(Vector2 tangent)
        {
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            return _invertOutwardDirection ? -normal : normal;
        }

        private void OnDrawGizmosSelected()
        {
            if (_boundaryPath == null || _boundaryPath.pointCount < 2)
            {
                return;
            }

            Vector2[] localPoints = _boundaryPath.points;
            Transform pathTransform = _boundaryPath.transform;
            float previewDepth = Mathf.Max(0.5f, (_layers - 1) * _layerOffset + 0.5f);

            Gizmos.color = Color.green;
            for (int i = 0; i < localPoints.Length - 1; i++)
            {
                Vector3 worldStart = pathTransform.TransformPoint(localPoints[i]);
                Vector3 worldEnd = pathTransform.TransformPoint(localPoints[i + 1]);
                Vector2 segment = (Vector2)(worldEnd - worldStart);

                if (segment.sqrMagnitude <= MinSegmentLength * MinSegmentLength)
                {
                    continue;
                }

                Vector2 outward = GetOutwardNormal(segment.normalized);
                Vector3 midpoint = (worldStart + worldEnd) * 0.5f;
                Gizmos.DrawLine(midpoint, midpoint + (Vector3)(outward * previewDepth));
            }
        }
    }
}
