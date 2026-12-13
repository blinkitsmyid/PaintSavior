using System;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Представляет независимое действие стрижки, которое может выполняться поверх основного состояния овцы.
    /// </summary>
    internal sealed class SheepShearingAction
    {
        private readonly Func<float> _durationProvider;
        private readonly Action _completed;

        private float _remainingTime;
        private bool _isActive;

        /// <summary>
        /// Создаёт действие стрижки с источником длительности и callback завершения.
        /// </summary>
        public SheepShearingAction(
            Func<float> durationProvider,
            Action completed)
        {
            _durationProvider = durationProvider ??
                throw new ArgumentNullException(nameof(durationProvider));
            _completed = completed ??
                throw new ArgumentNullException(nameof(completed));
        }

        /// <summary>
        /// Показывает, выполняется ли стрижка в данный момент.
        /// </summary>
        public bool IsActive => _isActive;

        /// <summary>
        /// Запускает стрижку, если другое выполнение ещё не началось.
        /// </summary>
        public bool TryStart()
        {
            if (_isActive)
            {
                return false;
            }

            _remainingTime = Math.Max(0f, _durationProvider());
            _isActive = true;

            if (_remainingTime <= 0f)
            {
                Complete();
            }

            return true;
        }

        /// <summary>
        /// Обновляет таймер действия и завершает стрижку после истечения времени.
        /// </summary>
        public void Tick(
            float deltaTime)
        {
            if (!_isActive)
            {
                return;
            }

            _remainingTime -= Math.Max(0f, deltaTime);

            if (_remainingTime <= 0f)
            {
                Complete();
            }
        }

        /// <summary>
        /// Отменяет активную стрижку без выдачи шерсти и изменения состояния овцы.
        /// </summary>
        public void Cancel()
        {
            _isActive = false;
            _remainingTime = 0f;
        }

        /// <summary>
        /// Однократно переводит действие в завершённое состояние и сообщает координатору овцы.
        /// </summary>
        private void Complete()
        {
            if (!_isActive)
            {
                return;
            }

            _isActive = false;
            _remainingTime = 0f;
            _completed();
        }
    }
}
