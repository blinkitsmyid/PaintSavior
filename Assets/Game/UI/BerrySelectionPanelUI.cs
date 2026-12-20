using UnityEngine;
using UnityEngine.UI;
using TMPro;

using Game.Items;
using Game.Paint;
using Game.Player;

namespace Game.UI
{
    /// <summary>
    /// Показывает панель выбора ягод во время прицеливания и обновляет её слоты по данным инвентаря.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BerrySelectionPanelUI : MonoBehaviour
    {
        /// <summary>
        /// Описывает визуальные элементы одного слота выбора ягоды.
        /// </summary>
        [System.Serializable]
        private sealed class BerrySlotView
        {
            [SerializeField] private BerryType berryType;
            [SerializeField] private GameObject slotRoot;
            [SerializeField] private Image icon;
            [SerializeField] private TMP_Text amountLabel;
            [SerializeField] private Image selectionHighlight;
        
            public BerryType BerryType => berryType;

            public GameObject SlotRoot => slotRoot;

            public Image Icon => icon;

            public TMP_Text AmountLabel => amountLabel;

            public Image SelectionHighlight => selectionHighlight;
        }

        [Header("References")]
        [Tooltip("Корень панели, который включается только во время прицеливания.")]
        [SerializeField] private GameObject panelRoot;

        [Tooltip("RectTransform панели для позиционирования рядом с рогаткой.")]
        [SerializeField] private RectTransform panelRect;

        [Tooltip("Точка на рогатке, рядом с которой должна появляться панель.")]
        [SerializeField] private Transform slingshotUIAnchor;

        [Tooltip("Камера, используемая для перевода мировой позиции якоря в экранные координаты.")]
        [SerializeField] private Camera playerCamera;

        [Tooltip("Инвентарь игрока с количествами ягод и выбранным типом.")]
        [SerializeField] private BerryInventory inventory;

        [Tooltip("Система экипировки игрока.")]
        [SerializeField] private PlayerEquipment equipment;

        [Tooltip("Контроллер прицеливания рогатки.")]
        [SerializeField] private PaintShooter shooter;

        [Header("Layout")]
        [Tooltip("Экранное смещение панели относительно якоря рогатки.")]
        [SerializeField] private Vector2 screenOffset =
            new Vector2(120f, 0f);
        [SerializeField] private BerryArcLayout arcLayout;
        [Header("Slot Views")]
        [Tooltip("Три слота в порядке, заданном их BerryType.")]
        [SerializeField] private BerrySlotView[] slots =
            new BerrySlotView[0];

        [Header("Colors")]
        [SerializeField] private Color availableIconColor = Color.white;
        [SerializeField] private Color unavailableIconColor =
            new Color(1f, 1f, 1f, 0.35f);

        private bool _isPanelVisible;
        private GameObject _crosshair;
        private Texture2D _dotTexture;

        private void CreateCrosshair()
        {
            const int diameter = 10;
            const float radius = diameter * 0.5f;
            _dotTexture = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < diameter; y++)
            {
                for (int x = 0; x < diameter; x++)
                {
                    var offset = new Vector2(x + 0.5f - radius, y + 0.5f - radius);
                    float alpha = Mathf.Clamp01(radius + 0.5f - offset.magnitude);
                    _dotTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            _dotTexture.Apply(false, true);

            _crosshair = new GameObject("AimDot", typeof(RectTransform), typeof(RawImage));
            var dot = _crosshair.GetComponent<RawImage>();
            dot.texture = _dotTexture;
            dot.color = new Color32(245, 225, 192, 255);
            dot.raycastTarget = false;
            RectTransform center = dot.rectTransform;
            center.SetParent(transform, false);
            center.anchorMin = center.anchorMax = new Vector2(0.5f, 0.5f);
            center.anchoredPosition = Vector2.zero;
            center.sizeDelta = Vector2.one * diameter;
            _crosshair.SetActive(false);
        }

        private void OnDestroy()
        {
            Destroy(_dotTexture);
        }

        /// <summary>
        /// Находит зависимости на объекте игрока и подготавливает RectTransform панели.
        /// </summary>
        private void Awake()
        {
            CreateCrosshair();

            if (inventory == null)
            {
                inventory =
                    GetComponentInParent<BerryInventory>();
            }

            if (equipment == null)
            {
                equipment =
                    GetComponentInParent<PlayerEquipment>();
            }

            if (shooter == null)
            {
                shooter =
                    GetComponentInParent<PaintShooter>();
            }

            if (playerCamera == null)
            {
                playerCamera =
                    Camera.main;
            }

            if (panelRect == null && panelRoot != null)
            {
                panelRect =
                    panelRoot.GetComponent<RectTransform>();
            }
        }

        /// <summary>
        /// Подписывается на изменения выбранной ягоды, количества и экипировки.
        /// </summary>
        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.SelectedBerryChanged +=
                    OnSelectedBerryChanged;

                inventory.AmountChanged +=
                    OnBerryAmountChanged;
            }

            if (equipment != null)
            {
                equipment.ToolChanged +=
                    OnToolChanged;
            }
        }

