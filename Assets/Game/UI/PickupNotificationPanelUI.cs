using UnityEngine;
using UnityEngine.UI;

using TMPro;
using Game.Items;

namespace Game.UI
{
    /// <summary>
    /// Показывает справа на экране ограниченный список последних подобранных предметов.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/UI/Pickup Notification Panel")]
    public sealed class PickupNotificationPanelUI : MonoBehaviour
    {
        private struct PickupEntry
        {
            public ItemDefinition Definition;
            public Color32 ColorVariant;
            public int Amount;
            public float ElapsedTime;
        }

        private sealed class SlotView
        {
            public GameObject Root;
            public RectTransform RectTransform;
            public CanvasGroup CanvasGroup;
            public Image Background;
            public Image Icon;
            public TMP_Text NameLabel;
            public TMP_Text AmountLabel;
        }

        [Header("References")]
        [Tooltip("Инвентарь, из которого панель получает события успешного подбора.")]
        [SerializeField] private ItemInventory inventory;

        [Tooltip("Шрифт карточек. Если не задан, используется стандартный шрифт TextMeshPro.")]
        [SerializeField] private TMP_FontAsset fontAsset;

        [Header("Colored item icons")]
        [Tooltip("Общее оформление с палитрой и цветными спрайтами шерсти и носков.")]
        [SerializeField] private GameUITheme theme;
        [Tooltip("Только для этого предмета показываются цветные иконки шерсти.")]
        [SerializeField] private ItemDefinition woolItem;
        [Tooltip("Только для этого предмета показываются цветные иконки готовых носков.")]
        [SerializeField] private ItemDefinition socksItem;

        [Header("Layout")]
        [Tooltip("Число уведомлений, одновременно отображаемых в списке; максимум 12.")]
        [SerializeField, Range(1, 12)] private int slotCount = 4;

        [Tooltip("Положение панели слева направо: 0 — слева, 0.5 — по центру, 1 — справа.")]
        [SerializeField, Range(0f, 1f)] private float horizontalAnchor = 0.98f;

        [Tooltip("Высота якоря панели в долях экрана: 0 — низ, 1 — верх.")]
        [SerializeField, Range(0f, 1f)] private float verticalAnchor = 0.55f;

        [Tooltip("Отступ панели от ближайшего края экрана в UI-пикселях.")]
        [SerializeField, Min(0f)] private float rightMargin = 32f;

        [Tooltip("Ширина карточки в UI-пикселях.")]
        [SerializeField, Min(120f)] private float slotWidth = 300f;

        [Tooltip("Высота карточки в UI-пикселях.")]
        [SerializeField, Min(40f)] private float slotHeight = 72f;

        [Tooltip("Расстояние между карточками в UI-пикселях.")]
        [SerializeField, Min(0f)] private float slotSpacing = 8f;

        [Tooltip("Размер карточки последнего подбора относительно остальных.")]
        [SerializeField, Range(1f, 1.5f)] private float newestSlotScale = 1.08f;

        [Header("Appearance")]
        [Tooltip("Цвет фона карточек уведомлений.")]
        [SerializeField] private Color backgroundColor = new Color(0.18f, 0.13f, 0.1f, 0.58f);

        [Tooltip("Цвет текста названия предмета.")]
        [SerializeField] private Color nameColor = Color.white;

        [Tooltip("Цвет текста количества.")]
        [SerializeField] private Color amountColor = new Color(1f, 0.91f, 0.72f, 1f);

        [Tooltip("Цвет заглушки иконки, если у предмета не назначен Sprite.")]
        [SerializeField] private Color missingIconColor = new Color(1f, 0.78f, 0.42f, 1f);

        [Tooltip("Непрозрачность карточки до начала затухания.")]
        [SerializeField, Range(0f, 1f)] private float visibleOpacity = 1f;

        [Header("Lifetime")]
        [Tooltip("Сколько секунд карточка остаётся полностью видимой перед затуханием.")]
        [SerializeField, Min(0f)] private float visibleDuration = 2f;

        [Tooltip("Сколько секунд занимает плавное исчезновение карточки.")]
        [SerializeField, Min(0f)] private float fadeDuration = 0.45f;

