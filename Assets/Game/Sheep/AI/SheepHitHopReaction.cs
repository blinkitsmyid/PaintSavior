using UnityEngine;
using UnityEngine.AI;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Выполняет короткий отскок после попадания, оставляя основное поведение овцы под управлением FSM.
    /// </summary>
    internal sealed class SheepHitHopReaction
    {
        private readonly NavMeshAgent _agent;
        private readonly Transform _visualRoot;
        private readonly float _distance;
        private readonly float _height;
        private readonly float _duration;

        private Vector3 _visualStartPosition;
        private float _elapsed;

        /// <summary>
        /// Создаёт реакцию с навигационным агентом, визуальной моделью и параметрами отскока.
        /// </summary>
        public SheepHitHopReaction(
            NavMeshAgent agent,
            Transform visualRoot,
            float distance,
            float height,
            float duration)
        {
            _agent = agent;
            _visualRoot = visualRoot;
            _distance = Mathf.Max(0f, distance);
            _height = Mathf.Max(0f, height);
            _duration = Mathf.Max(0.01f, duration);
        }

        public bool IsActive { get; private set; }

        /// <summary>
        /// Начинает реакцию на удар и выбирает безопасную точку на NavMesh в направлении полёта ягоды.
        /// </summary>
        public void Start(Vector3 sourcePosition, Vector3 hitPosition)
        {
            if (_visualRoot != null && !IsActive)
            {
                _visualStartPosition = _visualRoot.localPosition;
            }

            _elapsed = 0f;
            IsActive = true;

            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh ||
                _distance <= 0f)
            {
                return;
            }

            Vector3 direction = hitPosition - sourcePosition;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = _agent.transform.forward;
                direction.y = 0f;
            }

            direction.Normalize();
            Vector3 target = _agent.nextPosition + direction * _distance;
            if (!NavMesh.SamplePosition(target, out NavMeshHit landing,
                    0.35f, _agent.areaMask) ||
                NavMesh.Raycast(_agent.nextPosition, landing.position,
                    out _, _agent.areaMask))
            {
                _agent.isStopped = true;
                return;
            }

            _agent.isStopped = false;
            _agent.stoppingDistance = 0f;
            _agent.speed = Mathf.Max(_agent.speed, _distance / _duration);
            if (!_agent.SetDestination(landing.position))
            {
                _agent.isStopped = true;
            }
        }

        /// <summary>
        /// Обновляет дугу визуальной модели и сообщает, продолжается ли отскок.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (!IsActive)
            {
                return false;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            float progress = Mathf.Clamp01(_elapsed / _duration);
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = _visualStartPosition +
                    Vector3.up * (Mathf.Sin(progress * Mathf.PI) * _height);
            }

            if (progress >= 1f)
            {
                Cancel();
            }

            return IsActive;
        }

        /// <summary>
        /// Завершает реакцию и возвращает визуальную модель на исходную высоту.
        /// </summary>
        public void Cancel()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            _elapsed = 0f;
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = _visualStartPosition;
            }
        }
    }
}
