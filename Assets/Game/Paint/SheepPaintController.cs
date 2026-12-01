using System;
using System.Collections.Generic;

using UnityEngine;

namespace Game.Paint
{
    [DefaultExecutionOrder(-100)]
    public sealed class SheepPaintController : MonoBehaviour, IPaintReceiver
    {
        [Header("Paint")]
        [SerializeField] private int maxBlobsPerSide = 8;
        [SerializeField] private float minBlobSize = 0.15f;
        [SerializeField] private float maxBlobSize = 0.3f;

        [Header("Paint Surface")]
        [SerializeField] private MeshCollider paintSurfaceCollider;
        [SerializeField] private SkinnedMeshRenderer paintSurfaceRenderer;
        [Tooltip("Переходный fallback для статичных моделей без рига.")]
        [SerializeField] private MeshFilter paintSurfaceMeshFilter;

        private readonly Dictionary<SheepSide, SidePaintState> _sides = new();
        private readonly List<PaintBlobData> _blobsInOrder = new();
        private Mesh _bakedPaintSurfaceMesh;
        private bool _surfaceWarningLogged;
        private bool _surfaceBakeLogged;

        private int _nextBlobSequence = 1;

        public event Action<PaintHit, PaintBlobData> BlobCreated;
        public event Action<PaintBlobData> BlobRemoved;
        public event Action<PaintHit, Color> PaintHitReceived;
        public event Action<SheepSide, Color> SidePainted;
        public event Action AllSidesPainted;

        public IReadOnlyList<PaintBlobData> BlobsInOrder => _blobsInOrder;

        /// <summary>
        /// Преобразует универсальное попадание в текущий контракт покраски овцы.
        /// </summary>
        public void ReceivePaint(
            PaintImpactData impact)
        {
            PaintHit hit =
                new PaintHit(
                    SheepSide.Left,
                    impact.WorldPosition,
                    impact.Normal,
                    impact.UV,
                    impact.SourcePosition
                );

            ApplyPaint(
                hit,
                impact.Color
            );
        }

        /// <summary>
        /// Инициализирует состояния сторон и подготавливает коллайдер поверхности для попаданий по UV меша.
        /// </summary>
        private void Awake()
        {
            InitializeSides();
            EnsureSurfaceCollider();
        }

        /// <summary>
        /// Запекает текущую позу SkinnedMeshRenderer до физических запросов следующего порядка Update.
        /// </summary>
        private void Update()
        {
            if (paintSurfaceRenderer == null)
            {
                paintSurfaceRenderer =
                    FindActiveSkinnedMeshRenderer();

                if (paintSurfaceRenderer != null)
                {
                    PrepareSkinnedSurfaceCollider();
                }
            }

            if (paintSurfaceRenderer != null)
            {
                BakeSkinnedSurfaceCollider();
            }
        }

        /// <summary>
        /// Находит skinned или статичный меш поверхности и подготавливает неконвексный MeshCollider для получения textureCoord.
        /// </summary>
        private void EnsureSurfaceCollider()
        {
            if (paintSurfaceCollider == null)
            {
                Debug.LogWarning(
                    $"{name}: dedicated paint surface MeshCollider is missing.",
                    this
                );

                return;
            }

            paintSurfaceCollider.convex = false;
            if (paintSurfaceRenderer == null)
            {
                paintSurfaceRenderer =
                    FindActiveSkinnedMeshRenderer();
            }

            if (paintSurfaceRenderer == null &&
                paintSurfaceMeshFilter == null)
            {
                LogSurfaceWarning(
                    "SkinnedMeshRenderer and MeshFilter are both missing."
                );
            }

            RefreshSurfaceCollider();
        }

        /// <summary>
        /// Назначает отдельному коллайдеру явно выбранный либо активный меш визуального варианта овцы.
        /// </summary>
        public void RefreshSurfaceCollider()
        {
            if (paintSurfaceCollider == null)
            {
                return;
            }

            if (paintSurfaceRenderer != null)
            {
                PrepareSkinnedSurfaceCollider();
                BakeSkinnedSurfaceCollider();
                return;
            }

            MeshFilter activeMeshFilter =
                paintSurfaceMeshFilter != null
                    ? paintSurfaceMeshFilter
                    : FindActiveMeshFilter();

            if (activeMeshFilter == null || activeMeshFilter.sharedMesh == null)
            {
                Debug.LogWarning(
                    $"{name}: paint surface MeshFilter or mesh is missing.",
                    this
                );
                return;
            }

            paintSurfaceCollider.sharedMesh = null;
            paintSurfaceCollider.sharedMesh = activeMeshFilter.sharedMesh;
            paintSurfaceCollider.transform.localPosition =
                activeMeshFilter.transform.localPosition;
            paintSurfaceCollider.transform.localRotation =
                activeMeshFilter.transform.localRotation;
            paintSurfaceCollider.transform.localScale =
                activeMeshFilter.transform.localScale;
        }

