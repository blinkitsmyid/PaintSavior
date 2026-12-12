using UnityEngine;
using UnityEngine.AI;

using Game.Animals.Core;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Временно приостанавливает маршрут овцы, когда игрок физически мешает движению, затем прокладывает обход.
    /// </summary>
    internal sealed class SheepPathBlockReaction
    {
        private enum ReactionPhase
        {
            None,
            Waiting,
            Detouring
        }

        private readonly Transform _sheepTransform;
        private readonly AnimalLocomotion _locomotion;
        private readonly float _waitDuration;
        private readonly float _detectDistance;
        private readonly float _corridorHalfWidth;
        private readonly float _confirmDuration;
        private readonly float _detourDistance;
        private readonly float _navMeshSampleRadius;
        private readonly float _detourTimeout;
        private readonly bool _logReactions;
        private readonly NavMeshPath _candidatePath = new NavMeshPath();

        private ReactionPhase _phase;
        private SheepStateId _interruptedState;
        private Vector3 _originalDestination;
        private float _stalledDuration;
        private float _remainingWait;
        private float _detourElapsed;

        /// <summary>
        /// Создаёт реакцию на игрока, который остановил овцу на её текущем маршруте.
        /// </summary>
        public SheepPathBlockReaction(
            Transform sheepTransform,
            AnimalLocomotion locomotion,
            float waitDuration,
            float detectDistance,
            float corridorHalfWidth,
            float confirmDuration,
            float detourDistance,
            float navMeshSampleRadius,
            float detourTimeout,
            bool logReactions)
        {
            _sheepTransform = sheepTransform;
            _locomotion = locomotion;
            _waitDuration = Mathf.Max(0f, waitDuration);
            _detectDistance = Mathf.Max(0.1f, detectDistance);
            _corridorHalfWidth = Mathf.Max(0.1f, corridorHalfWidth);
            _confirmDuration = Mathf.Max(0f, confirmDuration);
            _detourDistance = Mathf.Max(0.2f, detourDistance);
            _navMeshSampleRadius = Mathf.Max(0.1f, navMeshSampleRadius);
            _detourTimeout = Mathf.Max(0.1f, detourTimeout);
            _logReactions = logReactions;
        }

        /// <summary>
        /// Обновляет обнаружение преграды и возвращает true, пока автомат состояний должен быть приостановлен.
        /// </summary>
        public bool Tick(
            float deltaTime,
            Transform playerTarget,
            SheepStateId currentState,
            bool canReact)
        {
            if (_phase != ReactionPhase.None)
            {
                if (currentState != _interruptedState)
                {
                    ResetReaction();
                    return false;
                }

                if (!canReact || playerTarget == null)
                {
                    _locomotion.ResumePath();
                    ResetReaction();
                    return true;
                }

                return TickReaction(deltaTime, playerTarget);
            }

            if (!canReact || playerTarget == null ||
                !CanMonitorState(currentState) ||
                !IsPlayerBlockingPath(playerTarget))
            {
                _stalledDuration = 0f;
                return false;
            }

            _stalledDuration += Mathf.Max(0f, deltaTime);

            if (_stalledDuration < _confirmDuration)
            {
                return false;
            }

            BeginReaction(currentState);
            return TickReaction(deltaTime, playerTarget);
        }

        /// <summary>
        /// Ожидает освобождения пути или таймера, после чего переводит овцу к обходной точке.
        /// </summary>
        private bool TickReaction(
            float deltaTime,
            Transform playerTarget)
        {
            if (_phase == ReactionPhase.Waiting)
            {
                _locomotion.FaceTowards(
                    playerTarget.position,
                    deltaTime
                );

                if (!IsPlayerInPathCorridor(playerTarget))
                {
                    _locomotion.ResumePath();
                    ResetReaction();
                    return true;
                }

                _remainingWait -= Mathf.Max(0f, deltaTime);

                if (_remainingWait <= 0f)
                {
                    StartDetour(playerTarget.position);
                }

                return true;
            }

            if (_phase == ReactionPhase.Detouring)
            {
                _detourElapsed += Mathf.Max(0f, deltaTime);

                if (_locomotion.HasInvalidPath ||
                    _detourElapsed >= _detourTimeout)
                {
                    ResumeOriginalDestination();
                    return true;
                }

                if (_locomotion.HasReachedDestination)
                {
                    ResumeOriginalDestination();
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// Сохраняет исходную цель и приостанавливает текущий путь, не сбрасывая состояние овцы.
        /// </summary>
        private void BeginReaction(
            SheepStateId currentState)
        {
            _phase = ReactionPhase.Waiting;
            _interruptedState = currentState;
            _originalDestination = _locomotion.Destination;
            _remainingWait = _waitDuration;
            _detourElapsed = 0f;
            _stalledDuration = 0f;
            _locomotion.PausePreservingPath();

            if (_logReactions)
            {
                Debug.Log(
                    $"{_sheepTransform.name}: player is blocking the path; waiting {_waitDuration:0.0}s.",
                    _sheepTransform
                );
            }
        }

        /// <summary>
        /// Выбирает доступную сторону обхода игрока и задаёт временную цель на NavMesh.
        /// </summary>
        private void StartDetour(
            Vector3 playerPosition)
        {
            if (!TryFindDetour(playerPosition, out Vector3 detourPosition) ||
                !_locomotion.TryMoveTo(detourPosition))
            {
                if (_logReactions)
                {
                    Debug.LogWarning(
                        $"{_sheepTransform.name}: no complete NavMesh detour was found; resuming the original route.",
                        _sheepTransform
                    );
                }

                _locomotion.ResumePath();
                ResetReaction();
                return;
            }

            _phase = ReactionPhase.Detouring;
            _detourElapsed = 0f;

            if (_logReactions)
            {
                Debug.Log(
                    $"{_sheepTransform.name}: moving around the player.",
                    _sheepTransform
                );
            }
        }

        /// <summary>
        /// Проверяет обе стороны от игрока и выбирает ближайшую доступную точку обхода.
        /// </summary>
        private bool TryFindDetour(
            Vector3 playerPosition,
            out Vector3 detourPosition)
        {
            detourPosition = Vector3.zero;

            Vector3 forward = _originalDestination - _sheepTransform.position;
            forward.y = 0f;

            if (forward.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            forward.Normalize();
            Vector3 side = new Vector3(-forward.z, 0f, forward.x);
            Vector3 candidateOffset =
                side * _detourDistance + forward * (_detourDistance * 0.5f);

            bool hasLeft = TryGetCompletePath(
                playerPosition + candidateOffset,
                out Vector3 leftPosition,
                out float leftLength
            );
            bool hasRight = TryGetCompletePath(
                playerPosition - side * _detourDistance +
                    forward * (_detourDistance * 0.5f),
                out Vector3 rightPosition,
                out float rightLength
            );

            if (!hasLeft && !hasRight)
            {
                return false;
            }

            detourPosition = hasLeft &&
                (!hasRight || leftLength <= rightLength)
                ? leftPosition
                : rightPosition;
            return true;
        }

        /// <summary>
        /// Привязывает предложенную точку к NavMesh и проверяет, существует ли до неё полный путь.
        /// </summary>
        private bool TryGetCompletePath(
            Vector3 candidate,
            out Vector3 sampledPosition,
            out float pathLength)
        {
            sampledPosition = Vector3.zero;
            pathLength = float.PositiveInfinity;

            if (!NavMesh.SamplePosition(
                    candidate,
                    out NavMeshHit hit,
                    _navMeshSampleRadius,
                    _locomotion.AreaMask))
            {
                return false;
            }

            if (!NavMesh.CalculatePath(
                    _locomotion.Position,
                    hit.position,
                    _locomotion.AreaMask,
                    _candidatePath) ||
                _candidatePath.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            Vector3[] corners = _candidatePath.corners;
            pathLength = 0f;

            for (int index = 1; index < corners.Length; index++)
            {
                pathLength += Vector3.Distance(
                    corners[index - 1],
                    corners[index]
                );
            }

            sampledPosition = hit.position;
            return true;
        }

        /// <summary>
        /// Подтверждает, что игрок устойчиво находится впереди в узком коридоре активного пути овцы.
        /// </summary>
        private bool IsPlayerBlockingPath(
            Transform playerTarget)
        {
            if (_locomotion == null || !_locomotion.HasActivePath ||
                _locomotion.HasReachedDestination)
            {
                return false;
            }

            return IsPlayerInPathCorridor(playerTarget);
        }

        /// <summary>
        /// Проверяет близость игрока к направлению агента, цели маршрута или текущему направлению овцы.
        /// </summary>
        private bool IsPlayerInPathCorridor(
            Transform playerTarget)
        {
            if (playerTarget == null || _locomotion == null)
            {
                return false;
            }

            Vector3 offset = playerTarget.position - _locomotion.Position;
            offset.y = 0f;

            if (offset.sqrMagnitude > _detectDistance * _detectDistance)
            {
                return false;
            }

            return IsInsideForwardCorridor(
                    offset,
                    _locomotion.SteeringTarget - _locomotion.Position
                ) ||
                IsInsideForwardCorridor(
                    offset,
                    _locomotion.Destination - _locomotion.Position
                ) ||
                IsInsideForwardCorridor(
                    offset,
                    _sheepTransform.forward
                );
        }

        /// <summary>
        /// Проверяет, попадает ли игрок в передний коридор указанного направления движения.
        /// </summary>
        private bool IsInsideForwardCorridor(
            Vector3 playerOffset,
            Vector3 direction)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            direction.Normalize();
            float forwardDistance = Vector3.Dot(playerOffset, direction);

            if (forwardDistance <= 0.1f)
            {
                return false;
            }

            float lateralDistanceSquared = Mathf.Max(
                0f,
                playerOffset.sqrMagnitude - forwardDistance * forwardDistance
            );

            return lateralDistanceSquared <=
                _corridorHalfWidth * _corridorHalfWidth;
        }

        /// <summary>
        /// Ограничивает реакцию только спокойными состояниями, которые перемещают овцу к цели.
        /// </summary>
        private static bool CanMonitorState(
            SheepStateId state)
        {
            return state == SheepStateId.Wandering ||
                state == SheepStateId.Eating ||
                state == SheepStateId.Drinking ||
                state == SheepStateId.Resting ||
                state == SheepStateId.SeekingWater;
        }

        /// <summary>
        /// Возвращает овцу к прежней цели после завершения или невозможности выполнить обход.
        /// </summary>
        private void ResumeOriginalDestination()
        {
            _locomotion.TryMoveTo(_originalDestination);
            ResetReaction();
        }

        /// <summary>
        /// Сбрасывает временную реакцию, оставляя дальнейшее управление текущему состоянию FSM.
        /// </summary>
        private void ResetReaction()
        {
            _phase = ReactionPhase.None;
            _stalledDuration = 0f;
            _remainingWait = 0f;
            _detourElapsed = 0f;
            _interruptedState = SheepStateId.None;
        }
    }
}
