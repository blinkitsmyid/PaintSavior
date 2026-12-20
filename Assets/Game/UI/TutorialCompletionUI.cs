using System.Collections;
using Game.Paint;
using Game.Player;
using Game.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает завершение демо после последнего задания и возвращает игрока в свободный режим.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialController))]
    public sealed class TutorialCompletionUI : MonoBehaviour
    {
        [Header("Text")]
        [SerializeField, TextArea(2, 5)] private string message =
            "Спасибо, что ознакомились с демоверсией нашей игры!";
        [SerializeField] private string continueText = "Играть в свободном режиме";
        [SerializeField] private string quitText = "Выйти из игры";

        [Header("Appearance")]
        [SerializeField] private GameUITheme theme;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite panelBackground;
        [SerializeField] private Sprite buttonBackground;
        [SerializeField] private Vector2 panelSize = new Vector2(660f, 370f);
        [SerializeField] private Color panelColor = new Color(0.98f, 0.89f, 0.77f);
        [SerializeField] private Color textColor = new Color(0.3f, 0.18f, 0.1f);
        [SerializeField, Min(1f)] private float messageFontSize = 30f;
        [SerializeField, Min(1f)] private float buttonFontSize = 23f;
        [SerializeField] private bool messageBold;
        [SerializeField] private bool buttonTextBold;

        [Header("Message Layout")]
        [SerializeField] private Vector2 messagePosition = new Vector2(0f, 85f);

        [Header("Button Layout")]
        [SerializeField] private Vector2 continueButtonSize = new Vector2(540f, 58f);
        [SerializeField] private Vector2 continueButtonPosition = new Vector2(0f, -35f);
        [SerializeField] private Vector2 quitButtonSize = new Vector2(540f, 58f);
        [SerializeField] private Vector2 quitButtonPosition = new Vector2(0f, -110f);

        [Header("References")]
        [SerializeField] private MailPanelUI mailPanel;
        [SerializeField] private CraftUI craftUI;
        [SerializeField] private Behaviour[] gameplayControls;

        private TutorialController _controller;
        private GameObject _canvas;
        private Coroutine _showRoutine;
        private bool _shown;
        private bool _open;
        private bool[] _enabledControls;
        private float _previousTimeScale;
        private CursorLockMode _previousCursorLock;
        private bool _previousCursorVisible;

        /// <summary>
        /// Находит панели и управление игроком, затем создаёт скрытый экран завершения.
        /// </summary>
        private void Awake()
        {
            if (theme != null)
            {
                font = theme.BodyFont;
                panelBackground = theme.confirmation;
                buttonBackground = theme.button;
                panelColor = Color.white;
                textColor = theme.textColor;
            }
            _controller = GetComponent<TutorialController>();
            if (mailPanel == null) mailPanel = FindFirstObjectByType<MailPanelUI>();
            if (craftUI == null) craftUI = FindFirstObjectByType<CraftUI>();
            if (gameplayControls == null || gameplayControls.Length == 0)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player != null)
                {
                    gameplayControls = new Behaviour[]
                    {
                        player, player.GetComponent<PlayerEquipment>(),
                        player.GetComponent<PlayerSheepInteractor>(),
                        player.GetComponent<PlayerBerryInteractor>(),
                        player.GetComponent<PaintShooter>(),
                        FindFirstObjectByType<PauseMenuController>()
                    };
                }
            }
            BuildPanel();
            _canvas.SetActive(false);
        }

        /// <summary>
        /// Следит за завершением всех глав, в том числе после повторного включения объекта.
        /// </summary>
        private void OnEnable()
        {
            _controller.CurrentTaskChanged += OnCurrentTaskChanged;
            RequestShowIfCompleted();
        }

        /// <summary>
        /// Снимает подписку и возвращает управление при отключении экрана.
        /// </summary>
        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.CurrentTaskChanged -= OnCurrentTaskChanged;
            }
            if (_showRoutine != null)
            {
                StopCoroutine(_showRoutine);
                _showRoutine = null;
            }
            RestoreGameplay();
            if (_canvas != null) _canvas.SetActive(false);
        }

        /// <summary>
        /// Запрашивает экран благодарности при переходе за последнее задание.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter, TutorialTaskDefinition task)
        {
            RequestShowIfCompleted();
        }

        /// <summary>
        /// Запускает показ один раз после подтверждённого завершения обучения.
        /// </summary>
        private void RequestShowIfCompleted()
        {
            if (!_shown && _showRoutine == null && _controller.IsCompleted)
            {
                _showRoutine = StartCoroutine(ShowAfterMailAction());
            }
        }

        /// <summary>
        /// Даёт почте закончить отправку, закрывает её и ставит игру на паузу для финального выбора.
        /// </summary>
        private IEnumerator ShowAfterMailAction()
        {
            yield return null;
            if (mailPanel != null) mailPanel.Close();
            if (craftUI != null) craftUI.Close();

            _shown = true;
            _open = true;
            _previousTimeScale = Time.timeScale;
            _previousCursorLock = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;
            _enabledControls = new bool[gameplayControls != null ? gameplayControls.Length : 0];
            for (int i = 0; i < _enabledControls.Length; i++)
            {
                Behaviour control = gameplayControls[i];
                if (control == null || control == this) continue;
                _enabledControls[i] = control.enabled;
                control.enabled = false;
            }
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _canvas.SetActive(true);
            _showRoutine = null;
        }

        /// <summary>
        /// Восстанавливает время, курсор и только те компоненты ввода, которые были включены.
        /// </summary>
        private void RestoreGameplay()
        {
            if (!_open) return;
            _open = false;
            Time.timeScale = _previousTimeScale;
            Cursor.lockState = _previousCursorLock;
            Cursor.visible = _previousCursorVisible;
            for (int i = 0; i < _enabledControls.Length; i++)
            {
                if (gameplayControls[i] != null && gameplayControls[i] != this)
                {
                    gameplayControls[i].enabled = _enabledControls[i];
                }
            }
        }

        /// <summary>
        /// Возвращает свободную игру в текущем мире и скрывает завершённое обучение.
        /// </summary>
        private void ContinuePlaying()
        {
            RestoreGameplay();
            _controller.gameObject.SetActive(false);
        }

        /// <summary>
        /// Завершает приложение, а в редакторе Unity останавливает Play Mode.
        /// </summary>
        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// Собирает затемнение, сообщение благодарности и две кнопки завершения демо.
        /// </summary>
        private void BuildPanel()
        {
            _canvas = new GameObject("TutorialCompletionCanvas", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas.transform.SetParent(transform, false);
            Canvas canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            CanvasScaler scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Image shade = CreateImage("Shade", _canvas.transform, null,
                new Color(0f, 0f, 0f, 0.35f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            Image panel = CreateImage("CompletionPanel", shade.transform, panelBackground, panelColor);
            panel.rectTransform.sizeDelta = panelSize;
            CreateLabel(panel.transform, message, new Vector2(panelSize.x - 70f, 130f),
                messagePosition, messageFontSize, messageBold);
            Button resume = CreateButton(panel.transform, continueText,
                continueButtonSize, continueButtonPosition);
            resume.onClick.AddListener(ContinuePlaying);
            Button quit = CreateButton(panel.transform, quitText,
                quitButtonSize, quitButtonPosition);
            quit.onClick.AddListener(QuitGame);
        }

        /// <summary>
        /// Создаёт изображение с настраиваемым спрайтом и цветом.
        /// </summary>
        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.sprite = sprite;
            image.color = color;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f
                ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        /// <summary>
        /// Создаёт текст с выбранной жирностью, не перехватывающий нажатия на кнопки.
        /// </summary>
        private void CreateLabel(Transform parent, string text, Vector2 size, Vector2 position,
            float sizeOfFont, bool bold)
        {
            GameObject obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI label = obj.GetComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            label.font = font != null ? font : TMP_Settings.defaultFontAsset;
            label.fontSize = sizeOfFont;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.text = text;
            label.color = textColor;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
        }

        /// <summary>
        /// Создаёт кнопку с подписью в центре финальной панели.
        /// </summary>
        private Button CreateButton(
            Transform parent,
            string text,
            Vector2 size,
            Vector2 position)
        {
            Image background = CreateImage(text, parent, buttonBackground, new Color(0.9f, 0.9f, 0.9f));
            if (buttonBackground != null) background.color = Color.white;
            background.rectTransform.sizeDelta = size;
            background.rectTransform.anchoredPosition = position;
            CreateLabel(background.transform, text, size - new Vector2(20f, 6f), Vector2.zero,
                buttonFontSize, buttonTextBold);
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            return button;
        }
    }
}