        /// <summary>
        /// Подключает коллайдер к Transform skinned-меша, чтобы baked-вершины совпадали с его локальными координатами.
        /// </summary>
        private void PrepareSkinnedSurfaceCollider()
        {
            if (paintSurfaceCollider == null ||
                paintSurfaceRenderer == null)
            {
                return;
            }

            Transform colliderTransform =
                paintSurfaceCollider.transform;

            if (colliderTransform.parent !=
                paintSurfaceRenderer.transform)
            {
                colliderTransform.SetParent(
                    paintSurfaceRenderer.transform,
                    false
                );
            }

            colliderTransform.localPosition = Vector3.zero;
            colliderTransform.localRotation = Quaternion.identity;
            colliderTransform.localScale = Vector3.one;
        }

        /// <summary>
        /// Запекает текущую деформированную позу в MeshCollider для точного попадания по анимированному телу.
        /// </summary>
        private void BakeSkinnedSurfaceCollider()
        {
            if (paintSurfaceCollider == null ||
                paintSurfaceRenderer == null ||
                paintSurfaceRenderer.sharedMesh == null)
            {
                LogSurfaceWarning(
                    paintSurfaceRenderer == null
                        ? "SkinnedMeshRenderer is missing."
                        : "SkinnedMeshRenderer shared Mesh is missing."
                );
                return;
            }

            if (_bakedPaintSurfaceMesh == null)
            {
                _bakedPaintSurfaceMesh =
                    new Mesh
                    {
                        name = $"{name}_PaintSurfaceBakedMesh"
                    };
            }

            paintSurfaceRenderer.BakeMesh(
                _bakedPaintSurfaceMesh
            );

            paintSurfaceCollider.sharedMesh = null;
            paintSurfaceCollider.sharedMesh =
                _bakedPaintSurfaceMesh;

            if (!_surfaceBakeLogged)
            {
                _surfaceBakeLogged = true;

                Debug.Log(
                    $"{name}: baked paint collider mesh created " +
                    $"from '{paintSurfaceRenderer.name}'.",
                    this
                );
            }
        }

        /// <summary>
        /// Пишет одно диагностическое предупреждение о причине отсутствия поверхности покраски.
        /// </summary>
        private void LogSurfaceWarning(
            string message)
        {
            if (_surfaceWarningLogged)
            {
                return;
            }

            _surfaceWarningLogged = true;
            Debug.LogWarning(
                $"{name}: paint surface setup failed. {message}",
                this
            );
        }

        /// <summary>
        /// Находит активный SkinnedMeshRenderer среди дочерних объектов и исключает сам paint-коллайдер.
        /// </summary>
        private SkinnedMeshRenderer FindActiveSkinnedMeshRenderer()
        {
            SkinnedMeshRenderer[] renderers =
                GetComponentsInChildren<SkinnedMeshRenderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                SkinnedMeshRenderer candidate = renderers[i];

                if (candidate.gameObject == paintSurfaceCollider.gameObject)
                {
                    continue;
                }

                if (candidate.gameObject.activeInHierarchy &&
                    candidate.sharedMesh != null)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// Находит активный меш среди дочерних визуальных вариантов овцы.
        /// </summary>
        private MeshFilter FindActiveMeshFilter()
        {
            MeshFilter[] meshFilters =
                GetComponentsInChildren<MeshFilter>(true);

            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter meshFilter = meshFilters[i];

                if (meshFilter.gameObject == paintSurfaceCollider.gameObject)
                {
                    continue;
                }

                if (meshFilter.gameObject.activeInHierarchy &&
                    meshFilter.sharedMesh != null)
                {
                    return meshFilter;
                }
            }

            return null;
        }

        /// <summary>
        /// Создаёт независимое состояние пятен для каждой стороны овцы.
        /// </summary>
        private void InitializeSides()
        {
            foreach (SheepSide side in Enum.GetValues(typeof(SheepSide)))
            {
                _sides.Add(
                    side,
                    new SidePaintState(maxBlobsPerSide)
                );
            }
        }

