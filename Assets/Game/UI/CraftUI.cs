using Game.Items;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает рецепт носков и обменивает шерсть выбранного цвета на готовый предмет.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CraftUI : MonoBehaviour
    {
        [Header("Recipe")]
        [SerializeField] private ItemDefinition woolItem;
        [SerializeField] private ItemDefinition socksItem;
        [Tooltip("Если назначен, эскиз должен находиться в инвентаре. Он остаётся у игрока.")]
        [SerializeField] private ItemDefinition sketchItem;
        [SerializeField, Min(1)] private int woolCost = 1;
        [SerializeField] private Sprite sketchImage;

        [Header("Colors")]
        [SerializeField] private Color[] colors =
        {
            (Color)new Color32(251, 116, 110, 255),
            (Color)new Color32(253, 210, 80, 255),
            (Color)new Color32(113, 151, 249, 255),
            (Color)new Color32(178, 225, 102, 255),
            (Color)new Color32(160, 215, 250, 255),
            (Color)new Color32(252, 165, 199, 255),
            (Color)new Color32(202, 147, 235, 255)
        };

        [Header("Appearance")]
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite panelBackground;
        [SerializeField] private Sprite buttonBackground;
        [SerializeField] private Vector2 panelSize = new Vector2(900, 520);
        [SerializeField] private Vector2 panelPosition;
        [SerializeField, Min(0.5f)] private float uiScale = 1f;
        [Header("Confirmation")]
        [Tooltip("Белая иконка ресурса с прозрачным фоном. Окрашивается в выбранный цвет.")]
        [SerializeField] private Sprite confirmationIcon;
        [SerializeField] private Vector2 confirmationSize = new Vector2(310, 285);
        [Header("Controls")]
        [SerializeField] private Behaviour[] gameplayControls;

        private GameObject _canvas;
        private Image _preview;
        private Image[] _swatches;
        private Image[] _borders;
        private Button _craft;
        private TMP_Text _status;
        private GameObject _confirmation;
        private Image _confirmIcon;
        private TMP_Text _confirmAmount;
        private Button _confirmUse;
        private ItemInventory _inventory;
        private int _selected;
        private bool _open;
        private bool[] _controlsEnabled;
        private float _previousScale;
        private CursorLockMode _previousLock;
        private bool _previousVisible;
        private Texture2D _circleTexture;
        private Sprite _circle;
        private static CraftUI _active;
        private static int _closedFrame = -1;

        public static bool BlocksPause => _active != null || _closedFrame == Time.frameCount;

        /// <summary>
        /// Создаёт панель и круглую иконку выбора цвета.
        /// </summary>
        private void Awake()
        {
            CreateCircle();
            BuildPanel();
            _canvas.SetActive(false);
        }

        /// <summary>
        /// Открывает рецепт и временно освобождает курсор для работы с панелью.
        /// </summary>
        public void Open(ItemInventory inventory)
        {
            if (_open || _active != null || inventory == null || colors == null || colors.Length == 0) return;
            _inventory = inventory;
            _inventory.ItemAmountChanged += OnInventoryChanged;
            _open = true;
            _active = this;
            _previousScale = Time.timeScale;
            _previousLock = Cursor.lockState;
            _previousVisible = Cursor.visible;
            _controlsEnabled = new bool[gameplayControls != null ? gameplayControls.Length : 0];
            for (int i = 0; i < _controlsEnabled.Length; i++)
            {
                Behaviour control = gameplayControls[i];
                if (control == null || control == this) continue;
                _controlsEnabled[i] = control.enabled;
                control.enabled = false;
            }
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _canvas.SetActive(true);
            SelectColor(_selected);
        }

        /// <summary>
        /// Закрывает панель и восстанавливает управление игроком.
        /// </summary>
        public void Close()
        {
            if (!_open) return;
            _open = false;
            _active = null;
            if (_inventory != null) _inventory.ItemAmountChanged -= OnInventoryChanged;
            _closedFrame = Time.frameCount;
            _confirmation.SetActive(false);
            _canvas.SetActive(false);
            Time.timeScale = _previousScale;
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousVisible;
            for (int i = 0; i < _controlsEnabled.Length; i++)
            {
                if (gameplayControls[i] != null && gameplayControls[i] != this)
                    gameplayControls[i].enabled = _controlsEnabled[i];
            }
            _inventory = null;
        }

        /// <summary>
        /// Закрывает панель по Escape.
        /// </summary>
        private void Update()
        {
            if (!_open) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_confirmation.activeSelf)
                {
                    _confirmation.SetActive(false);
                    return;
                }
                Close();
                return;
            }
        }

        /// <summary>
        /// Обновляет доступность вязания после изменения инвентаря.
        /// </summary>
        private void OnInventoryChanged(ItemDefinition item, Color32 color, int amount, int maxStack)
        {
            RefreshAvailability();
        }

        /// <summary>
        /// Возвращает управление при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            Close();
        }

        /// <summary>
        /// Освобождает созданную для кнопок текстуру.
        /// </summary>
        private void OnDestroy()
        {
            if (_circle != null) Destroy(_circle);
            if (_circleTexture != null) Destroy(_circleTexture);
        }

        /// <summary>
        /// Выбирает цвет шерсти и окрашивает изображение эскиза.
        /// </summary>
        private void SelectColor(int index)
        {
            if (colors == null || index < 0 || index >= colors.Length) return;
            _selected = index;
            _preview.color = colors[index];
            for (int i = 0; i < _borders.Length; i++)
                _borders[i].color = i == index ? new Color(0.48f, 0.25f, 0.12f) : Color.clear;
            RefreshAvailability();
        }

        /// <summary>
        /// Проверяет рецепт и показывает, сколько шерсти есть для выбранного цвета.
        /// </summary>
        private void RefreshAvailability()
        {
            if (_inventory == null || colors == null || colors.Length == 0) return;
            Color32 color = colors[_selected];
            int amount = woolItem != null ? _inventory.GetAmount(woolItem, color) : 0;
            bool configured = woolItem != null && woolItem.UsesColorVariant &&
                socksItem != null && socksItem.UsesColorVariant && socksItem != woolItem;
            bool hasSketch = sketchItem == null || _inventory.HasItem(sketchItem);
            bool room = socksItem != null && _inventory.GetAmount(socksItem, color) < socksItem.MaxStack;
            _craft.interactable = configured && hasSketch;
            _status.text = !configured ? "Назначьте шерсть и цветные носки" :
                !hasSketch ? "Нужен эскиз носков" :
                !room ? "Стек носков заполнен" : $"Шерсть: {amount} / {woolCost}";
            if (_confirmation != null && _confirmation.activeSelf)
            {
                _confirmIcon.color = colors[_selected];
                _confirmAmount.text = $"{amount}/{woolCost}";
                _confirmUse.interactable = configured && hasSketch && room && amount >= woolCost;
            }
        }

        /// <summary>
        /// Открывает проверку выбранной шерсти перед вязанием.
        /// </summary>
        private void Craft()
        {
            RefreshAvailability();
            if (!_open || !_craft.interactable || _inventory == null) return;
            _confirmation.SetActive(true);
            RefreshAvailability();
        }

        /// <summary>
        /// Расходует шерсть и выдаёт носки после подтверждения игрока.
        /// </summary>
        private void ConfirmCraft()
        {
            RefreshAvailability();
            if (!_open || !_confirmation.activeSelf || !_confirmUse.interactable || _inventory == null) return;
            Color32 color = colors[_selected];
            if (!_inventory.TryConsumeItem(woolItem, woolCost, color)) return;
            if (!_inventory.TryAddItem(socksItem, 1, out int added, color, notifyAsPickup: true) || added != 1)
            {
                _inventory.TryAddItem(woolItem, woolCost, out _, color);
                return;
            }
            Close();
        }

        /// <summary>
        /// Создаёт круглый спрайт для кнопок выбора.
        /// </summary>
        private void CreateCircle()
        {
            const int size = 64;
            _circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                _circleTexture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(32f - distance)));
            }
            _circleTexture.Apply();
            _circle = Sprite.Create(_circleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>
        /// Собирает экран с палитрой, эскизом и кнопкой вязания.
        /// </summary>
        private void BuildPanel()
        {
            _canvas = new GameObject("Craft Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas.transform.SetParent(transform, false);
            Canvas canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            CanvasScaler scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            RectTransform root = Box(_canvas.transform, "Panel", panelSize, panelPosition,
                new Color(0.94f, 0.84f, 0.72f));
            root.localScale = Vector3.one * uiScale;
            if (panelBackground != null)
            {
                root.GetComponent<Image>().sprite = panelBackground;
                root.GetComponent<Image>().color = Color.white;
                root.GetComponent<Image>().type = Image.Type.Sliced;
            }
            Color sectionColor = new Color(0.98f, 0.90f, 0.81f);
            Color headingColor = new Color(0.78f, 0.58f, 0.42f);
            RectTransform colorsSection = Box(root, "Color section", new Vector2(400, 420),
                new Vector2(-210, 10), sectionColor);
            RectTransform sketchSection = Box(root, "Sketch section", new Vector2(400, 420),
                new Vector2(210, 10), sectionColor);
            RectTransform colorHeader = Box(colorsSection, "Color header", new Vector2(330, 50),
                new Vector2(0, 170), headingColor);
            RectTransform sketchHeader = Box(sketchSection, "Sketch header", new Vector2(330, 50),
                new Vector2(0, 170), headingColor);
            Label(colorHeader, "Цвет", new Vector2(330, 50), Vector2.zero, 30);
            Label(sketchHeader, "Эскиз", new Vector2(330, 50), Vector2.zero, 30);
            int count = colors != null ? colors.Length : 0;
            _swatches = new Image[count];
            _borders = new Image[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                Vector2 position = new Vector2(-330 + (i % 4) * 78, 70 - (i / 4) * 78);
                RectTransform border = Box(root, "Color border", new Vector2(68, 68), position, Color.clear);
                _borders[i] = border.GetComponent<Image>();
                _borders[i].sprite = _circle;
                Button button = border.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => SelectColor(index));
                RectTransform swatch = Box(border, "Color", new Vector2(56, 56), Vector2.zero, colors[i]);
                _swatches[i] = swatch.GetComponent<Image>();
                _swatches[i].sprite = _circle;
                _swatches[i].raycastTarget = false;
            }
            RectTransform preview = Box(root, "Sketch", new Vector2(210, 180), new Vector2(210, 35), Color.white);
            _preview = preview.GetComponent<Image>();
            _preview.sprite = sketchImage != null ? sketchImage : sketchItem != null ? sketchItem.Icon : null;
            _preview.preserveAspect = true;
            if (_preview.sprite == null) Label(preview, "Эскиз носков", new Vector2(200, 60), Vector2.zero, 22);
            _status = Label(root, "", new Vector2(390, 55), new Vector2(-200, -135), 20);
            _craft = MakeButton(root, "Связать", new Vector2(230, 60), new Vector2(40, -210));
            _craft.onClick.AddListener(Craft);
            Button close = MakeButton(root, "Закрыть", new Vector2(135, 42), new Vector2(365, 225));
            close.onClick.AddListener(Close);
            BuildConfirmation();
        }

        /// <summary>
        /// Создаёт окно подтверждения поверх панели крафта.
        /// </summary>
        private void BuildConfirmation()
        {
            RectTransform overlay = Box(_canvas.transform, "Craft confirmation", Vector2.zero,
                Vector2.zero, new Color(0, 0, 0, 0.3f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            _confirmation = overlay.gameObject;
            RectTransform dialog = Box(overlay, "Confirmation panel", confirmationSize,
                Vector2.zero, new Color(0.94f, 0.84f, 0.72f));
            if (panelBackground != null)
            {
                Image background = dialog.GetComponent<Image>();
                background.sprite = panelBackground;
                background.color = Color.white;
                background.type = Image.Type.Sliced;
            }
            RectTransform icon = Box(dialog, "Wool", new Vector2(96, 96), new Vector2(0, 65), Color.white);
            _confirmIcon = icon.GetComponent<Image>();
            _confirmIcon.sprite = confirmationIcon != null ? confirmationIcon :
                woolItem != null && woolItem.Icon != null ? woolItem.Icon : _circle;
            _confirmIcon.preserveAspect = true;
            _confirmAmount = Label(dialog, "", new Vector2(220, 48), new Vector2(0, -10), 34);
            _confirmUse = MakeButton(dialog, "Использовать", new Vector2(240, 48), new Vector2(0, -65));
            _confirmUse.onClick.AddListener(ConfirmCraft);
            Button cancel = MakeButton(dialog, "Отмена", new Vector2(125, 34), new Vector2(0, -112));
            cancel.onClick.AddListener(CancelConfirmation);
            _confirmation.SetActive(false);
        }

        /// <summary>
        /// Возвращает к выбору цвета без расходования шерсти.
        /// </summary>
        private void CancelConfirmation()
        {
            _confirmation.SetActive(false);
        }

        /// <summary>
        /// Создаёт прямоугольную область интерфейса.
        /// </summary>
        private static RectTransform Box(Transform parent, string title, Vector2 size, Vector2 position, Color color)
        {
            GameObject obj = new GameObject(title, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            obj.GetComponent<Image>().color = color;
            return rect;
        }

        /// <summary>
        /// Добавляет подпись TextMeshPro в указанную область.
        /// </summary>
        private TMP_Text Label(Transform parent, string text, Vector2 size, Vector2 position, float fontSize)
        {
            GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            TMP_Text label = obj.GetComponent<TMP_Text>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.3f, 0.18f, 0.1f);
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// Создаёт кнопку действия с настраиваемым фоном.
        /// </summary>
        private Button MakeButton(Transform parent, string text, Vector2 size, Vector2 position)
        {
            RectTransform rect = Box(parent, text, size, position, new Color(0.8f, 0.6f, 0.42f));
            if (buttonBackground != null) rect.GetComponent<Image>().sprite = buttonBackground;
            Label(rect, text, size, Vector2.zero, 23);
            return rect.gameObject.AddComponent<Button>();
        }
    }
}
