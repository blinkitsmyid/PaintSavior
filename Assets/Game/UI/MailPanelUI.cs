using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game.Items;

namespace Game.UI
{
    /// <summary>
    /// Показывает письма, эскизы и ответы на заказы через инвентарь игрока.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MailPanelUI : MonoBehaviour
    {
        [SerializeField] private ItemInventory inventory;
        [SerializeField] private Behaviour[] gameplayControls;
        [SerializeField] private TMP_FontAsset font;

        [Header("Appearance")]
        [Tooltip("Фон всей панели почты. Для рамок можно использовать Sprite с настроенными границами.")]
        [SerializeField] private Sprite panelBackground;
        [Tooltip("Фон кнопок писем, получения эскиза и закрытия панели.")]
        [SerializeField] private Sprite buttonBackground;
        [Tooltip("Фон за портретом отправителя письма.")]
        [SerializeField] private Sprite portraitBackground;

        [Header("Panel Layout")]
        [SerializeField] private Vector2 panelSize = new Vector2(960, 600);
        [SerializeField] private Vector2 panelPosition = Vector2.zero;
        [SerializeField] private Vector2 listSize = new Vector2(300, 490);
        [SerializeField] private Vector2 listPosition = new Vector2(-310, 0);
        [SerializeField] private Vector2 letterButtonSize = new Vector2(270, 65);
        [SerializeField, Min(0f)] private float listSpacing = 8f;

        [Header("Letter Layout")]
        [SerializeField] private Vector2 portraitPosition = new Vector2(0, 215);
        [SerializeField] private Vector2 portraitFrameSize = new Vector2(90, 90);
        [SerializeField] private Vector2 portraitSize = new Vector2(70, 70);
        [SerializeField] private Vector2 portraitOffset = Vector2.zero;
        [SerializeField] private Vector2 senderPosition = new Vector2(235, 215);
        [SerializeField] private Vector2 senderSize = new Vector2(350, 60);
        [SerializeField] private Vector2 messagePosition = new Vector2(175, 20);
        [SerializeField] private Vector2 messageSize = new Vector2(500, 300);
        [SerializeField, Min(1f)] private float senderFontSize = 30f;
        [SerializeField, Min(1f)] private float messageFontSize = 24f;
        [SerializeField] private Vector2 sketchPreviewSize = new Vector2(140, 140);
        [SerializeField, Min(0f)] private float sketchTextGap = 12f;

        [Header("Buttons Layout")]
        [SerializeField] private Vector2 claimPosition = new Vector2(65, -225);
        [SerializeField] private Vector2 claimSize = new Vector2(270, 65);
        [SerializeField] private Vector2 closePosition = new Vector2(380, 260);
        [SerializeField] private Vector2 closeSize = new Vector2(150, 40);
        [SerializeField, Min(1f)] private float buttonFontSize = 20f;
        [SerializeField] private Vector2 replyPosition = new Vector2(350, -225);
        [SerializeField] private Vector2 replySize = new Vector2(180, 65);
        [SerializeField] private Vector2 attachmentPosition = new Vector2(175, -160);
        [SerializeField] private Vector2 attachmentSize = new Vector2(500, 45);

        private GameObject _panel;
        private Transform _list;
        private TMP_Text _sender;
        private TMP_Text _message;
        private TMP_Text _messageBelow;
        private RectTransform _messageContent;
        private ScrollRect _messageScroll;
        private Image _portrait;
        private Image _sketchIcon;
        private Button _claim;
        private Button _reply;
        private GameObject _messageViewport;
        private TMP_InputField _replyInput;
        private TMP_Text _attachment;
        private Image _productIcon;
        private Mailbox _mailbox;
        private Mailbox.Entry _selected;
        private enum View { Letter, Compose, Sent }
        private View _view;
        private CursorLockMode _previousLock;
        private bool _previousVisible;
        private float _previousScale;
        private bool[] _enabledControls;
        private static int _closedFrame = -1;

        public static bool BlocksPause => _openPanel != null || _closedFrame == Time.frameCount;
        private static MailPanelUI _openPanel;

        /// <summary>
        /// Подготавливает панель и находит инвентарь на игроке.
        /// </summary>
        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<ItemInventory>();
            BuildPanel();
            _panel.SetActive(false);
        }

