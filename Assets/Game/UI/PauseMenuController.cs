using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает меню паузы, останавливает игровые действия и предоставляет продолжение или выход.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuController : MonoBehaviour
    {
        [Header("Input")]
        [Tooltip("Игровые компоненты ввода, которые отключаются на время паузы.")]
        [SerializeField] private Behaviour[] gameplayInputBehaviours;

        [Header("Text")]
        [SerializeField] private TMP_FontAsset fontAsset;
        [SerializeField] private string title = "Пауза";
        [SerializeField] private string subtitle = "Игра приостановлена";
        [SerializeField] private string continueLabel = "Продолжить";
        [SerializeField] private string exitLabel = "Выход";

        [Header("Colors")]
        [SerializeField] private Color overlayColor = new(0f, 0f, 0f, 0.62f);
        [SerializeField] private Color panelColor = new(0.98f, 0.92f, 0.82f, 1f);
        [SerializeField] private Color textColor = new(0.30f, 0.20f, 0.15f, 1f);
        [SerializeField] private Color continueButtonColor = new(0.38f, 0.58f, 0.28f, 1f);
        [SerializeField] private Color exitButtonColor = new(0.76f, 0.36f, 0.27f, 1f);

        private GameObject _pauseOverlay;
        private bool[] _inputWasEnabled;
        private bool _isPaused;
        private float _previousTimeScale = 1f;
        private CursorLockMode _previousCursorLockState;
        private bool _previousCursorVisibility;

        /// <summary>
        /// Создаёт Canvas меню паузы и сохраняет исходное состояние времени.
        /// </summary>
        private void Awake()
        {
            _inputWasEnabled = new bool[
                gameplayInputBehaviours != null
                    ? gameplayInputBehaviours.Length
                    : 0
            ];

            CreatePauseCanvas();
        }

        /// <summary>
        /// Переключает паузу и продолжение по клавише Escape.
        /// </summary>
        private void Update()
        {
            if (MailPanelUI.BlocksPause || CraftUI.BlocksPause)
            {
                return;
            }

            if (Keyboard.current == null ||
                !Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            SetPaused(!_isPaused);
        }

        /// <summary>
        /// Восстанавливает время, курсор и игровые компоненты при выключении объекта.
        /// </summary>
        private void OnDisable()
        {
            if (_isPaused)
            {
                SetPaused(false);
            }
        }

        /// <summary>
        /// Открывает или закрывает меню и сохраняет исходные настройки игры при входе в паузу.
        /// </summary>
        private void SetPaused(bool paused)
        {
            if (_isPaused == paused)
            {
                return;
            }

            _isPaused = paused;

            if (paused)
            {
                _previousTimeScale = Time.timeScale;
                _previousCursorLockState = Cursor.lockState;
                _previousCursorVisibility = Cursor.visible;

                SetGameplayInputEnabled(false);
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Time.timeScale = _previousTimeScale;
                Cursor.lockState = _previousCursorLockState;
                Cursor.visible = _previousCursorVisibility;
                SetGameplayInputEnabled(true);
            }

            if (_pauseOverlay != null)
            {
                _pauseOverlay.SetActive(paused);
            }
        }

        /// <summary>
        /// Включает или выключает только те игровые компоненты, которые были активны до паузы.
        /// </summary>
        private void SetGameplayInputEnabled(bool enabled)
        {
            if (gameplayInputBehaviours == null)
            {
                return;
            }

            for (int index = 0; index < gameplayInputBehaviours.Length; index++)
            {
                Behaviour inputBehaviour = gameplayInputBehaviours[index];

                if (inputBehaviour == null)
                {
                    continue;
                }

                if (!enabled)
                {
                    _inputWasEnabled[index] = inputBehaviour.enabled;
                    inputBehaviour.enabled = false;
                    continue;
                }

                inputBehaviour.enabled = _inputWasEnabled[index];
            }
        }

        /// <summary>
        /// Создаёт полноэкранный Canvas с затемнением, карточкой паузы и двумя кнопками.
        /// </summary>
        private void CreatePauseCanvas()
        {
            GameObject canvasObject = new GameObject(
                "PauseMenuCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster)
            );

            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _pauseOverlay = CreateImage(
                "PauseOverlay",
                canvasObject.transform,
                overlayColor,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero
            );

            CreatePauseCard(_pauseOverlay.transform);
            _pauseOverlay.SetActive(false);
        }

        /// <summary>
        /// Размещает заголовок, пояснение и кнопки внутри центральной карточки.
        /// </summary>
        private void CreatePauseCard(Transform overlay)
        {
            GameObject card = CreateImage(
                "PauseCard",
                overlay,
                panelColor,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(500f, 390f)
            );

            CreateText(
                "PauseTitle",
                card.transform,
                title,
                54f,
                FontStyles.Bold,
                textColor,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -62f),
                new Vector2(440f, 70f)
            );

            CreateText(
                "PauseSubtitle",
                card.transform,
                subtitle,
                27f,
                FontStyles.Normal,
                textColor,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -132f),
                new Vector2(440f, 48f)
            );

            CreateButton(
                "ContinueButton",
                card.transform,
                continueLabel,
                continueButtonColor,
                new Vector2(0f, -220f),
                ResumeGame
            );

            CreateButton(
                "ExitButton",
                card.transform,
                exitLabel,
                exitButtonColor,
                new Vector2(0f, -300f),
                ExitGame
            );
        }

        /// <summary>
        /// Создаёт цветную UI-плашку с заданными anchors и размерами.
        /// </summary>
        private GameObject CreateImage(
            string objectName,
            Transform parent,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            GameObject imageObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );

            imageObject.transform.SetParent(parent, false);

            RectTransform rectTransform =
                imageObject.GetComponent<RectTransform>();
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;

            Image image = imageObject.GetComponent<Image>();
            image.color = color;

            return imageObject;
        }

        /// <summary>
        /// Создаёт центрированный текстовый элемент и применяет назначенный шрифт, если он задан.
        /// </summary>
        private void CreateText(
            string objectName,
            Transform parent,
            string value,
            float fontSize,
            FontStyles fontStyle,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            GameObject textObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)
            );

            textObject.transform.SetParent(parent, false);

            RectTransform rectTransform =
                textObject.GetComponent<RectTransform>();
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = size;

            TextMeshProUGUI text =
                textObject.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = fontAsset;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
        }

        /// <summary>
        /// Создаёт кнопку меню с цветом, подписью и обработчиком нажатия.
        /// </summary>
        private void CreateButton(
            string objectName,
            Transform parent,
            string label,
            Color color,
            Vector2 anchoredPosition,
            Action onClick)
        {
            GameObject buttonObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button)
            );

            buttonObject.transform.SetParent(parent, false);

            RectTransform rectTransform =
                buttonObject.GetComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rectTransform.anchoredPosition = anchoredPosition;
            rectTransform.sizeDelta = new Vector2(320f, 58f);

            Image image = buttonObject.GetComponent<Image>();
            image.color = color;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());

            ColorBlock colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.16f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.14f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;

            CreateText(
                "Label",
                buttonObject.transform,
                label,
                28f,
                FontStyles.Bold,
                Color.white,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero
            );
        }

        /// <summary>
        /// Скрывает меню и возвращает игровое управление.
        /// </summary>
        private void ResumeGame()
        {
            SetPaused(false);
        }

        /// <summary>
        /// Завершает игру в собранной версии или останавливает Play Mode в редакторе.
        /// </summary>
        private void ExitGame()
        {
            SetPaused(false);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
