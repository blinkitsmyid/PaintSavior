using System;

using Game.Animals.Core;
using UnityEngine;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Перемещает овцу к ближайшему доступному водоёму и удерживает её у точки подхода.
    /// </summary>
    internal sealed class SheepSeekingWaterState : ISheepState
    {
        private readonly AnimalLocomotion _locomotion;
        private readonly SheepWaterEnvironment _waterEnvironment;
        private readonly Action<SheepWaterPoint> _waterReached;
        private readonly Action _finishState;

        private SheepWaterPoint _waterPoint;
        private Vector3 _destination;
        private bool _hasMoveOrder;
        private bool _hasReachedWater;

        /// <summary>
        /// Создаёт состояние поиска воды с компонентом движения и реестром водоёмов.
        /// </summary>
        public SheepSeekingWaterState(
            AnimalLocomotion locomotion,
            SheepWaterEnvironment waterEnvironment,
            Action<SheepWaterPoint> waterReached,
            Action finishState)
        {
            _locomotion = locomotion;
            _waterEnvironment = waterEnvironment;
            _waterReached = waterReached ??
                throw new ArgumentNullException(nameof(waterReached));
            _finishState = finishState ??
                throw new ArgumentNullException(nameof(finishState));
        }

        /// <summary>
        /// Возвращает идентификатор состояния движения к воде.
        /// </summary>
        public SheepStateId Id => SheepStateId.SeekingWater;

        /// <summary>
        /// Возвращает выбранный водоём после начала движения.
        /// </summary>
        public SheepWaterPoint WaterPoint => _waterPoint;

        /// <summary>
        /// Возвращает признак достижения точки подхода к водоёму.
        /// </summary>
        public bool HasReachedWater => _hasReachedWater;

        /// <summary>
        /// Проверяет путь до перехода в состояние, чтобы при отсутствии места овца могла заняться другим делом.
        /// </summary>
        public bool TryReserveDestination()
        {
            return _waterEnvironment != null &&
                _waterEnvironment.TryReserveClosestPoint(_locomotion, out _waterPoint, out _destination);
        }

        /// <summary>
        /// Отправляет овцу к заранее зарезервированному месту.
        /// </summary>
        public void Enter()
        {
            _hasMoveOrder = _waterPoint != null && _locomotion.TryMoveTo(_destination);
            _hasReachedWater = false;
        }

        /// <summary>
        /// Передаёт место состоянию мытья только после фактического входа в воду.
        /// </summary>
        public void Tick(
            float deltaTime)
        {
            if (_hasReachedWater)
            {
                return;
            }

            if (!_hasMoveOrder || _waterPoint == null || !_waterPoint.IsAvailable ||
                _locomotion == null || !_locomotion.IsReady || _locomotion.HasInvalidPath)
            {
                _finishState();
                return;
            }

            if (!_locomotion.HasReachedDestination)
            {
                return;
            }

            if (!_waterPoint.ContainsPosition(_locomotion.Position))
            {
                _finishState();
                return;
            }

            _locomotion.Stop();
            _hasReachedWater = true;
            _waterReached(_waterPoint);
        }

        /// <summary>
        /// При прерывании пути освобождает место, а при прибытии сохраняет его на время мытья.
        /// </summary>
        public void Exit()
        {
            _locomotion?.Stop();
            if (!_hasReachedWater && _waterPoint != null)
            {
                _waterPoint.Release(_locomotion);
            }

            _waterPoint = null;
            _hasMoveOrder = false;
            _hasReachedWater = false;
        }

    }
}
