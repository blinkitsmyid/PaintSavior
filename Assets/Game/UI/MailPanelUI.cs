using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game.Items;

namespace Game.UI
{
    /// <summary>
    /// Показывает письма ящика и передаёт выбранный эскиз в инвентарь игрока.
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

        [Header("Buttons Layout")]
        [SerializeField] private Vector2 claimPosition = new Vector2(170, -225);
        [SerializeField] private Vector2 claimSize = new Vector2(270, 65);
        [SerializeField] private Vector2 sketchPosition = new Vector2(-115, 0);
        [SerializeField] private Vector2 sketchSize = new Vector2(40, 40);
        [SerializeField] private Vector2 closePosition = new Vector2(380, 260);
        [SerializeField] private Vector2 closeSize = new Vector2(150, 40);
        [SerializeField, Min(1f)] private float buttonFontSize = 20f;

        private GameObject _panel;
        private Transform _list;
        private TMP_Text _sender;
        private TMP_Text _message;
        private Image _portrait;
        private Image _sketchIcon;
        private Button _claim;
        private Mailbox _mailbox;
        private MailLetter _selected;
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
            _selected = null;
            _sender.text = "";
            _message.text = "";
            _portrait.enabled = false;
            _sketchIcon.enabled = false;
            _claim.interactable = false;
            foreach (MailLetter letter in _mailbox.Letters)
            {
                if (letter == null) continue;
                MailLetter captured = letter;
                Button button = MakeButton(_list, letter.SenderName + "\n" + Preview(letter.Message), letterButtonSize);
                button.onClick.AddListener(() => Select(captured));
            }
            if (_mailbox.HasMail) Select(_mailbox.Letters[0]);
            else
            {
                _sender.text = "Почтовый ящик";
                _message.text = "Писем пока нет.";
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
        private void Select(MailLetter letter)
        {
            if (letter == null) return;
            _selected = letter;
            _sender.text = letter.SenderName;
            _message.text = letter.Message;
            _portrait.sprite = letter.SenderPortrait;
            _portrait.enabled = letter.SenderPortrait != null;
            _sketchIcon.sprite = letter.SketchItem != null ? letter.SketchItem.Icon : null;
            _sketchIcon.enabled = _sketchIcon.sprite != null;
            _claim.interactable = letter.SketchItem != null;
        }

        /// <summary>
        /// Выдаёт эскиз с уведомлением и убирает письмо только после успешной выдачи.
        /// </summary>
        private void Claim()
        {
            if (_mailbox == null || _selected == null || inventory == null ||
                _selected.SketchItem == null) return;
            if (!inventory.TryAddItem(_selected.SketchItem, 1, out int added,
                    notifyAsPickup: true) || added <= 0) return;
            Mailbox mailbox = _mailbox;
            MailLetter letter = _selected;
            Close();
            mailbox.RemoveLetter(letter);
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
            messageViewport.gameObject.AddComponent<RectMask2D>();
            ScrollRect messageScroll = messageViewport.gameObject.AddComponent<ScrollRect>();
            messageScroll.viewport = messageViewport;
            messageScroll.horizontal = false;
            _message = Label(messageViewport, new Vector2(messageSize.x - 10, 0), Vector2.zero, messageFontSize);
            RectTransform messageRect = _message.rectTransform;
            messageRect.anchorMin = new Vector2(0, 1);
            messageRect.anchorMax = new Vector2(1, 1);
            messageRect.pivot = new Vector2(0.5f, 1);
            messageRect.sizeDelta = new Vector2(-10, 0);
            messageRect.anchoredPosition = Vector2.zero;
            ContentSizeFitter messageFit = _message.gameObject.AddComponent<ContentSizeFitter>();
            messageFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            messageScroll.content = messageRect;
            _message.alignment = TextAlignmentOptions.TopLeft;
            _claim = MakeButton(root, "Забрать эскиз", claimSize);
            RectTransform claimRect = _claim.GetComponent<RectTransform>();
            claimRect.anchorMin = claimRect.anchorMax = new Vector2(0.5f, 0.5f);
            claimRect.anchoredPosition = claimPosition;
            _sketchIcon = Box(claimRect, "Sketch", sketchSize, sketchPosition, Color.white)
                .GetComponent<Image>();
            _sketchIcon.preserveAspect = true;
            _claim.onClick.AddListener(Claim);
            Button close = MakeButton(root, "Закрыть", closeSize);
            RectTransform closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0.5f);
            closeRect.anchoredPosition = closePosition;
            close.onClick.AddListener(Close);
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