        /// <summary>
        /// Открывает список писем выбранного ящика и освобождает курсор.
        /// </summary>
        public void Open(Mailbox mailbox)
        {
            if (mailbox == null || _mailbox != null) return;
            _mailbox = mailbox;
            _openPanel = this;
            _mailbox.MailChanged += RefreshList;
            if (inventory != null) inventory.ItemAmountChanged += OnInventoryChanged;
            _previousLock = Cursor.lockState;
            _previousVisible = Cursor.visible;
            _previousScale = Time.timeScale;
            _enabledControls = new bool[gameplayControls != null ? gameplayControls.Length : 0];
            for (int i = 0; i < _enabledControls.Length; i++)
            {
                if (gameplayControls[i] == null || gameplayControls[i] == this) continue;
                _enabledControls[i] = gameplayControls[i].enabled;
                gameplayControls[i].enabled = false;
            }
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _panel.SetActive(true);
            RefreshList();
        }

        /// <summary>
        /// Закрывает почту и возвращает прежние настройки управления.
        /// </summary>
        public void Close()
        {
            if (_mailbox == null) return;
            _mailbox.MailChanged -= RefreshList;
            if (inventory != null) inventory.ItemAmountChanged -= OnInventoryChanged;
            _mailbox = null;
            _openPanel = null;
            _closedFrame = Time.frameCount;
            _selected = null;
            _panel.SetActive(false);
            Time.timeScale = _previousScale;
            Cursor.lockState = _previousLock;
            Cursor.visible = _previousVisible;
            for (int i = 0; i < _enabledControls.Length; i++)
            {
                if (gameplayControls[i] != null && gameplayControls[i] != this)
                    gameplayControls[i].enabled = _enabledControls[i];
            }
        }

