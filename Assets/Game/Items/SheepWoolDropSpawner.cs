using System.Collections;
using System.Collections.Generic;

using UnityEngine;

using Game.Audio;
using Game.Paint;
using Game.Sheep.AI;

namespace Game.Items
{
    /// <summary>
    /// Создаёт клочки шерсти после стрижки и распределяет их цвета по площади краски на поверхности овцы.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SheepWoolDropSpawner : MonoBehaviour
    {
        private const int LandingPositionSelectionAttempts =
            8;

        /// <summary>
        /// Хранит промежуточный расчёт количества клочков для одного цвета.
        /// </summary>
        private struct ColorAllocation
        {
            public Color Color;
            public float Share;
            public int Count;
            public float Remainder;
            public float TieBreaker;
        }

        [Header("References")]
        [SerializeField] private WoolClumpPickup woolClumpPrefab;
        [SerializeField] private Transform dropOrigin;

        [Header("Spawn")]
        [SerializeField, Min(0f)] private float horizontalSpawnRadius = 0.35f;
        [SerializeField] private LayerMask groundLayerMask = ~0;
        [SerializeField, Min(0f)] private float groundProbeHeight = 2f;
        [SerializeField, Min(0f)] private float groundProbeDistance = 10f;
        [SerializeField, Min(0f)] private float landingOffset = 0.03f;
        [Tooltip("Минимальная горизонтальная дистанция между точками приземления отдельных клочков.")]
        [SerializeField, Min(0f)] private float minimumClumpSpacing = 0.5f;
        [SerializeField, Min(0f)] private float jumpHeight = 0.35f;
        [SerializeField, Min(0f)] private float jumpDuration = 0.45f;
        [SerializeField, Range(0f, 1f)] private float randomRotationAmount = 1f;

        [Header("Audio")]
        [Tooltip("Необязательный звук появления и падения одного клочка шерсти.")]
        [SerializeField] private AudioCue woolDropCue;
        [Tooltip("Общий сервис воспроизведения звуков. Если не задан, ищется один раз при создании клочка.")]
        [SerializeField] private AudioService audioService;

        [Header("Debug")]
        [SerializeField] private bool logSpawn;

        private SheepWoolGrowth _woolGrowth;
        private SheepPaintController _paintController;
        private SheepPaintRenderer _paintRenderer;
        private readonly RaycastHit[] _groundHits =
            new RaycastHit[16];
        private readonly List<Color> _clumpColors =
            new(4);
        private readonly List<ColorAllocation> _colorAllocations =
            new(7);
        private readonly List<Vector3> _selectedLandingPositions =
            new(4);

        /// <summary>
        /// Находит компоненты овцы, необходимые для определения стадии и цветов шерсти.
        /// </summary>
        private void Awake()
        {
            _woolGrowth =
                GetComponent<SheepWoolGrowth>();

            _paintController =
                GetComponent<SheepPaintController>();

            _paintRenderer =
                GetComponent<SheepPaintRenderer>();

            if (dropOrigin == null)
            {
                dropOrigin = transform;
            }
        }

        /// <summary>
        /// Создаёт настроенное количество клочков из текущей стадии шерсти до её сброса.
        /// </summary>
        public void SpawnCurrentWool()
        {
            if (_woolGrowth == null ||
                woolClumpPrefab == null)
            {
                LogMissingReferences();
                return;
            }

            WoolGrowthStage stage =
                _woolGrowth.CurrentStage;

            int clumpCount =
                _woolGrowth.GetWoolClumpCount(stage);

            BuildClumpColors(clumpCount);
            _selectedLandingPositions.Clear();

            for (int i = 0; i < _clumpColors.Count; i++)
            {
                SpawnClump(
                    stage,
                    _clumpColors[i]
                );
            }

            if (logSpawn && clumpCount > 0)
            {
                Debug.Log(
                    $"{name}: spawned {clumpCount} wool clump(s) " +
                    $"from stage {stage}.",
                    this
                );
            }
        }

        /// <summary>
        /// Создаёт один клочок в небольшой случайной области рядом с точкой сброса.
        /// </summary>
        private void SpawnClump(
            WoolGrowthStage stage,
            Color color)
        {
            bool hasStartGround =
                TryFindGroundPosition(
                    dropOrigin.position,
                    out Vector3 startPosition
                );

            SelectLandingPosition(
                out Vector3 targetPosition,
                out bool hasTargetGround
            );

            if (!hasStartGround)
            {
                startPosition = dropOrigin.position;
            }

            _selectedLandingPositions.Add(targetPosition);

            Quaternion spawnRotation =
                Quaternion.Slerp(
                    dropOrigin.rotation,
                    Random.rotation,
                    randomRotationAmount
                );

            WoolClumpPickup clump =
                Instantiate(
                    woolClumpPrefab,
                    startPosition,
                    spawnRotation
                );

            clump.Initialize(
                stage,
                color
            );

            PlayWoolDropAudio(clump.transform);

            StartCoroutine(
                AnimateClumpJump(
                    clump.transform,
                    startPosition,
                    targetPosition,
                    hasStartGround && hasTargetGround
                )
            );

            if ((!hasStartGround || !hasTargetGround) && logSpawn)
            {
                Debug.LogWarning(
                    $"{name}: ground was not found for a wool clump. " +
                    "Check Ground Layer Mask and Plane collider.",
                    this
                );
            }
        }

        /// <summary>
        /// Выбирает точку приземления на земле, стараясь сохранить настроенную дистанцию до уже созданных клочков.
        /// Если свободной точки в радиусе нет, выбирает наиболее удалённый доступный вариант.
        /// </summary>
        private void SelectLandingPosition(
            out Vector3 targetPosition,
            out bool hasTargetGround)
        {
            int attemptCount =
                minimumClumpSpacing > 0f &&
                _selectedLandingPositions.Count > 0
                    ? LandingPositionSelectionAttempts
                    : 1;

            float requiredDistanceSquared =
                minimumClumpSpacing * minimumClumpSpacing;
            float bestNearestDistanceSquared =
                float.NegativeInfinity;

            targetPosition =
                GetFallbackTargetPosition();
            hasTargetGround = false;

            for (int attemptIndex = 0;
                 attemptIndex < attemptCount;
                 attemptIndex++)
            {
                Vector3 candidateProbePosition =
                    GetFallbackTargetPosition();

                bool candidateHasGround =
                    TryFindGroundPosition(
                        candidateProbePosition,
                        out Vector3 candidatePosition
                    );

                if (!candidateHasGround)
                {
                    candidatePosition =
                        candidateProbePosition;
                }

                float nearestDistanceSquared =
                    GetNearestLandingDistanceSquared(
                        candidatePosition
                    );

                if (nearestDistanceSquared >= requiredDistanceSquared)
                {
                    targetPosition =
                        candidatePosition;
                    hasTargetGround =
                        candidateHasGround;
                    return;
                }

                if (nearestDistanceSquared <= bestNearestDistanceSquared)
                {
                    continue;
                }

                bestNearestDistanceSquared =
                    nearestDistanceSquared;
                targetPosition =
                    candidatePosition;
                hasTargetGround =
                    candidateHasGround;
            }
        }

        /// <summary>
        /// Возвращает случайную точку в горизонтальной области выпадения до привязки к поверхности земли.
        /// </summary>
        private Vector3 GetFallbackTargetPosition()
        {
            Vector2 randomOffset =
                Random.insideUnitCircle * horizontalSpawnRadius;

            return dropOrigin.position +
                dropOrigin.right * randomOffset.x +
                dropOrigin.forward * randomOffset.y;
        }

        /// <summary>
        /// Вычисляет квадрат минимальной горизонтальной дистанции от кандидата до ранее выбранных точек приземления.
        /// </summary>
        private float GetNearestLandingDistanceSquared(
            Vector3 candidatePosition)
        {
            if (_selectedLandingPositions.Count == 0)
            {
                return float.PositiveInfinity;
            }

            float nearestDistanceSquared =
                float.PositiveInfinity;

            for (int positionIndex = 0;
                 positionIndex < _selectedLandingPositions.Count;
                 positionIndex++)
            {
                Vector3 offset =
                    candidatePosition -
                    _selectedLandingPositions[positionIndex];

                offset.y = 0f;

                float distanceSquared =
                    offset.sqrMagnitude;

                if (distanceSquared < nearestDistanceSquared)
                {
                    nearestDistanceSquared =
                        distanceSquared;
                }
            }

            return nearestDistanceSquared;
        }

        /// <summary>
        /// Воспроизводит звук для созданного клочка и прикрепляет источник к его движению.
        /// </summary>
        private void PlayWoolDropAudio(
            Transform clumpTransform)
        {
            if (woolDropCue == null ||
                clumpTransform == null)
            {
                return;
            }

            ResolveAudioService();

            if (audioService == null)
            {
                return;
            }

            audioService.TryPlay(
                woolDropCue,
                clumpTransform.position,
                clumpTransform
            );
        }

        /// <summary>
        /// Находит AudioService в родителях или сцене, если он не задан вручную.
        /// </summary>
        private void ResolveAudioService()
        {
            if (audioService != null)
            {
                return;
            }

            audioService = GetComponentInParent<AudioService>();

            if (audioService == null)
            {
                audioService = FindFirstObjectByType<AudioService>();
            }
        }

        /// <summary>
        /// Перемещает клочок по короткой дуге от овцы к точке на поверхности.
        /// </summary>
        private IEnumerator AnimateClumpJump(
            Transform clumpTransform,
            Vector3 startPosition,
            Vector3 targetPosition,
            bool hasGroundPoints)
        {
            if (clumpTransform == null)
            {
                yield break;
            }

            if (!hasGroundPoints || jumpDuration <= 0f)
            {
                clumpTransform.position = targetPosition;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < jumpDuration)
            {
                float progress =
                    elapsedTime / jumpDuration;

                Vector3 position =
                    Vector3.Lerp(
                        startPosition,
                        targetPosition,
                        progress
                    );

                position +=
                    Vector3.up *
                    (Mathf.Sin(progress * Mathf.PI) * jumpHeight);

                clumpTransform.position = position;
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            clumpTransform.position = targetPosition;
        }

        /// <summary>
        /// Находит ближайшую подходящую поверхность под указанной точкой и возвращает позицию с небольшим отступом.
        /// </summary>
        private bool TryFindGroundPosition(
            Vector3 probePosition,
            out Vector3 groundPosition)
        {
            Vector3 rayOrigin =
                probePosition + Vector3.up * groundProbeHeight;

            int hitCount =
                Physics.RaycastNonAlloc(
                    rayOrigin,
                    Vector3.down,
                    _groundHits,
                    groundProbeDistance,
                    groundLayerMask,
                    QueryTriggerInteraction.Ignore
                );

            float closestDistance = float.PositiveInfinity;
            bool foundGround = false;
            groundPosition = probePosition;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit =
                    _groundHits[i];

                if (hit.collider == null ||
                    hit.collider.transform.IsChildOf(transform) ||
                    hit.distance >= closestDistance)
                {
                    continue;
                }

                closestDistance = hit.distance;
                groundPosition =
                    hit.point + hit.normal * landingOffset;
                foundGround = true;
            }

            return foundGround;
        }

        /// <summary>
        /// Формирует список цветов клочков, пропорциональный площади каждого цвета в UV-маске.
        /// </summary>
        private void BuildClumpColors(int clumpCount)
        {
            _clumpColors.Clear();

            if (clumpCount <= 0)
            {
                return;
            }

            if (TryBuildClumpColorsFromCoverage(clumpCount))
            {
                ShuffleClumpColors();
                return;
            }

            Color fallbackColor =
                FindFallbackPaintColor();

            for (int clumpIndex = 0;
                 clumpIndex < clumpCount;
                 clumpIndex++)
            {
                _clumpColors.Add(fallbackColor);
            }
        }

        /// <summary>
        /// Распределяет настроенное количество клочков методом наибольшего остатка по рассчитанным долям цветов.
        /// </summary>
        private bool TryBuildClumpColorsFromCoverage(
            int clumpCount)
        {
            if (_paintRenderer == null ||
                _paintRenderer.ColorCoverage.Count == 0)
            {
                return false;
            }

            _colorAllocations.Clear();

            float totalShare = 0f;

            for (int colorIndex = 0;
                 colorIndex < _paintRenderer.ColorCoverage.Count;
                 colorIndex++)
            {
                SheepPaintRenderer.PaintColorCoverage coverage =
                    _paintRenderer.ColorCoverage[colorIndex];

                if (coverage.NormalizedShare <= 0f)
                {
                    continue;
                }

                totalShare += coverage.NormalizedShare;

                _colorAllocations.Add(
                    new ColorAllocation
                    {
                        Color = coverage.Color,
                        Share = coverage.NormalizedShare,
                        TieBreaker = Random.value
                    }
                );
            }

            if (_colorAllocations.Count == 0 || totalShare <= 0f)
            {
                return false;
            }

            int assignedClumpCount = 0;

            for (int allocationIndex = 0;
                 allocationIndex < _colorAllocations.Count;
                 allocationIndex++)
            {
                ColorAllocation allocation =
                    _colorAllocations[allocationIndex];
                float normalizedShare =
                    allocation.Share / totalShare;
                float desiredClumpCount =
                    normalizedShare * clumpCount;

                allocation.Count =
                    Mathf.FloorToInt(desiredClumpCount);
                allocation.Remainder =
                    desiredClumpCount - allocation.Count;
                assignedClumpCount += allocation.Count;

                _colorAllocations[allocationIndex] =
                    allocation;
            }

            _colorAllocations.Sort(CompareColorAllocations);

            int remainingClumpCount =
                clumpCount - assignedClumpCount;

            for (int clumpIndex = 0;
                 clumpIndex < remainingClumpCount;
                 clumpIndex++)
            {
                ColorAllocation allocation =
                    _colorAllocations[clumpIndex];
                allocation.Count++;
                _colorAllocations[clumpIndex] = allocation;
            }

            for (int allocationIndex = 0;
                 allocationIndex < _colorAllocations.Count;
                 allocationIndex++)
            {
                ColorAllocation allocation =
                    _colorAllocations[allocationIndex];

                for (int clumpIndex = 0;
                     clumpIndex < allocation.Count;
                     clumpIndex++)
                {
                    _clumpColors.Add(allocation.Color);
                }
            }

            return _clumpColors.Count == clumpCount;
        }

        /// <summary>
        /// Сравнивает два распределения сначала по остатку, затем по случайному значению для честных равенств.
        /// </summary>
        private static int CompareColorAllocations(
            ColorAllocation first,
            ColorAllocation second)
        {
            int remainderComparison =
                second.Remainder.CompareTo(first.Remainder);

            return remainderComparison != 0
                ? remainderComparison
                : second.TieBreaker.CompareTo(first.TieBreaker);
        }

        /// <summary>
        /// Перемешивает порядок готовых клочков, сохраняя рассчитанное количество каждого цвета.
        /// </summary>
        private void ShuffleClumpColors()
        {
            for (int index = _clumpColors.Count - 1;
                 index > 0;
                 index--)
            {
                int swapIndex =
                    Random.Range(0, index + 1);
                Color temporary = _clumpColors[index];
                _clumpColors[index] = _clumpColors[swapIndex];
                _clumpColors[swapIndex] = temporary;
            }
        }

        /// <summary>
        /// Возвращает цвет последнего существующего пятна или белый цвет как резервный вариант.
        /// </summary>
        private Color FindFallbackPaintColor()
        {
            if (_paintController == null ||
                _paintController.BlobsInOrder.Count == 0)
            {
                return Color.white;
            }

            int lastBlobIndex =
                _paintController.BlobsInOrder.Count - 1;

            return _paintController.BlobsInOrder[
                lastBlobIndex
            ].Color;
        }

        /// <summary>
        /// Выводит предупреждение, если спавнер не может создать клочки из-за незаполненных ссылок.
        /// </summary>
        private void LogMissingReferences()
        {
            if (_woolGrowth == null)
            {
                Debug.LogWarning(
                    $"{name}: SheepWoolGrowth is missing.",
                    this
                );
            }

            if (woolClumpPrefab == null)
            {
                Debug.LogWarning(
                    $"{name}: wool clump prefab is not assigned.",
                    this
                );
            }
        }
    }
}
