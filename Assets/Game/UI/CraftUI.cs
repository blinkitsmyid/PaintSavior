using System;
using Game.Items;
using Game.Player;
using Game.Paint;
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
        [Tooltip("Эскиз должен находиться в инвентаре для просмотра рецепта и вязания. Он остаётся у игрока.")]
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
        [SerializeField] private GameUITheme theme;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite panelBackground;
        [SerializeField] private Sprite buttonBackground;
        [SerializeField] private Vector2 panelSize = new Vector2(900, 520);
        [SerializeField] private Vector2 panelPosition;
        [SerializeField, Min(0.5f)] private float uiScale = 1f;
        [SerializeField] private Vector2 sectionSize = new Vector2(380, 305);
        [SerializeField] private Vector2 sketchPosition = new Vector2(-205, 0);
        [SerializeField] private Vector2 palettePosition = new Vector2(205, 0);
        [SerializeField] private Vector2 sketchSize = new Vector2(290, 225);
        [SerializeField, Min(30f)] private float swatchSize = 76f;
        [SerializeField] private Vector2 paletteSpacing = new Vector2(108, 100);
        [SerializeField] private Vector2 craftButtonPosition = new Vector2(0, -225);
        [SerializeField, Min(12f)] private float bodyFontSize = 24f;
        [SerializeField, Min(12f)] private float titleFontSize = 30f;
        [Header("Confirmation")]
        [Tooltip("Белая иконка ресурса с прозрачным фоном. Окрашивается в выбранный цвет.")]
        [SerializeField] private Sprite confirmationIcon;
        [SerializeField] private Vector2 confirmationSize = new Vector2(310, 285);
        [SerializeField] private Vector2 confirmationPosition;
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

        public event Action<SpinningStation> Opened;
        public event Action<ItemDefinition, Color32> ProductCrafted;

        /// <summary>
        /// Создаёт панель и круглую иконку выбора цвета.
        /// </summary>
        private void Awake()
        {
            GameUIEditorLayout editorLayout = FindFirstObjectByType<GameUIEditorLayout>();
            if (editorLayout != null && editorLayout.Crafting != null)
            {
                panelSize = editorLayout.Crafting.sizeDelta;
                panelPosition = editorLayout.Crafting.anchoredPosition;
            }
            if (theme != null)
            {
                font = theme.BodyFont;
                panelBackground = theme.crafting;
                buttonBackground = theme.button;
                sketchImage = theme.sketch;
                if (theme.woolPaletteColors != null && theme.woolPaletteColors.Length > 0)
                {
                    colors = theme.woolPaletteColors;
                }
            }
            if (gameplayControls == null || gameplayControls.Length == 0)
            {
                PlayerController player = GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    gameplayControls = new Behaviour[]
                    {
                        player, player.GetComponent<PlayerEquipment>(),
                        player.GetComponent<PlayerBerryInteractor>(),
                        player.GetComponent<PlayerSheepInteractor>(),
                        player.GetComponent<PaintShooter>()
                    };
                }
            }

            CreateCircle();
            BuildPanel();
            _canvas.SetActive(false);
        }

        /// <summary>
        /// Открывает рецепт и временно освобождает курсор для работы с панелью.
        /// </summary>
        public void Open(ItemInventory inventory, SpinningStation station = null)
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
            for (int i = 0; i < colors.Length; i++)
            {
                if (woolItem != null && _inventory.HasItem(woolItem, woolCost, colors[i]))
                {
                    _selected = i;
                    break;
                }
            }
            SelectColor(_selected);
            Opened?.Invoke(station);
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
        /// Выбирает цвет шерсти и показывает соответствующий цветной эскиз носков.
        /// </summary>
        private void SelectColor(int index)
        {
            if (colors == null || index < 0 || index >= colors.Length) return;
            _selected = index;
            bool hasColorSketch = theme != null && theme.sockSketches != null &&
                index < theme.sockSketches.Length && theme.sockSketches[index] != null;
            Sprite fallbackSketch = sketchImage != null
                ? sketchImage
                : sketchItem != null ? sketchItem.Icon : null;
            _preview.sprite = hasColorSketch ? theme.sockSketches[index] : fallbackSketch;
            _preview.color = hasColorSketch || theme != null ? Color.white : colors[index];
            for (int i = 0; i < _borders.Length; i++)
                _borders[i].color = i == index ? new Color(0.48f, 0.25f, 0.12f) : Color.clear;
            RefreshAvailability();
        }

        /// <summary>
        /// Проверяет рецепт, скрывает эскиз до получения письма и показывает остаток выбранной шерсти.
        /// </summary>
        private void RefreshAvailability()
        {
            if (_inventory == null || colors == null || colors.Length == 0) return;
            Color32 color = colors[_selected];
            int amount = woolItem != null ? _inventory.GetAmount(woolItem, color) : 0;
            bool configured = woolItem != null && woolItem.UsesColorVariant &&
                socksItem != null && socksItem.UsesColorVariant && socksItem != woolItem;
            bool hasSketch = sketchItem != null && _inventory.HasItem(sketchItem);
            _preview.gameObject.SetActive(hasSketch);
            bool room = socksItem != null && _inventory.GetAmount(socksItem, color) < socksItem.MaxStack;
            _craft.interactable = configured && hasSketch;
            _status.text = !configured ? "Назначьте шерсть и цветные носки" :
                !hasSketch ? "Нужен эскиз носков" :
                !room ? "Стек носков заполнен" : $"Шерсть: {amount} / {woolCost}";
            if (_confirmation != null && _confirmation.activeSelf)
            {
                bool hasArt = theme != null && theme.woolColors != null && _selected < theme.woolColors.Length;
                _confirmIcon.color = hasArt ? Color.white : colors[_selected];
                if (hasArt) _confirmIcon.sprite = theme.woolColors[_selected];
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
        /// Расходует шерсть, выдаёт носки и возвращает к выбору цвета без закрытия панели.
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
            _confirmation.SetActive(false);
            RefreshAvailability();
            ProductCrafted?.Invoke(socksItem, color);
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
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = Box(_canvas.transform, "Panel", panelSize, panelPosition,
                new Color(0.94f, 0.84f, 0.72f));
            root.localScale = Vector3.one * uiScale;
            if (panelBackground != null)
            {
                root.GetComponent<Image>().sprite = panelBackground;
                root.GetComponent<Image>().color = Color.white;
                root.GetComponent<Image>().type = Image.Type.Simple;
            }
            TMP_Text heading = Label(root, "Вязание", new Vector2(panelSize.x - 150f, 50f),
                new Vector2(0f, panelSize.y * 0.43f), titleFontSize);
            heading.color = Color.white;
            if (theme != null) heading.font = theme.TitleFont;
            RectTransform colorsSection = Box(root, "Color section", sectionSize, palettePosition, Color.white);
            RectTransform sketchSection = Box(root, "Sketch section", sectionSize, sketchPosition, Color.white);
            if (theme != null)
            {
                GameUITheme.Apply(colorsSection.GetComponent<Image>(), theme.craftSlot);
                GameUITheme.Apply(sketchSection.GetComponent<Image>(), theme.craftSlot);
            }
            int count = colors != null ? colors.Length : 0;
            _swatches = new Image[count];
            _borders = new Image[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                Vector2 position = i < 2 ? new Vector2((i - 0.5f) * paletteSpacing.x, paletteSpacing.y) :
                    i < 5 ? new Vector2((i - 3) * paletteSpacing.x, 0f) :
                    new Vector2((i - 5.5f) * paletteSpacing.x, -paletteSpacing.y);
                RectTransform border = Box(colorsSection, "Color border", Vector2.one * (swatchSize + 10f), position, Color.clear);
                _borders[i] = border.GetComponent<Image>();
                _borders[i].sprite = _circle;
                Button button = border.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => SelectColor(index));
                RectTransform backing = Box(border, "Swatch backing", Vector2.one * swatchSize, Vector2.zero,
                    new Color(0.99f, 0.96f, 0.89f));
                backing.GetComponent<Image>().sprite = _circle;
                backing.GetComponent<Image>().raycastTarget = false;
                RectTransform swatch = Box(backing, "Color", Vector2.one * (swatchSize - 18f), Vector2.zero, colors[i]);
                _swatches[i] = swatch.GetComponent<Image>();
                _swatches[i].sprite = _circle;
                if (theme != null && theme.woolColors != null && i < theme.woolColors.Length)
                    GameUITheme.Apply(_swatches[i], theme.woolColors[i]);
                _swatches[i].preserveAspect = true;
                _swatches[i].raycastTarget = false;
            }
            RectTransform preview = Box(sketchSection, "Sketch", sketchSize, Vector2.zero, Color.white);
            _preview = preview.GetComponent<Image>();
            _preview.sprite = sketchImage != null ? sketchImage : sketchItem != null ? sketchItem.Icon : null;
            _preview.preserveAspect = true;
            if (_preview.sprite == null) Label(preview, "Эскиз носков", new Vector2(200, 60), Vector2.zero, 22);
            _preview.gameObject.SetActive(false);
            _status = Label(root, "", new Vector2(panelSize.x - 100f, 38), new Vector2(0, -184), 20);
            _craft = MakeButton(root, "Связать", new Vector2(205, 48), craftButtonPosition);
            _craft.onClick.AddListener(Craft);
            Button close = MakeButton(root, "×", new Vector2(30, 30), new Vector2(-panelSize.x * 0.43f, panelSize.y * 0.43f));
            if (theme != null)
            {
                GameUITheme.Apply(close.image, theme.close);
                close.GetComponentInChildren<TMP_Text>().enabled = false;
            }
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
                confirmationPosition, new Color(0.94f, 0.84f, 0.72f));
            dialog.localScale = Vector3.one * uiScale;
            if (theme != null)
                GameUITheme.Apply(dialog.GetComponent<Image>(), theme.confirmation);
            else if (panelBackground != null)
            {
                Image background = dialog.GetComponent<Image>();
                background.sprite = panelBackground;
                background.color = Color.white;
                background.type = Image.Type.Sliced;
            }
            RectTransform icon = Box(dialog, "Wool", new Vector2(130, 130), new Vector2(0, 50), Color.white);
            _confirmIcon = icon.GetComponent<Image>();
            _confirmIcon.sprite = confirmationIcon != null ? confirmationIcon :
                woolItem != null && woolItem.Icon != null ? woolItem.Icon : _circle;
            _confirmIcon.preserveAspect = true;
            _confirmAmount = Label(dialog, "", new Vector2(220, 36), new Vector2(0, -38), 24);
            _confirmUse = MakeButton(dialog, "Использовать", new Vector2(240, 48), new Vector2(0, -85));
            _confirmUse.onClick.AddListener(ConfirmCraft);
            Button cancel = MakeButton(dialog, "×", new Vector2(28, 28), new Vector2(confirmationSize.x * 0.38f, confirmationSize.y * 0.38f));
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
        /// Перестраивает оформление в Play Mode без расхода предметов и изменения открытого рецепта.
        /// </summary>
        [ContextMenu("Apply Layout (Play Mode)")]
        private void ApplyLayout()
        {
            if (!Application.isPlaying || _canvas == null) return;
            bool confirming = _confirmation.activeSelf;
            _canvas.SetActive(false);
            Destroy(_canvas);
            BuildPanel();
            _canvas.SetActive(_open);
            _confirmation.SetActive(confirming);
            SelectColor(_selected);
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
            label.color = theme != null ? theme.textColor : new Color(0.3f, 0.18f, 0.1f);
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// Создаёт кнопку действия с настраиваемым фоном.
        /// </summary>
        private Button MakeButton(Transform parent, string text, Vector2 size, Vector2 position)
        {
            RectTransform rect = Box(parent, text, size, position, new Color(0.8f, 0.6f, 0.42f));
            GameUITheme.Apply(rect.GetComponent<Image>(), buttonBackground);
            Label(rect, text, size, Vector2.zero, bodyFontSize);
            return rect.gameObject.AddComponent<Button>();
        }
    }
}