        /// <summary>
        /// Принимает попадание, создаёт пятно с новым глобальным порядком и уведомляет подписчиков.
        /// </summary>
        public void ApplyPaint(
            PaintHit hit,
            Color color)
        {
            PaintHitReceived?.Invoke(hit, color);

            SheepSide side = hit.Side;

            float size = UnityEngine.Random.Range(
                minBlobSize,
                maxBlobSize
            );

            float rotation = UnityEngine.Random.Range(
                0f,
                360f
            );

            int sequence = _nextBlobSequence++;

            PaintBlobData blob = new PaintBlobData(
                sequence,
                side,
                hit.WorldPosition,
                hit.Normal,
                hit.UV,
                color,
                size,
                rotation
            );

            SidePaintState state = _sides[side];

            bool wasPainted = state.IsPainted;

            bool added = state.TryAddBlob(
                blob,
                maxBlobsPerSide,
                out PaintBlobData removedFromSide
            );

            if (!added)
            {
                return;
            }

            if (removedFromSide.Sequence > 0)
            {
                RemoveFromGlobalOrder(removedFromSide.Sequence);
            }

            _blobsInOrder.Add(blob);

            Debug.Log(
                $"Painted {side} | " +
                $"Side Blobs: {state.Blobs.Count} | " +
                $"Global Blobs: {_blobsInOrder.Count} | " +
                $"Sequence: {blob.Sequence} | " +
                $"Current Color: {state.CurrentColor}"
            );

            BlobCreated?.Invoke(
                hit,
                blob
            );

            if (!wasPainted)
            {
                SidePainted?.Invoke(
                    side,
                    color
                );
            }

            if (AreAllSidesPainted())
            {
                AllSidesPainted?.Invoke();
            }
        }

        /// <summary>
        /// Возвращает самое старое ещё существующее пятно для последовательного процесса мытья.
        /// </summary>
        public bool TryGetOldestBlob(
            out PaintBlobData blob)
        {
            if (_blobsInOrder.Count == 0)
            {
                blob = default;
                return false;
            }

            blob = _blobsInOrder[0];
            return true;
        }

        /// <summary>
        /// Удаляет пятно из глобального порядка и состояния соответствующей стороны.
        /// </summary>
        public bool RemoveBlob(
            int sequence)
        {
            for (int i = 0; i < _blobsInOrder.Count; i++)
            {
                PaintBlobData blob = _blobsInOrder[i];

                if (blob.Sequence != sequence)
                {
                    continue;
                }

                _blobsInOrder.RemoveAt(i);

                if (_sides.TryGetValue(blob.Side, out SidePaintState state))
                {
                    state.RemoveBlob(sequence, out _);
                }

                BlobRemoved?.Invoke(blob);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Удаляет все текущие пятна через общий контракт удаления и уведомляет визуальные подписчики.
        /// </summary>
        public void ClearAllBlobs()
        {
            while (_blobsInOrder.Count > 0)
            {
                int sequence =
                    _blobsInOrder[_blobsInOrder.Count - 1].Sequence;

                RemoveBlob(sequence);
            }
        }

        /// <summary>
        /// Освобождает временный baked-меш после уничтожения контроллера.
        /// </summary>
        private void OnDestroy()
        {
            if (_bakedPaintSurfaceMesh != null)
            {
                Destroy(_bakedPaintSurfaceMesh);
                _bakedPaintSurfaceMesh = null;
            }
        }

        /// <summary>
        /// Удаляет пятно только из глобального списка после автоматического вытеснения лимитом стороны.
        /// </summary>
        private bool RemoveFromGlobalOrder(
            int sequence)
        {
            for (int i = 0; i < _blobsInOrder.Count; i++)
            {
                if (_blobsInOrder[i].Sequence != sequence)
                {
                    continue;
                }

                PaintBlobData removedBlob = _blobsInOrder[i];
                _blobsInOrder.RemoveAt(i);
                BlobRemoved?.Invoke(removedBlob);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Возвращает состояние пятен указанной стороны овцы.
        /// </summary>
        public SidePaintState GetSideState(
            SheepSide side)
        {
            return _sides[side];
        }

        /// <summary>
        /// Проверяет, есть ли хотя бы одно пятно на указанной стороне.
        /// </summary>
        public bool IsSidePainted(
            SheepSide side)
        {
            return _sides[side].IsPainted;
        }

        /// <summary>
        /// Проверяет, окрашены ли все четыре игровые стороны овцы.
        /// </summary>
        public bool AreAllSidesPainted()
        {
            foreach (SidePaintState state in _sides.Values)
            {
                if (!state.IsPainted)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
