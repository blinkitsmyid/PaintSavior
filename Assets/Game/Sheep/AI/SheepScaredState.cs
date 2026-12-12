using System;

using UnityEngine;

using Game.Animals.Core;

namespace Game.Sheep.AI
{
    internal sealed class SheepScaredState : ISheepState
    {
        private readonly AnimalLocomotion _locomotion;
        private readonly SheepWanderArea _wanderArea;
        private readonly Func<float> _durationProvider;
        private readonly float _minimumFleeDistance;
        private readonly float _runSpeedMultiplier;
        private readonly int _maximumPointAttempts;
        private readonly Action _finishState;

        private Vector3 _threatPosition;
        private float _remainingTime;
        private bool _hasMoveOrder;

        /// <summary>
        /// Возвращает идентификатор состояния испуганного бегства.
        /// </summary>
        public SheepStateId Id => SheepStateId.ScaredRun;

        /// <summary>
        /// Связывает бегство с навигацией, областью перемещения и параметрами скорости.
        /// </summary>
        public SheepScaredState(
            AnimalLocomotion locomotion,
            SheepWanderArea wanderArea,
            Func<float> durationProvider,
            float minimumFleeDistance,
            float runSpeedMultiplier,
            int maximumPointAttempts,
            Action finishState)
        {
            _locomotion = locomotion;
            _wanderArea = wanderArea;
            _durationProvider = durationProvider ??
                throw new ArgumentNullException(nameof(durationProvider));
            _minimumFleeDistance = minimumFleeDistance;
            _runSpeedMultiplier = Mathf.Max(1f, runSpeedMultiplier);
            _maximumPointAttempts = maximumPointAttempts;
            _finishState = finishState ??
                throw new ArgumentNullException(nameof(finishState));
        }

        /// <summary>
        /// Запоминает позицию угрозы и перезапускает таймер реакции на попадание.
        /// </summary>
        public void ReactToThreat(Vector3 threatPosition)
        {
            _threatPosition = threatPosition;
            _remainingTime = _durationProvider();
        }

        /// <summary>
        /// Подготавливает состояние к новому бегству и сбрасывает признак выданной команды движения.
        /// </summary>
        public void Enter()
        {
            _remainingTime = _durationProvider();
            _hasMoveOrder = false;
        }

        /// <summary>
        /// Выбирает направление бегства, перемещает овцу и завершает реакцию по таймеру или окончанию пути.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!_hasMoveOrder)
            {
                if (!TryStartFleeing())
                {
                    _finishState();
                    return;
                }

                _hasMoveOrder = true;
            }

            _remainingTime -= deltaTime;

            if (_remainingTime > 0f &&
                !_locomotion.HasReachedDestination &&
                !_locomotion.HasInvalidPath)
            {
                return;
            }

            _finishState();
        }

        /// <summary>
        /// Останавливает NavMeshAgent и очищает временную команду бегства при выходе из состояния.
        /// </summary>
        public void Exit()
        {
            _locomotion?.Stop();
            _hasMoveOrder = false;
        }

        /// <summary>
        /// Находит допустимую точку вдали от угрозы и запускает движение с повышенной скоростью.
        /// </summary>
        private bool TryStartFleeing()
        {
            if (_locomotion == null || _wanderArea == null ||
                !_locomotion.IsReady)
            {
                return false;
            }

            if (!_wanderArea.TryGetFleePoint(
                    _locomotion.Position,
                    _threatPosition,
                    _minimumFleeDistance,
                    _maximumPointAttempts,
                    out Vector3 destination))
            {
                return false;
            }

            return _locomotion.TryMoveTo(
                destination,
                _runSpeedMultiplier
            );
        }
    }
}
