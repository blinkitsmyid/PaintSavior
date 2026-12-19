using Game.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Создаёт визуальную структуру почты; получение эскиза и отправка остаются в основном файле компонента.
    /// </summary>
    public sealed partial class MailPanelUI
    {
        private Button _close;
        /// <summary>
        /// Применяет размеры в Play Mode и восстанавливает письмо или незавершённый текст ответа.
        /// </summary>
        [ContextMenu("Apply Layout (Play Mode)")]
        private void ApplyLayout()
        {
            if (!Application.isPlaying || _panel == null) return;
            View previousView = _view;
            string draft = _replyInput.text;
            _panel.SetActive(false);
            Destroy(_panel);
            BuildPanel();
            _panel.SetActive(_mailbox != null);
            if (_mailbox == null) return;
            RefreshList();
            if (_selected == null) return;
            if (previousView == View.Compose)
            {
                Reply();
                _replyInput.text = draft;
            }
            else if (previousView == View.Sent) ShowSent();
        }

        /// <summary>
        /// Создаёт затемнение экрана, письмо со списком и кнопки поверх игрового мира.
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
            _panel.GetComponent<CanvasScaler>().matchWidthOrHeight = 0.5f;
            RectTransform backdrop = Box(_panel.transform, "Mail backdrop", Vector2.zero,
                Vector2.zero, backdropColor);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            RectTransform root = Box(_panel.transform, "Letter panel", panelSize,
                panelPosition, new Color(0.94f, 0.84f, 0.72f));
            ApplyBackground(root.GetComponent<Image>(), panelBackground);
            root.localScale = Vector3.one * uiScale;
            RectTransform listPanel = Box(root, "Mail list panel", listPanelSize, listPosition, Color.white);
            if (theme != null) GameUITheme.Apply(listPanel.GetComponent<Image>(), theme.mailList);
            TMP_Text listTitle = Label(listPanel, new Vector2(listPanelSize.x - 40f, 50f),
                new Vector2(0f, listPanelSize.y * 0.43f), 30f);
            listTitle.text = "Почта";
            listTitle.alignment = TextAlignmentOptions.Center;
            listTitle.color = Color.white;
            if (theme != null) listTitle.font = theme.TitleFont;
            RectTransform viewport = Box(listPanel, "Scroll", listSize,
                new Vector2(0f, -30f), Color.clear);
            viewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            RectTransform content = Box(viewport, "Letters", Vector2.zero,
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
                portraitPosition, Color.clear);
            _portraitFrame = portraitFrame.gameObject;
            ApplyBackground(portraitFrame.GetComponent<Image>(), portraitBackground);
            _portrait = Box(portraitFrame, "Portrait", portraitSize, portraitOffset, Color.white)
                .GetComponent<Image>();
            _portrait.preserveAspect = true;
            _sender = Label(root, senderSize, senderPosition, senderFontSize);
            _sender.alignment = TextAlignmentOptions.Center;
            _sender.enableAutoSizing = true;
            _sender.fontSizeMin = 16f;
            _sender.fontSizeMax = senderFontSize;
            _sender.color = Color.white;
            if (theme != null) _sender.font = theme.TitleFont;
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
            _sketchFrame = Box(_messageContent, "Sketch frame", sketchPreviewSize, Vector2.zero, Color.clear);
            if (theme != null) GameUITheme.Apply(_sketchFrame.GetComponent<Image>(), theme.sketchFrame);
            _sketchFrame.anchorMin = _sketchFrame.anchorMax = new Vector2(0f, 1f);
            _sketchFrame.pivot = new Vector2(0f, 1f);
            _sketchIcon = Box(_sketchFrame, "Sketch", Vector2.zero, Vector2.zero, Color.white).GetComponent<Image>();
            _sketchIcon.rectTransform.anchorMin = Vector2.zero;
            _sketchIcon.rectTransform.anchorMax = Vector2.one;
            _sketchIcon.rectTransform.offsetMin = new Vector2(14f, 12f);
            _sketchIcon.rectTransform.offsetMax = new Vector2(-14f, -12f);
            _sketchIcon.preserveAspect = true;
            _sketchIcon.raycastTarget = false;
            _message = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            _messageBelow = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            _messageAbove = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            _messageBesidePortrait = Label(_messageContent, Vector2.zero, Vector2.zero, messageFontSize);
            foreach (TMP_Text messagePart in new[] { _message, _messageBelow, _messageAbove, _messageBesidePortrait })
            {
                messagePart.rectTransform.anchorMin = messagePart.rectTransform.anchorMax = new Vector2(0f, 1f);
                messagePart.rectTransform.pivot = new Vector2(0f, 1f);
                messagePart.alignment = messageAlignment;
                messagePart.lineSpacing = messageLineSpacing;
                messagePart.paragraphSpacing = messageParagraphSpacing;
                messagePart.textWrappingMode = TextWrappingModes.Normal;
            }
            RectTransform inputRect = Box(root, "Reply input", messageSize,
                messagePosition, Color.clear);
            inputRect.gameObject.AddComponent<RectMask2D>();
            _replyInput = inputRect.gameObject.AddComponent<TMP_InputField>();
            _replyInput.textViewport = inputRect;
            TMP_Text inputText = Label(inputRect, messageSize, Vector2.zero, messageFontSize);
            inputText.alignment = TextAlignmentOptions.TopLeft;
            inputText.lineSpacing = messageLineSpacing;
            inputText.paragraphSpacing = messageParagraphSpacing;
            inputText.textWrappingMode = TextWrappingModes.Normal;
            _replyInput.textComponent = inputText;
            _replyInput.lineType = TMP_InputField.LineType.MultiLineNewline;
            _replyInput.onValueChanged.AddListener(OnReplyTextChanged);
            _attachment = Label(root, attachmentSize, attachmentPosition, messageFontSize);
            _attachment.alignment = TextAlignmentOptions.Center;
            _productIcon = Box(_attachment.rectTransform, "Order product", productIconSize,
                productIconPosition, Color.white).GetComponent<Image>();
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
            _close = close;
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0.5f);
            closeRect.anchoredPosition = closePosition;
            if (theme != null)
            {
                GameUITheme.Apply(close.image, theme.close);
                close.GetComponentInChildren<TMP_Text>().enabled = false;
            }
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
            label.color = theme != null ? theme.textColor : new Color(0.22f, 0.14f, 0.09f);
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
        /// Создаёт карточку с портретом, двумя строками текста и индикатором непрочитанного письма.
        /// </summary>
        private Button CreateLetterButton(Mailbox.Entry entry)
        {
            Button button = MakeButton(_list, "", letterButtonSize);
            if (theme == null)
            {
                SetButtonText(button, entry.Letter.SenderName + "\n" + Preview(entry.Letter.Message));
                return button;
            }
            button.GetComponentInChildren<TMP_Text>().gameObject.SetActive(false);
            GameUITheme.Apply(button.image, theme.mailItem);
            Image portrait = Box(button.transform, "Portrait", new Vector2(56f, 56f),
                new Vector2(-letterButtonSize.x * 0.5f + 36f, 0f), Color.white).GetComponent<Image>();
            portrait.sprite = entry.Letter.SenderPortrait;
            portrait.enabled = portrait.sprite != null;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            TMP_Text sender = Label(button.transform, new Vector2(letterButtonSize.x - 88f, 28f), new Vector2(30f, 13f), 21f);
            sender.text = entry.Letter.SenderName;
            TMP_Text preview = Label(button.transform, new Vector2(letterButtonSize.x - 88f, 25f), new Vector2(30f, -13f), 18f);
            preview.text = Preview(entry.Letter.Message);
            preview.alpha = 0.55f;
            preview.textWrappingMode = TextWrappingModes.NoWrap;
            preview.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text unread = Label(button.transform, new Vector2(24f, 24f),
                new Vector2(letterButtonSize.x * 0.5f - 14f, letterButtonSize.y * 0.5f - 5f), 25f);
            unread.text = "●";
            unread.color = new Color32(255, 109, 111, 255);
            unread.gameObject.SetActive(!_readLetters.Contains(entry));
            _unreadMarkers[entry] = unread.gameObject;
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
