using UnityEngine;
using UnityEngine.InputSystem;

using Game.Animals.Core;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerSheepInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;

        [Header("Interaction")]
        [SerializeField, Min(0.1f)] private float interactionDistance = 3f;
        [SerializeField] private LayerMask interactionMask = ~0;

        private PlayerInputActions _inputActions;
        private PlayerEquipment _equipment;

        /// <summary>
        /// Находит экипировку игрока и камеру, используемую для выбора цели взаимодействия.
        /// </summary>
        private void Awake()
        {
            _equipment = GetComponent<PlayerEquipment>();

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }
        }

        /// <summary>
        /// Подписывается на действие E для стрижки или кормления животного.
        /// </summary>
        private void OnEnable()
        {
            _inputActions ??= new PlayerInputActions();
            _inputActions.Player.Interact.performed += OnInteract;
            _inputActions.Player.Interact.Enable();
        }

        /// <summary>
        /// Отписывается от действия игрока при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            if (_inputActions == null)
            {
                return;
            }

            _inputActions.Player.Interact.performed -= OnInteract;
            _inputActions.Player.Disable();
        }

        /// <summary>
        /// Освобождает экземпляр действий ввода после уничтожения компонента.
        /// </summary>
        private void OnDestroy()
        {
            if (_inputActions == null)
            {
                return;
            }

            _inputActions.Dispose();
            _inputActions = null;
        }

        /// <summary>
        /// Передаёт животному команду кормления или стрижки в зависимости от предмета в руках.
        /// </summary>
        private void OnInteract(
            InputAction.CallbackContext context)
        {
            if (playerCamera == null)
            {
                return;
            }

            Ray ray = playerCamera.ViewportPointToRay(
                new Vector3(0.5f, 0.5f, 0f)
            );

            if (!Physics.Raycast(
                    ray,
                    out RaycastHit hit,
                    interactionDistance,
                    interactionMask,
                    QueryTriggerInteraction.Ignore))
            {
                return;
            }

            IAnimalInteractable animal =
                hit.collider.GetComponentInParent(
                    typeof(IAnimalInteractable)
                ) as IAnimalInteractable;

            if (animal != null)
            {
                if (_equipment != null &&
                    _equipment.CurrentTool == EquippedTool.Carrot)
                {
                    bool feedingSucceeded = animal.TryInteract(
                        AnimalInteractionType.Feed,
                        transform
                    );

                    if (feedingSucceeded)
                    {
                        _equipment.SetCarrotEquipped(false);
                    }

                    return;
                }

                animal.TryInteract(
                    AnimalInteractionType.Shear,
                    transform
                );
            }
        }
    }
}