        private PickupEntry[] _entries;
        private SlotView[] _slotViews;
        private RectTransform _panelRoot;
        private RectTransform _canvasRect;
        private Sprite _backgroundSprite;
        private int _activeEntryCount;

        /// <summary>
        /// Находит инвентарь игрока и создаёт ограниченный набор экранных слотов.
        /// </summary>
        private void Awake()
        {
            if (inventory == null)
            {
                inventory = GetComponentInParent<ItemInventory>();
            }

            int safeSlotCount = Mathf.Clamp(slotCount, 1, 12);
            _entries = new PickupEntry[safeSlotCount];
            _slotViews = new SlotView[safeSlotCount];
            CreatePanel();
        }

        /// <summary>
        /// Подписывается на события предметов, которые игрок действительно подобрал.
        /// </summary>
        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.ItemPickedUp += OnItemPickedUp;
            }
        }

        /// <summary>
        /// Обновляет время жизни уведомлений и удаляет карточки после затухания.
        /// </summary>
        private void Update()
        {
            if (_activeEntryCount == 0)
            {
                UpdatePanelHorizontalPosition();
                return;
            }

            UpdatePanelHorizontalPosition();

            float deltaTime = Time.unscaledDeltaTime;
            bool slotsChanged = false;

            for (int index = _activeEntryCount - 1; index >= 0; index--)
            {
                PickupEntry entry = _entries[index];
                entry.ElapsedTime += deltaTime;

                if (entry.ElapsedTime >= visibleDuration + fadeDuration)
                {
                    RemoveEntryAt(index);
                    slotsChanged = true;
                    continue;
                }

                _entries[index] = entry;
                UpdateSlotOpacity(index, entry.ElapsedTime);
            }

            if (slotsChanged)
            {
                RefreshSlots();
            }
        }

        /// <summary>
        /// Отписывается от инвентаря, чтобы не оставить обработчик после выключения панели.
        /// </summary>
        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.ItemPickedUp -= OnItemPickedUp;
            }
        }

        /// <summary>
        /// Поддерживает допустимые значения настроек панели при редактировании компонента.
        /// </summary>
        private void OnValidate()
        {
            slotCount = Mathf.Clamp(slotCount, 1, 12);
            rightMargin = Mathf.Max(0f, rightMargin);
            slotWidth = Mathf.Max(120f, slotWidth);
            slotHeight = Mathf.Max(40f, slotHeight);
            slotSpacing = Mathf.Max(0f, slotSpacing);
            visibleDuration = Mathf.Max(0f, visibleDuration);
            fadeDuration = Mathf.Max(0f, fadeDuration);
        }

        /// <summary>
        /// Сдвигает старые уведомления вверх и помещает новый подбор в нижний слот.
        /// </summary>
        private void OnItemPickedUp(
            ItemDefinition definition,
            Color32 colorVariant,
            int amount)
        {
            if (definition == null || amount <= 0 || _entries == null)
            {
                return;
            }

            int lastIndex = _entries.Length - 1;
            int shiftLimit = Mathf.Min(_activeEntryCount, lastIndex);

            for (int index = shiftLimit; index > 0; index--)
            {
                _entries[index] = _entries[index - 1];
            }

            _entries[0] = new PickupEntry
            {
                Definition = definition,
                ColorVariant = colorVariant,
                Amount = amount,
                ElapsedTime = 0f
            };

            _activeEntryCount = Mathf.Min(_activeEntryCount + 1, _entries.Length);
            RefreshSlots();
        }

        /// <summary>
        /// Создаёт правостороннюю панель и заранее подготавливает заданное число карточек.
        /// </summary>
        private void CreatePanel()
        {
            if (!(transform is RectTransform canvasRect))
            {
                Debug.LogError(
                    "PickupNotificationPanelUI должен находиться на объекте Canvas.",
                    this
                );
                enabled = false;
                return;
            }

            _canvasRect = canvasRect;
            GameObject panelObject = new GameObject("PickupNotifications", typeof(RectTransform));
            _panelRoot = panelObject.GetComponent<RectTransform>();
            _panelRoot.SetParent(canvasRect, false);
            _panelRoot.anchorMin = new Vector2(0f, verticalAnchor);
            _panelRoot.anchorMax = new Vector2(0f, verticalAnchor);
            _panelRoot.pivot = Vector2.zero;
            _panelRoot.sizeDelta = new Vector2(
                slotWidth,
                _entries.Length * slotHeight + Mathf.Max(0, _entries.Length - 1) * slotSpacing
            );
            UpdatePanelHorizontalPosition();

            _backgroundSprite = CreateBackgroundSprite();
            for (int index = 0; index < _slotViews.Length; index++)
            {
                _slotViews[index] = CreateSlot(index);
            }
        }

        // Все слоты используют один спрайт. При растяжении меняется только середина.
        private static Sprite CreateBackgroundSprite()
        {
            const int radius = 16;
            const int size = radius * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - 1f);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - 1f);
                    float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        }

        private void OnDestroy()
        {
            if (_backgroundSprite != null)
            {
                Destroy(_backgroundSprite.texture);
                Destroy(_backgroundSprite);
            }
        }

        /// <summary>
        /// Создаёт карточку с фоном, иконкой, названием и количеством предмета.
        /// </summary>
        private SlotView CreateSlot(int index)
        {
            GameObject slotObject = new GameObject(
                $"PickupSlot_{index + 1}",
                typeof(RectTransform),
                typeof(CanvasGroup),
                typeof(Image)
            );

            RectTransform slotRect = slotObject.GetComponent<RectTransform>();
            slotRect.SetParent(_panelRoot, false);
            slotRect.anchorMin = Vector2.zero;
            slotRect.anchorMax = Vector2.zero;
            slotRect.pivot = Vector2.zero;
            slotRect.sizeDelta = new Vector2(slotWidth, slotHeight);
            slotRect.anchoredPosition = new Vector2(0f, index * (slotHeight + slotSpacing));

            CanvasGroup canvasGroup = slotObject.GetComponent<CanvasGroup>();
            Image background = slotObject.GetComponent<Image>();
            background.sprite = _backgroundSprite;
            background.type = Image.Type.Sliced;
            background.color = backgroundColor;
            background.raycastTarget = false;

            Image icon = CreateImage(
                "ItemIcon",
                slotRect,
                new Vector2(12f, 0f),
                new Vector2(48f, 48f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f)
            );
            icon.preserveAspect = true;

            TMP_Text nameLabel = CreateText(
                "ItemName",
                slotRect,
                22f,
                nameColor,
                TextAlignmentOptions.Left,
                new Vector2(70f, 11f),
                new Vector2(slotWidth - 160f, 30f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f)
            );
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text amountLabel = CreateText(
                "Amount",
                slotRect,
                20f,
                amountColor,
                TextAlignmentOptions.Right,
                new Vector2(-12f, 0f),
                new Vector2(68f, 32f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f)
            );

            slotObject.SetActive(false);

            return new SlotView
            {
                Root = slotObject,
                RectTransform = slotRect,
                CanvasGroup = canvasGroup,
                Background = background,
                Icon = icon,
                NameLabel = nameLabel,
                AmountLabel = amountLabel
            };
        }

        /// <summary>
        /// Создаёт UI-изображение с указанными якорями и размерами внутри родительского элемента.
        /// </summary>
        private static Image CreateImage(
            string objectName,
            RectTransform parent,
            Vector2 anchoredPosition,
            Vector2 size,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject imageObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(Image)
            );
            RectTransform imageRect = imageObject.GetComponent<RectTransform>();
            imageRect.SetParent(parent, false);
            imageRect.anchorMin = anchorMin;
            imageRect.anchorMax = anchorMax;
            imageRect.pivot = anchorMin;
            imageRect.anchoredPosition = anchoredPosition;
            imageRect.sizeDelta = size;

            Image image = imageObject.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Создаёт текстовый UI-элемент с заданными параметрами выравнивания и геометрии.
        /// </summary>
        private TMP_Text CreateText(
            string objectName,
            RectTransform parent,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPosition,
            Vector2 size,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject textObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(TextMeshProUGUI)
            );
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.SetParent(parent, false);
            textRect.anchorMin = anchorMin;
            textRect.anchorMax = anchorMax;
            textRect.pivot = anchorMin;
            textRect.anchoredPosition = anchoredPosition;
            textRect.sizeDelta = size;

            TMP_Text text = textObject.GetComponent<TMP_Text>();
            if (fontAsset != null)
            {
                text.font = fontAsset;
            }

            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// Обновляет содержимое и масштаб всех слотов согласно текущему порядку подборов.
        /// </summary>
        private void RefreshSlots()
        {
            for (int index = 0; index < _slotViews.Length; index++)
            {
                SlotView slot = _slotViews[index];
                bool hasEntry = index < _activeEntryCount;
                slot.Root.SetActive(hasEntry);

                if (!hasEntry)
                {
                    continue;
                }

                PickupEntry entry = _entries[index];
                slot.NameLabel.text = string.IsNullOrWhiteSpace(entry.Definition.DisplayName)
                    ? entry.Definition.name
                    : entry.Definition.DisplayName;
                slot.AmountLabel.text = $"x{entry.Amount}";
                Sprite coloredIcon = GetColoredItemIcon(entry);
                slot.Icon.sprite = coloredIcon != null ? coloredIcon : entry.Definition.Icon;
                slot.Icon.color = coloredIcon != null ? Color.white : GetIconColor(entry);
                slot.RectTransform.localScale = index == 0
                    ? Vector3.one * newestSlotScale
                    : Vector3.one;
                slot.Background.color = backgroundColor;
                UpdateSlotOpacity(index, entry.ElapsedTime);
            }
        }

        /// <summary>
        /// Выбирает готовую иконку шерсти или носков по цвету; прочие предметы не заменяет.
        /// </summary>
        private Sprite GetColoredItemIcon(PickupEntry entry)
        {
            if (theme == null)
            {
                return null;
            }

            Sprite[] icons = entry.Definition == woolItem ? theme.woolColors :
                entry.Definition == socksItem ? theme.sockProducts : null;
            if (icons == null)
            {
                return null;
            }

            int colorIndex = theme.FindWoolColorIndex(entry.ColorVariant);
            return colorIndex >= 0 && colorIndex < icons.Length
                ? icons[colorIndex]
                : null;
        }

        /// <summary>
        /// Окрашивает варианты без готового спрайта и показывает заглушку для пустой иконки.
        /// </summary>
        private Color GetIconColor(PickupEntry entry)
        {
            if (entry.Definition.UsesColorVariant)
            {
                return (Color)entry.ColorVariant;
            }

            return entry.Definition.Icon != null
                ? Color.white
                : missingIconColor;
        }

        /// <summary>
        /// Рассчитывает плавную прозрачность слота после заданного времени полного показа.
        /// </summary>
        private void UpdateSlotOpacity(int index, float elapsedTime)
        {
            float fadeProgress = fadeDuration <= 0f
                ? (elapsedTime >= visibleDuration ? 1f : 0f)
                : Mathf.Clamp01((elapsedTime - visibleDuration) / fadeDuration);

            _slotViews[index].CanvasGroup.alpha = visibleOpacity * (1f - fadeProgress);
        }

        /// <summary>
        /// Перемещает панель по ширине Canvas, сохраняя отступ от его левого и правого краёв.
        /// </summary>
        private void UpdatePanelHorizontalPosition()
        {
            if (_panelRoot == null || _canvasRect == null)
            {
                return;
            }

            float availableWidth = Mathf.Max(
                0f,
                _canvasRect.rect.width - slotWidth - rightMargin * 2f
            );
            float horizontalPosition = rightMargin + availableWidth * horizontalAnchor;
            _panelRoot.anchoredPosition = new Vector2(horizontalPosition, 0f);
        }

        /// <summary>
        /// Удаляет истёкшую запись и сохраняет порядок оставшихся уведомлений.
        /// </summary>
        private void RemoveEntryAt(int index)
        {
            for (int currentIndex = index; currentIndex < _activeEntryCount - 1; currentIndex++)
            {
                _entries[currentIndex] = _entries[currentIndex + 1];
            }

            _activeEntryCount--;
            _entries[_activeEntryCount] = default;
        }
    }
}
