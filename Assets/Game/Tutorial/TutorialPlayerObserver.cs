using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tutorial
{
    /// <summary>
    /// Подтверждает ходьбу, поворот камеры и прыжок игрока для обучения.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Player Observer")]
    public sealed class TutorialPlayerObserver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private PlayerController player;
        [SerializeField] private Camera playerCamera;

        [Header("Training Thresholds")]
        [SerializeField, Min(0.1f)] private float walkingDistance = 2f;
        [SerializeField, Min(1f)] private float lookingAngle = 45f;

        private TutorialTaskDefinition _observedTask;
        private Vector3 _previousPosition;
        private Quaternion _previousLookRotation;
        private float _walkedDistance;
        private float _turnedAngle;
        private bool _movementReported;
        private bool _lookingReported;
        private bool _jumpReported;
        private bool _jumpRequested;
        private CharacterController _characterController;

        /// <summary>
        /// Находит контроллер обучения и экземпляр игрока, если их не назначили в Inspector.
        /// </summary>
        private void Awake()
        {
            if (tutorialController == null)
            {
                tutorialController = GetComponentInParent<TutorialController>();
            }

            ResolvePlayer();
        }

        /// <summary>
        /// Начинает наблюдение с текущих координат игрока и направления камеры.
        /// </summary>
        private void OnEnable()
        {
            ResetForCurrentTask();
        }

        /// <summary>
        /// Проверяет, что игрок действительно прошёл расстояние или повернул камеру после ввода.
        /// </summary>
        private void LateUpdate()
        {
            if (tutorialController == null || !tutorialController.IsRunning)
            {
                return;
            }

            if (player == null || playerCamera == null)
            {
                ResolvePlayer();

                if (player == null || playerCamera == null)
                {
                    return;
                }

                ResetForCurrentTask();
            }

            if (tutorialController.CurrentTask != _observedTask)
            {
                ResetForCurrentTask();
            }

            Vector3 position = player.transform.position;
            Quaternion lookRotation = playerCamera.transform.rotation;

            if (!player.isActiveAndEnabled || _observedTask == null)
            {
                _previousPosition = position;
                _previousLookRotation = lookRotation;
                return;
            }

            if (!_movementReported &&
                TaskHasCondition(TutorialConditionType.PlayerMoved) &&
                IsMovementKeyPressed())
            {
                Vector3 displacement = position - _previousPosition;
                displacement.y = 0f;
                _walkedDistance += displacement.magnitude;

                if (_walkedDistance >= walkingDistance)
                {
                    _movementReported = true;
                    tutorialController.ReportProgress(TutorialConditionType.PlayerMoved);
                }
            }

            if (tutorialController.CurrentTask == _observedTask &&
                !_lookingReported &&
                TaskHasCondition(TutorialConditionType.CameraRotated) &&
                Mouse.current != null &&
                Mouse.current.delta.ReadValue().sqrMagnitude > 0f)
            {
                _turnedAngle += Quaternion.Angle(
                    _previousLookRotation,
                    lookRotation
                );

                if (_turnedAngle >= lookingAngle)
                {
                    _lookingReported = true;
                    tutorialController.ReportProgress(TutorialConditionType.CameraRotated);
                }
            }

            if (tutorialController.CurrentTask == _observedTask &&
                !_jumpReported &&
                TaskHasCondition(TutorialConditionType.PlayerJumped))
            {
                if (Keyboard.current != null &&
                    Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    _jumpRequested = true;
                }

                if (_jumpRequested && _characterController != null &&
                    !_characterController.isGrounded)
                {
                    _jumpReported = true;
                    tutorialController.ReportProgress(
                        TutorialConditionType.PlayerJumped);
                }
            }

            _previousPosition = position;
            _previousLookRotation = lookRotation;
        }

        /// <summary>
        /// Находит активного игрока и его игровую камеру в текущей сцене.
        /// </summary>
        private void ResolvePlayer()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
            }

            if (playerCamera == null && player != null)
            {
                playerCamera = player.GetComponentInChildren<Camera>();
            }

            if (_characterController == null && player != null)
            {
                _characterController = player.GetComponent<CharacterController>();
            }
        }

        /// <summary>
        /// Сбрасывает накопленные показатели при переходе к новому заданию.
        /// </summary>
        private void ResetForCurrentTask()
        {
            _observedTask = tutorialController != null
                ? tutorialController.CurrentTask
                : null;
            _walkedDistance = 0f;
            _turnedAngle = 0f;
            _movementReported = false;
            _lookingReported = false;
            _jumpReported = false;
            _jumpRequested = false;

            if (player != null)
            {
                _previousPosition = player.transform.position;
            }

            if (playerCamera != null)
            {
                _previousLookRotation = playerCamera.transform.rotation;
            }
        }

        /// <summary>
        /// Проверяет, содержит ли активное задание условие указанного действия игрока.
        /// </summary>
        private bool TaskHasCondition(TutorialConditionType type)
        {
            for (int index = 0; index < _observedTask.Conditions.Count; index++)
            {
                TutorialConditionDefinition condition = _observedTask.Conditions[index];

                if (condition != null && condition.ConditionType == type)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Возвращает признак удержания хотя бы одной клавиши перемещения WASD.
        /// </summary>
        private static bool IsMovementKeyPressed()
        {
            Keyboard keyboard = Keyboard.current;

            return keyboard != null &&
                (keyboard.wKey.isPressed || keyboard.aKey.isPressed ||
                 keyboard.sKey.isPressed || keyboard.dKey.isPressed);
        }
    }
}
