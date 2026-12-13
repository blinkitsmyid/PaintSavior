using UnityEngine;
using Game.Animals.Core;

namespace Game.Sheep.AI
{
    [DisallowMultipleComponent]
    public sealed class SheepNeedsEnvironment : MonoBehaviour
    {
        [SerializeField] private SheepNeedPoint[] points;

        /// <summary>
        /// Проверяет наличие свободного места для выбранной потребности.
        /// </summary>
        public bool HasAvailablePoint(SheepNeedType need)
        {
            return CountAvailablePoints(need) > 0;
        }

        /// <summary>
        /// Выбирает случайную свободную точку и сразу закрепляет её за животным.
        /// </summary>
        public bool TryReserveRandomPoint(
            SheepNeedType need,
            AnimalLocomotion owner,
            out SheepNeedPoint point,
            out Vector3 position)
        {
            point = null;
            position = default;

            int availableCount = CountAvailablePoints(need);

            if (owner == null || availableCount == 0)
            {
                return false;
            }

            int selectedIndex = Random.Range(0, availableCount);

            for (int index = 0; index < points.Length; index++)
            {
                SheepNeedPoint candidate = points[index];

                if (!IsAvailableFor(candidate, need))
                {
                    continue;
                }

                if (selectedIndex-- == 0)
                {
                    if (candidate.TryReserve(owner, out position))
                    {
                        point = candidate;
                        return true;
                    }

                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Считает активные точки нужного типа, которые ещё никто не занял.
        /// </summary>
        private int CountAvailablePoints(SheepNeedType need)
        {
            if (points == null)
            {
                return 0;
            }

            int count = 0;

            for (int index = 0; index < points.Length; index++)
            {
                if (IsAvailableFor(points[index], need))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Проверяет тип и свободное место у точки потребности.
        /// </summary>
        private static bool IsAvailableFor(
            SheepNeedPoint point,
            SheepNeedType need)
        {
            return point != null && point.IsFree && point.NeedType == need;
        }
    }
}
