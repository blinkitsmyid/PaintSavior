using UnityEngine;
using UnityEngine.AI;

namespace Game.Animals.Core
{
    /// <summary>
    /// Управляет перемещением животного через NavMeshAgent.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class AnimalLocomotion : MonoBehaviour
    {
        private NavMeshPath _departurePath;
        [Header("Configuration")]
        [SerializeField] private AnimalDefinition definition;

        [SerializeField] private NavMeshAgent agent;

        [Header("Walking")]
        [SerializeField, Min(0.01f)] private float walkSpeed = 1.2f;
        [SerializeField, Min(0.01f)] private float arrivalDistance = 0.2f;

        /// <summary>
        /// Возвращает текущую мировую позицию животного.
        /// </summary>
        public Vector3 Position => transform.position;

        /// <summary>
        /// Показывает, готов ли NavMeshAgent принимать команды движения.
        /// </summary>
        public bool IsReady =>
            agent != null && agent.enabled && agent.isOnNavMesh;

        /// <summary>
        /// Возвращает следующий навигационный ориентир текущего пути.
        /// </summary>
        public Vector3 SteeringTarget =>
            IsReady ? agent.steeringTarget : transform.position;

        /// <summary>
        /// Возвращает конечную точку текущего пути, если путь доступен.
        /// </summary>
        public Vector3 Destination =>
            IsReady && agent.hasPath ? agent.destination : transform.position;

        /// <summary>
        /// Показывает, что агент имеет рассчитанный путь и может двигаться по нему.
        /// </summary>
        public bool HasActivePath =>
            IsReady && agent.hasPath && !agent.pathPending;

        /// <summary>
        /// Возвращает маску областей NavMesh, доступных агенту.
        /// </summary>
        public int AreaMask =>
            IsReady ? agent.areaMask : NavMesh.AllAreas;

        /// <summary>
        /// Показывает, достигло ли животное текущей точки назначения.
        /// </summary>
        public bool HasReachedDestination
        {
            get
            {
                if (!IsReady || agent.pathPending)
                {
                    return false;
                }

                if (agent.remainingDistance > agent.stoppingDistance)
                {
                    return false;
                }

                return !agent.hasPath ||
                    agent.velocity.sqrMagnitude <= 0.001f;
            }
        }

        /// <summary>
        /// Показывает, что текущий путь животного недействителен.
        /// </summary>
        public bool HasInvalidPath =>
            IsReady && !agent.pathPending &&
            agent.pathStatus == NavMeshPathStatus.PathInvalid;

        /// <summary>
        /// Находит NavMeshAgent на объекте животного при запуске.
        /// </summary>
        private void Awake()
        {
            _departurePath = new NavMeshPath();

            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }
        }

        /// <summary>
        /// Проверяет диапазоны параметров движения в редакторе.
        /// </summary>
        private void OnValidate()
        {
            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }

            walkSpeed = Mathf.Max(0.01f, walkSpeed);
            arrivalDistance = Mathf.Max(0.01f, arrivalDistance);
        }

        /// <summary>
        /// Отправляет животное к указанной точке на NavMesh.
        /// </summary>
        public bool TryMoveTo(
            Vector3 destination)
        {
            return TryMoveTo(destination, 1f);
        }

        /// <summary>
        /// Отправляет животное к точке с множителем базовой скорости ходьбы.
        /// </summary>
        public bool TryMoveTo(
            Vector3 destination,
            float speedMultiplier)
        {
            if (!IsReady)
            {
                return false;
            }

            float baseSpeed = GetBaseWalkSpeed();
            agent.speed = baseSpeed * Mathf.Max(0.01f, speedMultiplier);
            agent.stoppingDistance = definition != null
                ? definition.ArrivalDistance
                : arrivalDistance;
            agent.isStopped = false;

            return agent.SetDestination(destination);
        }

        /// <summary>
        /// Находит достижимое место для отхода от объекта и начинает движение к нему.
        /// </summary>
        public bool TryMoveAwayFrom(Vector3 source, float distance)
        {
            if (!IsReady || distance <= 0f)
            {
                return false;
            }

            Vector3 direction = Position - source;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
            {
                direction = transform.forward;
                direction.y = 0f;
            }

            direction.Normalize();
            int firstOffset = Random.Range(0, 8);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float angle = ((firstOffset + attempt) % 8) * 45f;
                Vector3 candidate = Position +
                    Quaternion.Euler(0f, angle, 0f) * direction * distance;

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit,
                        0.75f, agent.areaMask) ||
                    (hit.position - source).sqrMagnitude <
                    distance * distance * 0.64f ||
                    !agent.CalculatePath(hit.position, _departurePath) ||
                    _departurePath.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }

                return TryMoveTo(hit.position);
            }

            return false;
        }

        /// <summary>
        /// Приостанавливает агента, сохраняя рассчитанный путь для последующего продолжения.
        /// </summary>
        public void PausePreservingPath()
        {
            if (HasActivePath)
            {
                agent.isStopped = true;
            }
        }

        /// <summary>
        /// Возобновляет движение по сохранённому пути, если он всё ещё доступен.
        /// </summary>
        public void ResumePath()
        {
            if (IsReady && agent.hasPath)
            {
                agent.isStopped = false;
            }
        }

        /// <summary>
        /// Плавно разворачивает остановившееся животное к мировой точке и сообщает, когда оно уже смотрит туда.
        /// </summary>
        public bool FaceTowards(
            Vector3 worldTarget,
            float deltaTime)
        {
            if (!IsReady)
            {
                return false;
            }

            Vector3 direction = worldTarget - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude <= 0.0001f)
            {
                return true;
            }

            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                agent.angularSpeed * Mathf.Max(0f, deltaTime)
            );

            return Quaternion.Angle(transform.rotation, targetRotation) <= 1f;
        }

        /// <summary>
        /// Останавливает животное и сбрасывает текущий путь.
        /// </summary>
        public void Stop()
        {
            if (!IsReady)
            {
                return;
            }

            agent.isStopped = true;
            agent.speed = GetBaseWalkSpeed();

            if (agent.hasPath)
            {
                agent.ResetPath();
            }
        }

        /// <summary>
        /// Возвращает обычную скорость ходьбы из конфигурации животного или локальной настройки компонента.
        /// </summary>
        private float GetBaseWalkSpeed()
        {
            return definition != null
                ? definition.WalkSpeed
                : walkSpeed;
        }
    }
}
