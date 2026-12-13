using Game.Animals.Core;
using UnityEngine;

namespace Game.Sheep.AI
{
    [DisallowMultipleComponent]
    public sealed class SheepNeedPoint : MonoBehaviour
    {
        [SerializeField] private SheepNeedType needType;
        [SerializeField] private Transform interactionPoint;
        [Tooltip("Дополнительные места. Когда список заполнен, одиночный Interaction Point не используется.")]
        [SerializeField] private Transform[] interactionPoints;
        [SerializeField, Min(0f)] private float minimumSlotSpacing = 1.2f;
        [SerializeField, Min(0.1f)] private float departureDistance = 1.5f;
        [SerializeField, Min(0.1f)] private float departureTimeout = 4f;

        private AnimalInteractionSlot[] _slots;

        public SheepNeedType NeedType => needType;

        public Vector3 Position =>
            interactionPoint != null
                ? interactionPoint.position
                : transform.position;

        public float DepartureDistance => departureDistance;
        public float DepartureTimeout => departureTimeout;

        public bool IsFree
        {
            get
            {
                if (!isActiveAndEnabled)
                {
                    return false;
                }

                EnsureSlots();
                for (int index = 0; index < _slots.Length; index++)
                {
                    if (IsSlotUsable(index) && _slots[index].IsFree)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Создаёт по одному резерву для каждого настроенного места при запуске объекта.
        /// </summary>
        private void Awake()
        {
            EnsureSlots();
        }

        /// <summary>
        /// Выбирает свободное место и закрепляет его за животным вместе с его мировой позицией.
        /// </summary>
        public bool TryReserve(AnimalLocomotion owner, out Vector3 position)
        {
            position = default;
            if (owner == null || !isActiveAndEnabled || !IsFree)
            {
                return false;
            }

            int freeCount = 0;
            for (int index = 0; index < _slots.Length; index++)
            {
                if (IsSlotUsable(index) && _slots[index].IsFree)
                {
                    freeCount++;
                }
            }

            int choice = Random.Range(0, freeCount);
            for (int index = 0; index < _slots.Length; index++)
            {
                if (!IsSlotUsable(index) || !_slots[index].IsFree || choice-- != 0)
                {
                    continue;
                }

                if (_slots[index].TryReserve(owner))
                {
                    position = GetSlotPosition(index);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Проверяет, удерживает ли животное место у объекта.
        /// </summary>
        public bool IsReservedBy(AnimalLocomotion owner)
        {
            if (!isActiveAndEnabled || _slots == null)
            {
                return false;
            }

            for (int index = 0; index < _slots.Length; index++)
            {
                if (_slots[index].IsReservedBy(owner))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Освобождает место после завершения или прерывания действия животного.
        /// </summary>
        public void Release(AnimalLocomotion owner)
        {
            if (_slots == null)
            {
                return;
            }

            for (int index = 0; index < _slots.Length; index++)
            {
                _slots[index].Release(owner);
            }
        }

        /// <summary>
        /// Освобождает место при отключении точки, чтобы оно не оставалось занятым после повторного включения.
        /// </summary>
        private void OnDisable()
        {
            if (_slots == null)
            {
                return;
            }

            for (int index = 0; index < _slots.Length; index++)
            {
                _slots[index].Clear();
            }
        }

        /// <summary>
        /// Ограничивает настройки расстояний положительными значениями в Inspector.
        /// </summary>
        private void OnValidate()
        {
            minimumSlotSpacing = Mathf.Max(0f, minimumSlotSpacing);
            departureDistance = Mathf.Max(0.1f, departureDistance);
            departureTimeout = Mathf.Max(0.1f, departureTimeout);
        }

        /// <summary>
        /// Подготавливает отдельные резервы для списка мест или для прежней одиночной точки.
        /// </summary>
        private void EnsureSlots()
        {
            int count = interactionPoints != null && interactionPoints.Length > 0
                ? interactionPoints.Length : 1;
            if (_slots != null && _slots.Length == count)
            {
                return;
            }

            _slots = new AnimalInteractionSlot[count];
            for (int index = 0; index < count; index++)
            {
                _slots[index] = new AnimalInteractionSlot();
            }
        }

        /// <summary>
        /// Пропускает пустые и слишком близкие к предыдущим места.
        /// </summary>
        private bool IsSlotUsable(int index)
        {
            if (interactionPoints == null || interactionPoints.Length == 0)
            {
                return true;
            }

            Transform current = interactionPoints[index];
            if (current == null || !current.gameObject.activeInHierarchy)
            {
                return false;
            }

            Vector3 currentPosition = current.position;
            for (int earlier = 0; earlier < index; earlier++)
            {
                Transform other = interactionPoints[earlier];
                if (other == null || !other.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 offset = currentPosition - other.position;
                offset.y = 0f;
                if (offset.sqrMagnitude < minimumSlotSpacing * minimumSlotSpacing)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Возвращает позицию выбранного места в мире.
        /// </summary>
        private Vector3 GetSlotPosition(int index)
        {
            return interactionPoints != null && interactionPoints.Length > 0
                ? interactionPoints[index].position : Position;
        }
    }
}
