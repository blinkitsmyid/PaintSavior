using UnityEngine;
using UnityEngine.InputSystem;

using Game.Items;
using Game.UI;

namespace Game.Player
{
    /// <summary>
    /// Обрабатывает действие Interact и передаёт найденному кусту инвентарь игрока.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerBerryInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private BerryInventory berryInventory;
        [SerializeField] private MailPanelUI mailPanel;
        [SerializeField] private CraftUI craftUI;
        [SerializeField] private ItemInventory itemInventory;

        [Header("Interaction")]
        [SerializeField, Min(0.1f)] private float interactionDistance = 3f;
        [SerializeField] private LayerMask interactionMask = ~0;

        private PlayerInputActions _inputActions;
        private MailPanelUI _mailPanel;

        /// <summary>
        /// Создаёт экземпляр действий ввода и автоматически находит ссылки на камеру и инвентарь.
        /// </summary>
        private void Awake()
        {
            _inputActions =
                new PlayerInputActions();
            _mailPanel = mailPanel != null ? mailPanel : GetComponent<MailPanelUI>();
            if (craftUI == null) craftUI = FindFirstObjectByType<CraftUI>();
            if (itemInventory == null) itemInventory = GetComponent<ItemInventory>();

            if (playerCamera == null)
            {
                playerCamera =
                    GetComponentInChildren<Camera>();
            }

            if (berryInventory == null)
            {
                berryInventory =
                    GetComponent<BerryInventory>();
            }
        }

        /// <summary>
        /// Включает карту игрока и подписывается на действие E.
        /// </summary>
        private void OnEnable()
        {
            _inputActions.Player.Interact.performed += OnInteract;
            _inputActions.Player.Enable();
        }

        /// <summary>
        /// Отписывается от действия E и отключает карту игрока.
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
        /// Освобождает созданный экземпляр действий Input System после уничтожения компонента.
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
        /// Выполняет взаимодействие с кустом, находящимся в центре экрана на доступной дистанции.
        /// </summary>
        private void OnInteract(
            InputAction.CallbackContext context)
        {
            if (playerCamera == null)
            {
                return;
            }

            Ray interactionRay =
                playerCamera.ViewportPointToRay(
                    new Vector3(0.5f, 0.5f, 0f)
                );

            if (!Physics.Raycast(
                    interactionRay,
                    out RaycastHit hit,
                    interactionDistance,
                    interactionMask,
                    QueryTriggerInteraction.Ignore))
            {
                return;
            }

            BerryBush bush =
                hit.collider.GetComponentInParent<BerryBush>();

            Mailbox mailbox = hit.collider.GetComponentInParent<Mailbox>();
            if (mailbox != null)
            {
                if (_mailPanel != null)
                {
                    _mailPanel.Open(mailbox);
                }
                return;
            }

            SpinningStation station = hit.collider.GetComponentInParent<SpinningStation>();
            if (station != null)
            {
                if (craftUI != null) craftUI.Open(itemInventory);
                return;
            }

            if (bush == null || berryInventory == null)
            {
                return;
            }

            bush.TryCollect(berryInventory);
        }
    }
}