        /// <summary>
        /// Закрывает панель по Escape во время паузы.
        /// </summary>
        private void Update()
        {
            if (_mailbox != null && UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        /// <summary>
        /// Возвращает управление при отключении интерфейса.
        /// </summary>
        private void OnDisable()
        {
            Close();
        }

        /// <summary>
        /// Создаёт карточки писем в прокручиваемом списке.
        /// </summary>
        private void RefreshList()
        {
            if (_mailbox == null) return;
            foreach (Transform child in _list) Destroy(child.gameObject);
            Mailbox.Entry previous = _selected;
            _selected = null;
            _sender.text = "";
            SetMessage("", null);
            _portrait.enabled = false;
            _claim.interactable = false;
            foreach (Mailbox.Entry entry in _mailbox.Letters)
            {
                MailLetter letter = entry.Letter;
                if (letter == null) continue;
                Button button = MakeButton(_list, letter.SenderName + "\n" + Preview(letter.Message), letterButtonSize);
                button.onClick.AddListener(() => Select(entry));
            }
            if (_mailbox.HasMail)
                Select(previous != null ? previous : _mailbox.Letters[0]);
            else
            {
                SetView(View.Letter);
                _sender.text = "Почтовый ящик";
                SetMessage("Писем пока нет.", null);
            }
        }

        /// <summary>
        /// Сокращает начало сообщения для карточки списка.
        /// </summary>
        private static string Preview(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            return message.Length <= 45 ? message : message.Substring(0, 45) + "…";
        }

        /// <summary>
        /// Показывает полное письмо и изображение доступного эскиза.
        /// </summary>
        private void Select(Mailbox.Entry entry)
        {
            MailLetter letter = entry != null ? entry.Letter : null;
            if (letter == null) return;
            _selected = entry;
            SetView(View.Letter);
            _claim.GetComponent<RectTransform>().anchoredPosition = claimPosition;
            _sender.text = letter.SenderName;
            SetMessage(letter.Message, letter.SketchItem != null ? letter.SketchItem.Icon : null);
            _portrait.sprite = letter.SenderPortrait;
            _portrait.enabled = letter.SenderPortrait != null;
            _claim.interactable = letter.SketchItem != null && !entry.SketchClaimed;
            SetButtonText(_claim, entry.SketchClaimed ? "Эскиз получен" : "Забрать эскиз");
            _reply.interactable = true;
            SetButtonText(_reply, entry.ReplySent ? "Ответ" : "Ответить");
            UpdateReplyVisibility();
        }

        /// <summary>
        /// Выдаёт эскиз один раз и сохраняет исходное письмо в почте.
        /// </summary>
        private void Claim()
        {
            if (_view == View.Compose)
            {
                Select(_selected);
                return;
            }
            if (_mailbox == null || _selected == null || inventory == null ||
                _selected.SketchClaimed || _selected.Letter.SketchItem == null) return;
            if (!inventory.TryAddItem(_selected.Letter.SketchItem, 1, out int added,
                    notifyAsPickup: true) || added <= 0) return;
            _mailbox.MarkSketchClaimed(_selected);
            Close();
        }

        /// <summary>
        /// Переключает просмотр письма, подготовку ответа и просмотр отправленного ответа.
        /// </summary>
        private void Reply()
        {
            if (_selected == null || _mailbox == null) return;
            if (_view == View.Compose)
            {
                Mailbox.Entry entry = _selected;
                string message = _replyInput.text;
                if (_mailbox.TrySendReply(entry, inventory, message))
                {
                    Select(entry);
                    ShowSent();
                }
                return;
            }
            if (_view == View.Sent)
            {
                Select(_selected);
                return;
            }
            if (_selected.ReplySent)
            {
                ShowSent();
                return;
            }
            SetView(View.Compose);
            _sender.text = "Ответ для " + _selected.Letter.SenderName;
            _portrait.enabled = false;
            _claim.GetComponent<RectTransform>().anchoredPosition = new Vector2(30, -225);
            _claim.interactable = true;
            _replyInput.text = _selected.Letter.ReplyMessage ?? "";
            SetButtonText(_claim, "Назад");
            SetButtonText(_reply, "Отправить");
            UpdateSendAvailability();
        }

        /// <summary>
        /// Показывает сохранённый ответ и предмет, переданный с заказом.
        /// </summary>
        private void ShowSent()
        {
            SetView(View.Sent);
            _sender.text = "Ваш ответ для " + _selected.Letter.SenderName;
            _portrait.enabled = false;
            SetMessage(_selected.SentMessage, null);
            SetButtonText(_reply, "К письму");
        }

        /// <summary>
        /// Меняет видимые элементы почты и показывает данные предмета заказа.
        /// </summary>
        private void SetView(View view)
        {
            _view = view;
            _messageViewport.SetActive(view != View.Compose);
            _replyInput.gameObject.SetActive(view == View.Compose);
            _claim.gameObject.SetActive(_selected != null && view != View.Sent);
            _reply.gameObject.SetActive(_selected != null);
            bool showProduct = _selected != null && view != View.Letter;
            ItemDefinition product = showProduct ? _selected.Letter.CompletedProduct : null;
            _attachment.gameObject.SetActive(showProduct);
            _productIcon.gameObject.SetActive(showProduct && product != null && product.Icon != null);
            if (showProduct)
            {
                _attachment.text = product != null
                    ? $"Заказ: {product.DisplayName} ×{_selected.Letter.RequiredAmount}"
                    : "Предмет заказа не назначен";
                _productIcon.sprite = product != null ? product.Icon : null;
            }
            _sketchIcon.gameObject.SetActive(view == View.Letter && _sketchIcon.sprite != null);
        }

        /// <summary>
        /// Размещает текст письма рядом с эскизом и продолжает его под изображением.
        /// </summary>
        private void SetMessage(string text, Sprite sketch)
        {
            text = text ?? string.Empty;
            float width = Mathf.Max(1f, messageSize.x - 10f);
            bool hasSketch = sketch != null && sketchPreviewSize.x > 0f && sketchPreviewSize.y > 0f;
            float sketchWidth = hasSketch ? Mathf.Min(sketchPreviewSize.x, width * 0.45f) : 0f;
            float gap = Mathf.Max(0f, sketchTextGap);
            float belowTop = hasSketch ? sketchPreviewSize.y + gap : 0f;

            _sketchIcon.sprite = sketch;
            _sketchIcon.gameObject.SetActive(hasSketch && _view == View.Letter);
            RectTransform sketchRect = _sketchIcon.rectTransform;
            sketchRect.sizeDelta = new Vector2(sketchWidth, sketchPreviewSize.y);
            _message.gameObject.SetActive(hasSketch);

            if (hasSketch)
            {
                float sideWidth = Mathf.Max(1f, width - sketchWidth - gap);
                RectTransform sideRect = _message.rectTransform;
                sideRect.sizeDelta = new Vector2(sideWidth, sketchPreviewSize.y);
                sideRect.anchoredPosition = new Vector2(sketchWidth + gap, 0f);
                int split = FindSideTextEnd(text, sideWidth, sketchPreviewSize.y);
                _message.text = text.Substring(0, split).TrimEnd(' ', '\t');
                _messageBelow.text = text.Substring(split).TrimStart(' ', '\t');
            }
            else
            {
                _message.text = string.Empty;
                _messageBelow.text = text;
            }

            RectTransform belowRect = _messageBelow.rectTransform;
            float belowHeight = _messageBelow.GetPreferredValues(_messageBelow.text, width, 10000f).y;
            belowRect.sizeDelta = new Vector2(width, belowHeight);
            belowRect.anchoredPosition = new Vector2(0f, -belowTop);
            _messageContent.sizeDelta = new Vector2(-10f,
                Mathf.Max(messageSize.y, belowTop + belowHeight));
            _messageScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>
        /// Находит последнюю часть текста, которая помещается по высоте рядом с эскизом.
        /// </summary>
        private int FindSideTextEnd(string text, float width, float height)
        {
            int low = 0;
            int high = text.Length;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                float preferredHeight = _message.GetPreferredValues(text.Substring(0, middle), width, 10000f).y;
                if (preferredHeight <= height) low = middle;
                else high = middle - 1;
            }

            if (low == text.Length) return low;
            for (int i = low; i > 0; i--)
            {
                if (char.IsWhiteSpace(text[i - 1])) return i;
            }
            return low;
        }

        /// <summary>
        /// Разрешает отправку при наличии текста и нужного количества готовых предметов.
        /// </summary>
        private void UpdateSendAvailability()
        {
            if (_view != View.Compose || _selected == null) return;
            _reply.interactable = Mailbox.CanFulfill(_selected.Letter, inventory, out _) &&
                !string.IsNullOrWhiteSpace(_replyInput.text);
        }

        /// <summary>
        /// Показывает действие ответа только для выполненного заказа или сохранённого ответа.
        /// </summary>
        private void UpdateReplyVisibility()
        {
            if (_view != View.Letter) return;
            MailLetter letter = _selected != null ? _selected.Letter : null;
            bool ready = Mailbox.CanFulfill(letter, inventory, out _);
            _reply.gameObject.SetActive(_selected != null && (_selected.ReplySent || ready));
        }

        /// <summary>
        /// Обновляет доступность ответа при изменении количества предметов игрока.
        /// </summary>
        private void OnInventoryChanged(ItemDefinition item, Color32 color, int amount, int maxStack)
        {
            UpdateReplyVisibility();
            UpdateSendAvailability();
        }

        /// <summary>
        /// Обновляет подпись кнопки при смене действия.
        /// </summary>
        private static void SetButtonText(Button button, string text)
        {
            button.GetComponentInChildren<TMP_Text>(true).text = text;
        }

        /// <summary>
        /// Создаёт экран почты с прокруткой, областью письма и кнопками.
        /// </summary>
        private void BuildPanel()
        {
            _panel = new GameObject("Mail Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            _panel.transform.SetParent(transform, false);
            Canvas canvas = _panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            _panel.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _panel.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            RectTransform root = Box(_panel.transform, "Letter panel", panelSize,
                panelPosition, new Color(0.94f, 0.84f, 0.72f));
            ApplyBackground(root.GetComponent<Image>(), panelBackground);
            RectTransform viewport = Box(root, "Scroll", listSize,
                listPosition, new Color(0.78f, 0.65f, 0.52f));
            viewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            RectTransform content = Box(viewport, "Letters", new Vector2(290, 0),
                Vector2.zero, Color.clear);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = listSpacing;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.horizontal = false;
            _list = content;
            RectTransform portraitFrame = Box(root, "Portrait background", portraitFrameSize,
                portraitPosition, new Color(0.78f, 0.65f, 0.52f));
            ApplyBackground(portraitFrame.GetComponent<Image>(), portraitBackground);
            _portrait = Box(portraitFrame, "Portrait", portraitSize, portraitOffset, Color.white)
                .GetComponent<Image>();
            _portrait.preserveAspect = true;
            _sender = Label(root, senderSize, senderPosition, senderFontSize);
            RectTransform messageViewport = Box(root, "Message scroll", messageSize,
                messagePosition, Color.clear);
            _messageViewport = messageViewport.gameObject;
            messageViewport.gameObject.AddComponent<RectMask2D>();
            _messageScroll = messageViewport.gameObject.AddComponent<ScrollRect>();
            _messageScroll.viewport = messageViewport;
            _messageScroll.horizontal = false;
            _messageContent = Box(messageViewport, "Message content", new Vector2(messageSize.x - 10, messageSize.y),
                Vector2.zero, Color.clear);
            _messageContent.anchorMin = new Vector2(0f, 1f);
            _messageContent.anchorMax = new Vector2(1f, 1f);
            _messageContent.pivot = new Vector2(0.5f, 1f);
            _messageContent.sizeDelta = new Vector2(-10f, messageSize.y);
            _messageContent.anchoredPosition = Vector2.zero;
            _messageScroll.content = _messageContent;
            _sketchIcon = Box(_messageContent, "Sketch", sketchPreviewSize, Vector2.zero,
                Color.white).GetComponent<Image>();
            _sketchIcon.rectTransform.anchorMin = _sketchIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            _sketchIcon.rectTransform.pivot = new Vector2(0f, 1f);
            _sketchIcon.preserveAspect = true;
            _sketchIcon.raycastTarget = false;
            _message = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            _messageBelow = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            foreach (TMP_Text messagePart in new[] { _message, _messageBelow })
            {
                messagePart.rectTransform.anchorMin = messagePart.rectTransform.anchorMax = new Vector2(0f, 1f);
                messagePart.rectTransform.pivot = new Vector2(0f, 1f);
                messagePart.alignment = TextAlignmentOptions.TopLeft;
                messagePart.textWrappingMode = TextWrappingModes.Normal;
            }
            RectTransform inputRect = Box(root, "Reply input", messageSize,
                messagePosition, new Color(0.94f, 0.88f, 0.79f));
            inputRect.gameObject.AddComponent<RectMask2D>();
            _replyInput = inputRect.gameObject.AddComponent<TMP_InputField>();
            _replyInput.textViewport = inputRect;
            TMP_Text inputText = Label(inputRect, messageSize, Vector2.zero, messageFontSize);
            inputText.alignment = TextAlignmentOptions.TopLeft;
            inputText.textWrappingMode = TextWrappingModes.Normal;
            _replyInput.textComponent = inputText;
            _replyInput.lineType = TMP_InputField.LineType.MultiLineNewline;
            _replyInput.onValueChanged.AddListener(OnReplyTextChanged);
            _attachment = Label(root, attachmentSize, attachmentPosition, messageFontSize);
            _attachment.alignment = TextAlignmentOptions.Center;
            _productIcon = Box(_attachment.rectTransform, "Order product", new Vector2(38, 38),
                new Vector2(-225, 0), Color.white).GetComponent<Image>();
            _productIcon.preserveAspect = true;
            _productIcon.raycastTarget = false;
            _claim = MakeButton(root, "Забрать эскиз", claimSize);
            RectTransform claimRect = _claim.GetComponent<RectTransform>();
            claimRect.anchorMin = claimRect.anchorMax = new Vector2(0.5f, 0.5f);
            claimRect.anchoredPosition = claimPosition;
            _claim.onClick.AddListener(Claim);
            _reply = MakeButton(root, "Ответить", replySize);
            RectTransform replyRect = _reply.GetComponent<RectTransform>();
            replyRect.anchorMin = replyRect.anchorMax = new Vector2(0.5f, 0.5f);
            replyRect.anchoredPosition = replyPosition;
            _reply.onClick.AddListener(Reply);
            Button close = MakeButton(root, "Закрыть", closeSize);
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0.5f);
            closeRect.anchoredPosition = closePosition;
            close.onClick.AddListener(Close);
            SetView(View.Letter);
        }

        /// <summary>
        /// Обновляет доступность отправки при редактировании текста ответа.
        /// </summary>
        private void OnReplyTextChanged(string value)
        {
            UpdateSendAvailability();
        }

        /// <summary>
        /// Создаёт прямоугольную область интерфейса с заданным фоном.
        /// </summary>
        private static RectTransform Box(Transform parent, string name, Vector2 size,
            Vector2 position, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            obj.GetComponent<Image>().color = color;
            return rect;
        }

        /// <summary>
        /// Создаёт текстовую область TextMeshPro.
        /// </summary>
        private TMP_Text Label(Transform parent, Vector2 size, Vector2 position, float fontSize)
        {
            GameObject obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            TMP_Text label = obj.GetComponent<TMP_Text>();
            if (font != null) label.font = font;
            label.fontSize = fontSize;
            label.color = new Color(0.22f, 0.14f, 0.09f);
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// Создаёт кнопку письма или действия с текстовой подписью.
        /// </summary>
        private Button MakeButton(Transform parent, string text, Vector2 size)
        {
            RectTransform rect = Box(parent, "Button", size,
                Vector2.zero, new Color(0.73f, 0.55f, 0.39f));
            ApplyBackground(rect.GetComponent<Image>(), buttonBackground);
            Button button = rect.gameObject.AddComponent<Button>();
            TMP_Text label = Label(rect, size, Vector2.zero, buttonFontSize);
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return button;
        }

        /// <summary>
        /// Назначает спрайт фону и сохраняет границы рамки при изменении размера.
        /// </summary>
        private static void ApplyBackground(Image image, Sprite sprite)
        {
            if (sprite == null) return;
            image.sprite = sprite;
            image.color = Color.white;
            image.type = sprite.border.sqrMagnitude > 0f
                ? Image.Type.Sliced
                : Image.Type.Simple;
        }
    }
}