        /// <summary>
        /// Показывает начальное состояние панели после инициализации игровых данных.
        /// </summary>
        private void Start()
        {
            RefreshPanelState();
        }

        /// <summary>
        /// Проверяет состояние прицеливания и обновляет положение видимой панели.
        /// </summary>
        private void Update()
        {
            RefreshPanelState();

            if (_isPanelVisible)
            {
                UpdatePanelPosition();
            }
        }

        /// <summary>
        /// Отписывается от игровых событий при отключении UI-компонента.
        /// </summary>
        private void OnDisable()
        {
            _crosshair.SetActive(false);

            if (inventory != null)
            {
                inventory.SelectedBerryChanged -=
                    OnSelectedBerryChanged;

                inventory.AmountChanged -=
                    OnBerryAmountChanged;
            }

            if (equipment != null)
            {
                equipment.ToolChanged -=
                    OnToolChanged;
            }
        }

        /// <summary>
        /// Обновляет слоты после смены выбранного типа ягоды.
        /// </summary>
        private void OnSelectedBerryChanged(
            BerryType type)
        {
            RefreshPanelState();
        }

        /// <summary>
        /// Обновляет количества после изменения инвентаря.
        /// </summary>
        private void OnBerryAmountChanged(
            BerryType type,
            int currentAmount,
            int capacity)
        {
            RefreshPanelState();
        }

        /// <summary>
        /// Обновляет видимость панели после смены экипированного инструмента.
        /// </summary>
        private void OnToolChanged(
            EquippedTool tool)
        {
            RefreshPanelState();
        }

        /// <summary>
        /// Показывает или скрывает панель и обновляет её содержимое.
        /// </summary>
        private void RefreshPanelState()
        {
            bool showCrosshair = Time.timeScale > 0f && equipment != null &&
                (equipment.IsSlingshotEquipped || equipment.CurrentTool == EquippedTool.Carrot);
            if (_crosshair.activeSelf != showCrosshair)
            {
                _crosshair.SetActive(showCrosshair);
            }

            bool shouldShow =
                equipment != null &&
                equipment.IsSlingshotEquipped &&
                shooter != null &&
                shooter.IsAiming;

            _isPanelVisible = shouldShow;

            if (panelRoot != null &&
                panelRoot.activeSelf != shouldShow)
            {
                panelRoot.SetActive(shouldShow);
            }

            if (!shouldShow)
            {
                return;
            }

            UpdateSlotViews();
            UpdatePanelPosition();
        }

        /// <summary>
        /// Обновляет количество, цвет и подсветку каждого слота панели.
        /// </summary>
        private void UpdateSlotViews()
        {
            if (inventory == null || slots == null)
            {
                return;
            }

            BerryType selectedType =
                inventory.SelectedBerryType;

            for (int index = 0; index < slots.Length; index++)
            {
                BerrySlotView slot =
                    slots[index];

                if (slot == null)
                {
                    continue;
                }

                int amount =
                    inventory.GetAmount(slot.BerryType);

                if (slot.SlotRoot != null)
                {
                    slot.SlotRoot.SetActive(true);
                }

                if (slot.AmountLabel != null)
                {
                    slot.AmountLabel.text =
                        slot.AmountLabel.text = $"×{amount}";
                }

                if (slot.Icon != null)
                {
                    slot.Icon.color =
                        amount > 0
                            ? availableIconColor
                            : unavailableIconColor;
                }

                if (slot.SelectionHighlight != null)
                {
                    slot.SelectionHighlight.enabled =
                        slot.BerryType == selectedType &&
                        amount > 0;
                }
                if (arcLayout != null &&
                    slot.SlotRoot != null &&
                    slot.BerryType == selectedType)
                {
                    arcLayout.Select((RectTransform)slot.SlotRoot.transform);
                }
            }
        }

        /// <summary>
        /// Переводит мировую позицию якоря рогатки в экранную позицию панели.
        /// </summary>
        private void UpdatePanelPosition()
        {
            if (panelRect == null ||
                slingshotUIAnchor == null ||
                playerCamera == null)
            {
                return;
            }

            Vector3 screenPosition =
                playerCamera.WorldToScreenPoint(
                    slingshotUIAnchor.position);

            panelRect.position =
                screenPosition +
                new Vector3(
                    screenOffset.x,
                    screenOffset.y,
                    0f);
        }
    }
}
