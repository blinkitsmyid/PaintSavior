using System;

using Game.Animals.Core;

namespace Game.Sheep.AI
{
    internal sealed class SheepNeedState : ISheepState
    {
        private readonly SheepStateId _id;
        private readonly SheepNeedType _needType;
        private readonly AnimalLocomotion _locomotion;
        private readonly SheepNeedsEnvironment _environment;
        private readonly SheepWoolGrowth _woolGrowth;
        private readonly Func<float> _actionDurationProvider;
        private readonly Action _finishState;

        private SheepNeedPoint _activePoint;
        private bool _hasMoveOrder;
        private bool _isPerformingAction;
        private float _remainingActionTime;

        public SheepStateId Id => _id;

        /// <summary>
        /// Связывает состояние потребности с передвижением, доступными точками и завершением действия.
        /// </summary>
        public SheepNeedState(
            SheepStateId id,
            SheepNeedType needType,
            AnimalLocomotion locomotion,
            SheepNeedsEnvironment environment,
            SheepWoolGrowth woolGrowth,
            Func<float> actionDurationProvider,
            Action finishState)
        {
            _id = id;
            _needType = needType;
            _locomotion = locomotion;
            _environment = environment;
            _woolGrowth = woolGrowth;
            _actionDurationProvider = actionDurationProvider ??
                throw new ArgumentNullException(nameof(actionDurationProvider));
            _finishState = finishState ??
                throw new ArgumentNullException(nameof(finishState));
        }

        /// <summary>
        /// Сбрасывает ход предыдущего действия и начинает отсчёт длительности потребности.
        /// </summary>
        public void Enter()
        {
            _activePoint = null;
            _hasMoveOrder = false;
            _isPerformingAction = false;
            _remainingActionTime = _actionDurationProvider();
        }

        /// <summary>
        /// Отправляет овцу к точке потребности, разворачивает к объекту перед действием и завершает его по таймеру.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!_hasMoveOrder)
            {
                if (!TryStartMovement())
                {
                    _finishState();
                    return;
                }

                _hasMoveOrder = true;
            }

            if (!_isPerformingAction)
            {
                if (_locomotion.HasInvalidPath)
                {
                    _finishState();
                    return;
                }

                if (!_locomotion.HasReachedDestination)
                {
                    return;
                }

                _locomotion.Stop();

                if (_activePoint != null &&
                    !_locomotion.FaceTowards(
                        _activePoint.transform.position,
                        deltaTime))
                {
                    return;
                }

                _isPerformingAction = true;
            }

            _remainingActionTime -= deltaTime;

            if (_remainingActionTime > 0f)
            {
                return;
            }

            _woolGrowth.TryCompleteNeed(_needType);
            _finishState();
        }

        /// <summary>
        /// Останавливает движение и очищает выбранную точку при прерывании потребности.
        /// </summary>
        public void Exit()
        {
            _locomotion?.Stop();
            _activePoint = null;
            _hasMoveOrder = false;
            _isPerformingAction = false;
        }

        /// <summary>
        /// Выбирает доступную точку нужды и сохраняет её для перемещения и последующего разворота овцы.
        /// </summary>
        private bool TryStartMovement()
        {
            if (_locomotion == null || _environment == null ||
                _woolGrowth == null || !_locomotion.IsReady ||
                !_woolGrowth.CanCompleteNeed(_needType))
            {
                return false;
            }

            if (!_environment.TryGetRandomPoint(_needType, out _activePoint))
            {
                return false;
            }

            return _locomotion.TryMoveTo(_activePoint.Position);
        }
    }
}
