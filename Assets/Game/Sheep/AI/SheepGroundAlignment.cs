using UnityEngine;
using UnityEngine.AI;

namespace Game.Sheep.AI
{
    // Отдельный узел между агентом и моделью сохраняет анимацию и подскоки SheepVisual.
    [DisallowMultipleComponent]
    public sealed class SheepGroundAlignment : MonoBehaviour
    {
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Transform visual;
        [Tooltip("Половина ширины и длины опоры между копытами в координатах модели.")]
        [SerializeField] private Vector2 halfFootprint = new Vector2(0.11f, 0.19f);
        [SerializeField, Min(0.01f)] private float maxHeightCorrection = 0.65f;
        [SerializeField, Range(0f, 45f)] private float maxTilt = 35f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Vector3 _up = Vector3.up;
        private bool _aligned;

        private void LateUpdate()
        {
            if (Time.timeScale == 0f)
            {
                return;
            }

            if (!agent.isActiveAndEnabled || !agent.isOnNavMesh || agent.isOnOffMeshLink ||
                !TryGetGround(agent.transform.position, maxHeightCorrection, out Vector3 center))
            {
                ResetAlignment();
                return;
            }

            Transform root = agent.transform;
            Vector3 scale = visual.lossyScale;
            Vector3 right = root.right * (halfFootprint.x * scale.x);
            Vector3 forward = root.forward * (halfFootprint.y * scale.z);
            float reach = maxHeightCorrection + forward.magnitude + right.magnitude;
            Vector3 normal = Vector3.up;
            float height = center.y;

            if (TryGetGround(center + forward - right, reach, out Vector3 frontLeft) &&
                TryGetGround(center + forward + right, reach, out Vector3 frontRight) &&
                TryGetGround(center - forward - right, reach, out Vector3 backLeft) &&
                TryGetGround(center - forward + right, reach, out Vector3 backRight))
            {
                // Усредняем обе пары ног, чтобы корпус не качался на мелких неровностях.
                Vector3 along = (frontLeft - backLeft) + (frontRight - backRight);
                Vector3 across = (frontRight - frontLeft) + (backRight - backLeft);
                Vector3 slope = Vector3.Cross(along, across).normalized;
                if (slope.y > 0f)
                {
                    normal = Vector3.RotateTowards(Vector3.up, slope, maxTilt * Mathf.Deg2Rad, 0f);
                    height = (frontLeft.y + frontRight.y + backLeft.y + backRight.y) * 0.25f;
                }
            }

            _up = _aligned ? Vector3.Slerp(_up, normal, 1f - Mathf.Exp(-16f * Time.deltaTime)) : normal;
            _aligned = true;
            float offset = Mathf.Clamp(height - root.position.y, -maxHeightCorrection, maxHeightCorrection);
            transform.SetPositionAndRotation(root.position + Vector3.up * offset,
                Quaternion.FromToRotation(Vector3.up, _up) * root.rotation);
        }

        private bool TryGetGround(Vector3 point, float reach, out Vector3 ground)
        {
            // Пропускаем саму овцу, траву, ягоды и остальные коллайдеры декора.
            int count = Physics.RaycastNonAlloc(point + Vector3.up * reach, Vector3.down,
                _hits, reach * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            ground = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].collider is not TerrainCollider)
                {
                    continue;
                }

                float distance = Mathf.Abs(_hits[i].point.y - point.y);
                if (distance < nearest)
                {
                    nearest = distance;
                    ground = _hits[i].point;
                }
            }
            return nearest < float.PositiveInfinity;
        }

        private void OnDisable() => ResetAlignment();

        private void ResetAlignment()
        {
            _aligned = false;
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
    }
}
