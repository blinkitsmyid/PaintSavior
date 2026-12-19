using Game.Animals.Core;
using UnityEngine;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Описывает водоём, к которому животное может подойти и войти для мытья.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SheepWaterPoint : MonoBehaviour
    {
        [Header("Water Point")]
        [SerializeField] private Transform approachPoint;
        [Tooltip("Дополнительные места для одновременного мытья. Каждое место должно находиться внутри Wash Zone.")]
        [SerializeField] private Transform[] additionalApproachPoints;
        [SerializeField] private Collider washZone;
        [SerializeField, Min(0.01f)] private float zoneCheckTolerance = 0.05f;

        private AnimalInteractionSlot[] _slots;

        internal int ApproachCount => _slots?.Length ?? 0;

        /// <summary>
        /// Возвращает признак доступного и настроенного водоёма.
        /// </summary>
        public bool IsAvailable =>
            isActiveAndEnabled && washZone != null && washZone.enabled &&
            washZone.gameObject.activeInHierarchy;

        /// <summary>
        /// Создаёт отдельный резерв для основного подхода и каждого дополнительного места.
        /// </summary>
        private void Awake()
        {
            _slots = new AnimalInteractionSlot[1 + (additionalApproachPoints?.Length ?? 0)];
            for (int index = 0; index < _slots.Length; index++)
            {
                _slots[index] = new AnimalInteractionSlot();
            }
        }

        /// <summary>
        /// Возвращает свободный активный подход, сохраняя поддержку водоёмов без отдельного маркера.
        /// </summary>
        internal bool TryGetFreeApproach(
            int index, out Vector3 position, out AnimalInteractionSlot slot)
        {
            position = default;
            slot = _slots[index];
            Transform marker = index == 0
                ? (approachPoint != null ? approachPoint : transform)
                : additionalApproachPoints[index - 1];

            if (!IsAvailable || !slot.IsFree || marker == null ||
                !marker.gameObject.activeInHierarchy)
            {
                return false;
            }

            position = marker.position;
            return true;
        }

        /// <summary>
        /// Освобождает только место уходящей овцы, не затрагивая остальных.
        /// </summary>
        internal void Release(AnimalLocomotion owner)
        {
            for (int index = 0; index < ApproachCount; index++)
            {
                _slots[index].Release(owner);
            }
        }

        /// <summary>
        /// Проверяет, находится ли указанная мировая позиция внутри зоны мытья.
        /// </summary>
        public bool ContainsPosition(
            Vector3 worldPosition)
        {
            if (!IsAvailable)
            {
                return false;
            }

            Vector3 closestPoint = washZone.ClosestPoint(worldPosition);
            float tolerance = Mathf.Max(0.01f, zoneCheckTolerance);

            return (closestPoint - worldPosition).sqrMagnitude <=
                tolerance * tolerance;
        }

        /// <summary>
        /// Ограничивает допуск проверки зоны положительным значением в Inspector.
        /// </summary>
        private void OnValidate()
        {
            zoneCheckTolerance = Mathf.Max(0.01f, zoneCheckTolerance);
        }
    }
}
