using System;
using System.Collections.Generic;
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
    public sealed partial class MailPanelUI : MonoBehaviour
    {
        [SerializeField] private ItemInventory inventory;
        [SerializeField] private Behaviour[] gameplayControls;
        [SerializeField] private TMP_FontAsset font;

        [Header("Appearance")]
        [SerializeField] private GameUITheme theme;
        [Tooltip("Цвет полноэкранного затемнения за открытой почтой; альфа задаёт его силу.")]
        [SerializeField] private Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        [Tooltip("Готовые носки, для которых в ответе показывается спрайт выбранного цвета.")]
        [SerializeField] private ItemDefinition socksProduct;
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
        [SerializeField] private Vector2 listPanelSize = new Vector2(320, 590);
        [SerializeField, Min(0.25f)] private float uiScale = 1f;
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
        [SerializeField] private TextAlignmentOptions messageAlignment = TextAlignmentOptions.TopJustified;
        [SerializeField, Min(0f)] private float messageLineSpacing;
        [SerializeField, Min(0f)] private float messageParagraphSpacing;
        [SerializeField] private Vector2 sketchPreviewSize = new Vector2(140, 140);
        [SerializeField, Min(0f)] private float sketchTextGap = 12f;
        [SerializeField, Min(0f)] private float sketchTopOffset = 120f;
        [SerializeField] private float sketchRightInset;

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
        [SerializeField, Min(0f)] private float attachmentButtonGap = 60f;
        [SerializeField] private Vector2 productIconPosition = new Vector2(-270, 0);
        [SerializeField] private Vector2 productIconSize = new Vector2(56, 56);

        private GameObject _panel;
        private Transform _list;
        private TMP_Text _sender;
        private TMP_Text _message;
        private TMP_Text _messageBelow;
        private TMP_Text _messageAbove;
        private TMP_Text _messageBesidePortrait;
        private RectTransform _sketchFrame;
        private GameObject _portraitFrame;
        private readonly HashSet<Mailbox.Entry> _readLetters = new HashSet<Mailbox.Entry>();
        private readonly Dictionary<Mailbox.Entry, GameObject> _unreadMarkers = new Dictionary<Mailbox.Entry, GameObject>();
        private readonly Dictionary<Mailbox.Entry, Color32> _sentProductColors =
            new Dictionary<Mailbox.Entry, Color32>();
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
        /// Сообщает об успешном открытии почтового ящика для заданий обучения.
        /// </summary>
        public event Action<Mailbox> MailboxOpened;

        /// <summary>
        /// Подготавливает панель и находит инвентарь на игроке.
        /// </summary>
        private void Awake()
        {
            GameUIEditorLayout editorLayout = FindFirstObjectByType<GameUIEditorLayout>();
            if (editorLayout != null)
            {
                if (editorLayout.Letter != null)
                {
                    panelSize = editorLayout.Letter.sizeDelta;
                    panelPosition = editorLayout.Letter.anchoredPosition;
                }
                if (editorLayout.MailList != null)
                {
                    listPanelSize = editorLayout.MailList.sizeDelta;
                    listPosition = editorLayout.MailList.anchoredPosition - panelPosition;
                }
                if (editorLayout.Letter != null)
                    ReadSceneLayout(editorLayout.Letter.GetComponent<MailLetterSceneLayout>());
            }
            if (theme != null)
            {
                font = theme.BodyFont;
                panelBackground = theme.letter;
                buttonBackground = theme.button;
            }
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
            MailboxOpened?.Invoke(mailbox);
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
        /// Пересоздаёт карточки писем и обновляет выбранное письмо после изменения почты.
        /// </summary>
        private void RefreshList()
        {
            if (_mailbox == null) return;
            foreach (Transform child in _list) Destroy(child.gameObject);
            _unreadMarkers.Clear();
            Mailbox.Entry previous = _selected;
            _selected = null;
            _sender.text = "";
            SetMessage("", null);
            _portrait.enabled = false;
            _portraitFrame.SetActive(false);
            _claim.interactable = false;
            foreach (Mailbox.Entry entry in _mailbox.Letters)
            {
                MailLetter letter = entry.Letter;
                if (letter == null) continue;
                Button button = CreateLetterButton(entry);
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
        /// Показывает письмо, портрет и эскиз; скрывает кнопку уже полученного эскиза.
        /// </summary>
        private void Select(Mailbox.Entry entry)
        {
            MailLetter letter = entry != null ? entry.Letter : null;
            if (letter == null) return;
            _selected = entry;
            _readLetters.Add(entry);
            if (_unreadMarkers.TryGetValue(entry, out GameObject marker)) marker.SetActive(false);
            SetView(View.Letter);
            _claim.GetComponent<RectTransform>().anchoredPosition = claimPosition;
            _sender.text = letter.SenderName;
            SetMessage(letter.Message, letter.SketchItem != null ? letter.SketchItem.Icon : null);
            _portrait.sprite = letter.SenderPortrait;
            _portrait.enabled = letter.SenderPortrait != null;
            _claim.interactable = letter.SketchItem != null && !entry.SketchClaimed;
            SetButtonText(_claim, "Забрать эскиз");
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
        /// Переключает письмо и ответ; при отправке запоминает цвет переданных носков.
        /// </summary>
        private void Reply()
        {
            if (_selected == null || _mailbox == null) return;
            if (_view == View.Compose)
            {
                Mailbox.Entry entry = _selected;
                string message = _replyInput.text;
                bool hasProductColor = Mailbox.CanFulfill(
                    entry.Letter, inventory, out Color32 productColor);
                if (_mailbox.TrySendReply(entry, inventory, message))
                {
                    if (hasProductColor)
                    {
                        _sentProductColors[entry] = productColor;
                    }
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
            _claim.GetComponent<RectTransform>().anchoredPosition = claimPosition;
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
        /// Меняет видимые элементы письма, портрета и ответа, включая изображение заказа.
        /// </summary>
        private void SetView(View view)
        {
            _view = view;
            TMP_Text claimLabel = _claim.GetComponentInChildren<TMP_Text>(true);
            if (claimLabel != null) claimLabel.fontSize = messageFontSize;
            TMP_Text replyLabel = _reply.GetComponentInChildren<TMP_Text>(true);
            if (replyLabel != null) replyLabel.fontSize = messageFontSize;
            _attachment.font = _message.font;
            _attachment.fontSize = messageFontSize;
            _messageViewport.SetActive(view != View.Compose);
            _replyInput.gameObject.SetActive(view == View.Compose);
            if (view == View.Compose)
            {
                RectTransform inputRect = (RectTransform)_replyInput.transform;
                inputRect.sizeDelta = new Vector2(messageSize.x, Mathf.Max(50f, messageSize.y - 50f));
                inputRect.anchoredPosition = messagePosition + new Vector2(0f, 25f);
                _replyInput.textComponent.rectTransform.sizeDelta = inputRect.sizeDelta;
            }
            bool showClaim = _selected != null &&
                (view == View.Compose || view == View.Letter &&
                    _selected.Letter != null && _selected.Letter.SketchItem != null &&
                    !_selected.SketchClaimed);
            _claim.gameObject.SetActive(showClaim);
            _reply.gameObject.SetActive(_selected != null);
            RectTransform replyRect = _reply.GetComponent<RectTransform>();
            replyRect.anchoredPosition =
                view == View.Letter && !showClaim
                    ? new Vector2(0f, replyPosition.y)
                    : replyPosition;
            _portraitFrame.SetActive(view == View.Letter && _selected != null &&
                _selected.Letter != null && _selected.Letter.SenderPortrait != null);
            bool showProduct = _selected != null && view != View.Letter;
            ItemDefinition product = showProduct ? _selected.Letter.CompletedProduct : null;
            Sprite productSprite = GetProductSprite(product, view);
            _attachment.gameObject.SetActive(showProduct);
            _productIcon.gameObject.SetActive(showProduct && productSprite != null);
            RectTransform attachmentRect = _attachment.rectTransform;
            attachmentRect.anchoredPosition = attachmentPosition;
            if (showProduct)
            {
                float buttonTop = replyRect.anchoredPosition.y + replyRect.rect.height * 0.5f;
                if (showClaim)
                {
                    RectTransform claimRect = _claim.GetComponent<RectTransform>();
                    buttonTop = Mathf.Max(buttonTop,
                        claimRect.anchoredPosition.y + claimRect.rect.height * 0.5f);
                }
                float minimumY = buttonTop + attachmentRect.rect.height * 0.5f +
                    attachmentButtonGap;
                attachmentRect.anchoredPosition = new Vector2(attachmentPosition.x,
                    Mathf.Max(attachmentPosition.y, minimumY));
                _attachment.text = product != null
                    ? $"Заказ: {product.DisplayName} ×{_selected.Letter.RequiredAmount}"
                    : "Предмет заказа не назначен";
                _productIcon.sprite = productSprite;
            }
            _sketchIcon.gameObject.SetActive(view == View.Letter && _sketchIcon.sprite != null);
            _sketchFrame.gameObject.SetActive(view == View.Letter && _sketchIcon.sprite != null);
        }

        /// <summary>
        /// Подбирает спрайт готовых носков по цвету заказа и сохраняет обычную иконку для других товаров.
        /// </summary>
        private Sprite GetProductSprite(ItemDefinition product, View view)
        {
            if (product == null || product != socksProduct || theme == null ||
                theme.sockProducts == null || _selected == null)
            {
                return product != null ? product.Icon : null;
            }

            Color32 color;
            bool hasColor = view == View.Compose
                ? Mailbox.CanFulfill(_selected.Letter, inventory, out color)
                : _sentProductColors.TryGetValue(_selected, out color);
            if (!hasColor)
            {
                return product.Icon;
            }

            int colorIndex = theme.FindWoolColorIndex(color);
            return colorIndex >= 0 && colorIndex < theme.sockProducts.Length &&
                theme.sockProducts[colorIndex] != null
                    ? theme.sockProducts[colorIndex]
                    : product.Icon;
        }

        /// <summary>
        /// Распределяет текст вокруг портрета и эскиза, сохраняя продолжение в прокручиваемой области.
        /// </summary>
        private void SetMessage(string text, Sprite sketch)
        {
            text = text ?? string.Empty;
            float width = Mathf.Max(1f, messageSize.x - 10f);
            bool hasSketch = sketch != null && sketchPreviewSize.x > 0f && sketchPreviewSize.y > 0f;
            float sketchWidth = hasSketch ? Mathf.Min(sketchPreviewSize.x, width) : 0f;
            float gap = Mathf.Max(0f, sketchTextGap);
            float topHeight = hasSketch ? Mathf.Max(0f, sketchTopOffset) : 0f;
            float portraitHeight = 0f;
            float portraitTextWidth = width;
            if (_view == View.Letter && _selected?.Letter.SenderPortrait != null)
            {
                float portraitLeft = portraitPosition.x - portraitFrameSize.x * 0.5f;
                float messageLeft = messagePosition.x - messageSize.x * 0.5f;
                portraitTextWidth = Mathf.Clamp(portraitLeft - messageLeft - gap, 1f, width);
                if (portraitTextWidth < width)
                {
                    float messageTop = messagePosition.y + messageSize.y * 0.5f;
                    float portraitBottom = portraitPosition.y - portraitFrameSize.y * 0.5f;
                    portraitHeight = Mathf.Clamp(messageTop - portraitBottom + gap, 0f, messageSize.y);
                }
            }
            if (hasSketch) portraitHeight = Mathf.Min(portraitHeight, topHeight);
            else topHeight = portraitHeight;
            float belowTop = hasSketch ? topHeight + sketchPreviewSize.y + gap : topHeight;

            _sketchIcon.sprite = sketch;
            _sketchIcon.gameObject.SetActive(hasSketch && _view == View.Letter);
            _sketchFrame.gameObject.SetActive(hasSketch && _view == View.Letter);
            RectTransform sketchRect = _sketchFrame;
            sketchRect.sizeDelta = new Vector2(sketchWidth, sketchPreviewSize.y);
            float sketchLeft = width - sketchWidth - sketchRightInset;
            sketchRect.anchoredPosition = new Vector2(sketchLeft, -topHeight);
            string remaining = text;
            FillMessageRegion(_messageBesidePortrait, ref remaining, portraitTextWidth, portraitHeight, 0f);
            FillMessageRegion(_messageAbove, ref remaining, width, topHeight - portraitHeight, portraitHeight);
            float leftSpace = Mathf.Max(0f, sketchLeft - gap);
            float rightSpace = Mathf.Max(0f, width - sketchLeft - sketchWidth - gap);
            FillMessageRegion(_message, ref remaining, Mathf.Max(1f, Mathf.Max(leftSpace, rightSpace)),
                hasSketch ? sketchPreviewSize.y : 0f, topHeight);
            if (rightSpace > leftSpace)
                _message.rectTransform.anchoredPosition = new Vector2(sketchLeft + sketchWidth + gap, -topHeight);
            _messageBelow.text = remaining;

            RectTransform belowRect = _messageBelow.rectTransform;
            float belowHeight = _messageBelow.GetPreferredValues(_messageBelow.text, width, 10000f).y;
            belowRect.sizeDelta = new Vector2(width, belowHeight);
            belowRect.anchoredPosition = new Vector2(0f, -belowTop);
            _messageContent.sizeDelta = new Vector2(-10f,
                Mathf.Max(messageSize.y, belowTop + belowHeight));
            _messageScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>
        /// Заполняет участок обтекания подходящей частью текста и оставляет остаток следующему участку.
        /// </summary>
        private void FillMessageRegion(TMP_Text label, ref string remaining, float width, float height, float top)
        {
            label.gameObject.SetActive(height > 0f);
            label.text = string.Empty;
            if (height <= 0f) return;
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.rectTransform.anchoredPosition = new Vector2(0f, -top);
            int split = FindSideTextEnd(remaining, width, height);
            label.text = remaining.Substring(0, split).TrimEnd(' ', '\t');
            remaining = remaining.Substring(split).TrimStart(' ', '\t', '\r', '\n');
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
        /// Обновляет доступность ответа и изображение носков при изменении инвентаря.
        /// </summary>
        private void OnInventoryChanged(ItemDefinition item, Color32 color, int amount, int maxStack)
        {
            UpdateReplyVisibility();
            UpdateSendAvailability();
            if (_view == View.Compose && _selected != null)
            {
                Sprite productSprite = GetProductSprite(_selected.Letter.CompletedProduct, _view);
                _productIcon.sprite = productSprite;
                _productIcon.gameObject.SetActive(productSprite != null);
            }
        }

        /// <summary>
        /// Обновляет подпись кнопки при смене действия.
        /// </summary>
        private static void SetButtonText(Button button, string text)
        {
            button.GetComponentInChildren<TMP_Text>(true).text = text;
        }

    }
}
