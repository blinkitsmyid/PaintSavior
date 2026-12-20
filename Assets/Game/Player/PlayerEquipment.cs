using System;

using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Описывает предмет, который сейчас находится в руках игрока.
    /// </summary>
    public enum EquippedTool
    {
        None = 0,
        Slingshot = 1,
        Carrot = 2
    }

    /// <summary>
    /// Управляет предметом в руках: Q переключает рогатку, R переключает морковку.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerEquipment : MonoBehaviour
    {
        [Tooltip("Корневой объект рогатки. Все дочерние части включаются и выключаются вместе с ним.")]
        [SerializeField] private GameObject slingshotRoot;

        private PlayerInputActions _inputActions;
        private InputAction _toggleCarrotAction;

        public EquippedTool CurrentTool { get; private set; }

        public bool IsSlingshotEquipped =>
            CurrentTool == EquippedTool.Slingshot;

        public bool IsPaintGunEquipped =>
            IsSlingshotEquipped;

        public event Action<bool> EquipmentChanged;
        public event Action<EquippedTool> ToolChanged;

        /// <summary>
        /// Устанавливает начальное состояние экипировки без вызова событий.
        /// </summary>
        private void Awake()
        {
            CurrentTool = EquippedTool.None;
            ApplySlingshotVisibility(false);
        }

        /// <summary>
        /// Включает карту игрока и подписывается на переключение рогатки и морковки.
        /// </summary>
        private void OnEnable()
        {
            if (_inputActions == null)
            {
                _inputActions = new PlayerInputActions();
                _toggleCarrotAction = _inputActions.Player.Get().AddAction(
                    "ToggleCarrot", InputActionType.Button, "<Keyboard>/r");
            }

            _inputActions.Player.ToggleSlingshot.performed +=
                OnToggleSlingshot;
            _toggleCarrotAction.performed += OnToggleCarrot;

            _inputActions.Player.ToggleSlingshot.Enable();
            _toggleCarrotAction.Enable();
        }

        /// <summary>
        /// Отписывается от переключения предметов и отключает карту игрока.
        /// </summary>
        private void OnDisable()
        {
            if (_inputActions == null)
            {
                return;
            }

            _inputActions.Player.ToggleSlingshot.performed -=
                OnToggleSlingshot;
            _toggleCarrotAction.performed -= OnToggleCarrot;

            _inputActions.Player.Disable();
        }

        /// <summary>
        /// Освобождает экземпляр Input System после уничтожения компонента.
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
        /// Достаёт рогатку по Q или убирает её, если она уже в руках.
        /// </summary>
        private void OnToggleSlingshot(
            InputAction.CallbackContext context)
        {
            SetSlingshotEquipped(!IsSlingshotEquipped);
        }

        /// <summary>
        /// Достаёт морковку по R или убирает её, если она уже в руках.
        /// </summary>
        private void OnToggleCarrot(
            InputAction.CallbackContext context)
        {
            SetCarrotEquipped(CurrentTool != EquippedTool.Carrot);
        }

        /// <summary>
        /// Устанавливает, находится ли рогатка в руках игрока, и уведомляет подписчиков об изменении.
        /// </summary>
        public void SetSlingshotEquipped(
            bool equipped)
        {
            EquippedTool nextTool =
                equipped
                    ? EquippedTool.Slingshot
                    : EquippedTool.None;

            SetEquippedTool(nextTool);
        }

        /// <summary>
        /// Устанавливает предмет в руках, обновляет видимость рогатки и сообщает об изменении подписчикам.
        /// </summary>
        public void SetEquippedTool(
            EquippedTool tool)
        {
            if (!Enum.IsDefined(typeof(EquippedTool), tool) || CurrentTool == tool)
            {
                return;
            }

            CurrentTool = tool;
            ApplySlingshotVisibility(IsSlingshotEquipped);
            EquipmentChanged?.Invoke(IsSlingshotEquipped);
            ToolChanged?.Invoke(CurrentTool);
        }

        /// <summary>
        /// Выбирает морковку или убирает её из рук, если она была текущим предметом.
        /// </summary>
        public void SetCarrotEquipped(
            bool equipped)
        {
            if (equipped)
            {
                SetEquippedTool(EquippedTool.Carrot);
                return;
            }

            if (CurrentTool == EquippedTool.Carrot)
            {
                SetEquippedTool(EquippedTool.None);
            }
        }

        /// <summary>
        /// Синхронизирует активность корня рогатки с текущим инструментом игрока.
        /// </summary>
        private void ApplySlingshotVisibility(
            bool visible)
        {
            if (slingshotRoot == null ||
                slingshotRoot == gameObject)
            {
                return;
            }

            slingshotRoot.SetActive(visible);
        }

        /// <summary>
        /// Сохраняет совместимость со старым PaintShooter, перенаправляя вызов на состояние рогатки.
        /// </summary>
        public void SetPaintGunEquipped(
            bool equipped)
        {
            SetSlingshotEquipped(equipped);
        }
    }
}
