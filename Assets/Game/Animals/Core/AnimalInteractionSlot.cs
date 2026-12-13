namespace Game.Animals.Core
{
    /// <summary>
    /// Закрепляет одно место взаимодействия за одним животным на время действия.
    /// </summary>
    public sealed class AnimalInteractionSlot
    {
        private AnimalLocomotion _owner;

        public bool IsFree => _owner == null;

        /// <summary>
        /// Закрепляет свободное место за животным без промежутка между проверкой и назначением.
        /// </summary>
        public bool TryReserve(AnimalLocomotion owner)
        {
            if (owner == null || (!IsFree && _owner != owner))
            {
                return false;
            }

            _owner = owner;
            return true;
        }

        /// <summary>
        /// Проверяет, принадлежит ли резерв указанному животному.
        /// </summary>
        public bool IsReservedBy(AnimalLocomotion owner)
        {
            return owner != null && _owner == owner;
        }

        /// <summary>
        /// Освобождает место только по запросу животного, которое его заняло.
        /// </summary>
        public void Release(AnimalLocomotion owner)
        {
            if (IsReservedBy(owner))
            {
                _owner = null;
            }
        }

        /// <summary>
        /// Снимает резерв, когда сама точка взаимодействия становится недоступной.
        /// </summary>
        public void Clear()
        {
            _owner = null;
        }
    }
}
