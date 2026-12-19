using Game.Animals.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Хранит назначенные водоёмы и предоставляет ближайший доступный водоём овце.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SheepWaterEnvironment : MonoBehaviour
    {
        [Header("Water Points")]
        [SerializeField] private SheepWaterPoint[] waterPoints;
        [SerializeField, Min(0.1f)] private float navMeshSampleRadius = 1.5f;

        private NavMeshPath _approachPath;

        /// <summary>
        /// Возвращает количество зарегистрированных водоёмов.
        /// </summary>
        public int WaterPointCount =>
            waterPoints != null ? waterPoints.Length : 0;

        /// <summary>
        /// Создаёт путь для проверки подходов после инициализации Unity.
        /// </summary>
        private void Awake()
        {
            _approachPath = new NavMeshPath();
        }

        /// <summary>
        /// Проверяет, осталось ли свободное место хотя бы у одного водоёма.
        /// </summary>
        public bool HasAvailablePoint()
        {
            if (waterPoints == null)
            {
                return false;
            }

            foreach (SheepWaterPoint point in waterPoints)
            {
                if (point == null || !point.IsAvailable)
                {
                    continue;
                }

                for (int index = 0; index < point.ApproachCount; index++)
                {
                    if (point.TryGetFreeApproach(index, out _, out _))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Закрепляет за овцой ближайшее свободное место с полным путём внутри зоны мытья.
        /// </summary>
        internal bool TryReserveClosestPoint(
            AnimalLocomotion owner,
            out SheepWaterPoint closestPoint,
            out Vector3 destination)
        {
            closestPoint = null;
            destination = default;

            if (waterPoints == null || owner == null || !owner.IsReady)
            {
                return false;
            }

            float closestDistance = float.PositiveInfinity;
            AnimalInteractionSlot bestSlot = null;
            Vector3 origin = owner.Position;

            foreach (SheepWaterPoint candidate in waterPoints)
            {
                if (candidate == null || !candidate.IsAvailable)
                {
                    continue;
                }

                for (int index = 0; index < candidate.ApproachCount; index++)
                {
                    if (!candidate.TryGetFreeApproach(index, out Vector3 marker, out var slot) ||
                        !NavMesh.SamplePosition(marker, out NavMeshHit hit, navMeshSampleRadius, owner.AreaMask) ||
                        !candidate.ContainsPosition(hit.position))
                    {
                        continue;
                    }

                    float distance = (hit.position - origin).sqrMagnitude;
                    if (distance >= closestDistance ||
                        !NavMesh.CalculatePath(origin, hit.position, owner.AreaMask, _approachPath) ||
                        _approachPath.status != NavMeshPathStatus.PathComplete)
                    {
                        continue;
                    }

                    closestDistance = distance;
                    closestPoint = candidate;
                    destination = hit.position;
                    bestSlot = slot;
                }
            }

            return bestSlot != null && bestSlot.TryReserve(owner);
        }
    }
}
