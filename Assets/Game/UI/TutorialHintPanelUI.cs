using System.Collections;
using System.Collections.Generic;
using Game.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает текстовые подсказки обучения по очереди в настраиваемой экранной панели.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialHintPanelUI : MonoBehaviour
    {
        [Header("Tutorial")]
        [SerializeField] private TutorialController tutorialController;

        [Header("Appearance")]
        [SerializeField] private GameUITheme theme;
        [SerializeField] private Sprite panelBackground;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color panelColor = new Color(1f, 0.91f, 0.78f);
        [SerializeField] private Color titleColor = new Color(0.38f, 0.23f, 0.15f);
        [SerializeField] private Color messageColor = new Color(0.38f, 0.23f, 0.15f);
        [SerializeField] private Vector2 panelSize = new Vector2(500f, 190f);
        [SerializeField] private Vector2 panelOffset = new Vector2(-24f, 24f);
        [SerializeField] private Vector2 largePanelOffset = new Vector2(-24f, 24f);
        [SerializeField] private Vector2 largePanelSize = new Vector2(440f, 470f);
        [SerializeField, Min(30f)] private float headerHeight = 80f;
        [SerializeField, Min(0f)] private float contentPadding = 26f;
        [SerializeField, Min(20f)] private float controlRowHeight = 46f;
        [SerializeField, Min(1f)] private float titleFontSize = 27f;
        [SerializeField, Min(1f)] private float messageFontSize = 21f;

        private readonly Queue<TutorialHintDefinition> _pendingHints =
            new Queue<TutorialHintDefinition>();
        private GameObject _panel;
        private Image _panelImage;
        private Image _illustration;
        private TMP_Text _title;
        private TMP_Text _message;
        private TMP_Text _controls;
        private Coroutine _displayRoutine;
        private TutorialHintDefinition _currentHint;

        /// <summary>
        /// Находит контроллер и создаёт визуальные элементы панели один раз.
        /// </summary>
        private void Awake()
        {
            GameUIEditorLayout editorLayout = FindFirstObjectByType<GameUIEditorLayout>();
            if (editorLayout != null)
            {
                if (editorLayout.HintSmall != null)
                {
                    panelSize = editorLayout.HintSmall.sizeDelta;
                    panelOffset = editorLayout.HintSmall.anchoredPosition;
                }
                if (editorLayout.HintLarge != null)
                {
                    largePanelSize = editorLayout.HintLarge.sizeDelta;
                    largePanelOffset = editorLayout.HintLarge.anchoredPosition;
                }
            }
            if (tutorialController == null)
            {
                tutorialController = GetComponentInParent<TutorialController>();
            }

            BuildPanel();
            _panel.SetActive(false);
        }

        /// <summary>
        /// Подключает подсказки и восстанавливает сообщение текущего задания.
        /// </summary>
        private void OnEnable()
        {
            if (tutorialController == null)
            {
                return;
            }

            tutorialController.HintRequested += OnHintRequested;
            TutorialTaskDefinition task = tutorialController.CurrentTask;
            if (task == null)
            {
                return;
            }

            foreach (TutorialHintDefinition hint in task.Hints)
            {
                if (hint != null && hint.Trigger == TutorialHintTrigger.TaskStarted)
                {
                    OnHintRequested(hint);
                }
            }
        }

        /// <summary>
        /// Удаляет очередь подсказок и подписку при отключении режима обучения.
        /// </summary>
        private void OnDisable()
        {
            if (tutorialController != null)
            {
                tutorialController.HintRequested -= OnHintRequested;
            }

            if (_displayRoutine != null)
            {
                StopCoroutine(_displayRoutine);
                _displayRoutine = null;
            }

            _pendingHints.Clear();
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        /// <summary>
        /// Ставит новую подсказку в очередь, чтобы соседние сообщения не перезаписывали друг друга.
        /// </summary>
        private void OnHintRequested(TutorialHintDefinition hint)
        {
            if (hint == null)
            {
                return;
            }

            _pendingHints.Enqueue(hint);
            if (_displayRoutine == null)
            {
                _displayRoutine = StartCoroutine(DisplayHints());
            }
        }

        /// <summary>
        /// Последовательно показывает сообщения с указанной в данных длительностью.
        /// </summary>
        private IEnumerator DisplayHints()
        {
            while (_pendingHints.Count > 0)
            {
                TutorialHintDefinition hint = _pendingHints.Dequeue();
                ShowHint(hint);

                if (hint.VisibleDuration <= 0f)
                {
                    while (_pendingHints.Count == 0)
                    {
                        yield return null;
                    }

                    continue;
                }

                yield return new WaitForSecondsRealtime(hint.VisibleDuration);
            }

            _panel.SetActive(false);
            _displayRoutine = null;
        }

        /// <summary>
        /// Заполняет заголовок, основной текст и необязательную иллюстрацию подсказки.
        /// </summary>
        private void ShowHint(TutorialHintDefinition hint)
        {
            _currentHint = hint;
            _panelImage.sprite = theme != null ? (hint.LargePanel ? theme.hintLarge : theme.hintSmall) : panelBackground;
            _panelImage.color = theme != null ? Color.white : panelColor;
            _panelImage.type = panelBackground != null &&
                panelBackground.border.sqrMagnitude > 0f
                    ? Image.Type.Sliced
                    : Image.Type.Simple;
            _panelImage.rectTransform.sizeDelta = hint.LargePanel ? largePanelSize : panelSize;
            _panelImage.rectTransform.anchoredPosition = hint.LargePanel
                ? largePanelOffset : panelOffset;
            _title.text = hint.Title;
            _title.color = theme != null ? Color.white : titleColor;
            _title.fontSize = titleFontSize;
            _message.text = hint.Message;
            _message.color = theme != null ? theme.textColor : messageColor;
            _message.fontSize = messageFontSize;

            if (font != null)
            {
                _title.font = font;
                _message.font = font;
            }
            if (theme != null)
            {
                _title.font = theme.TitleFont;
                _message.font = theme.BodyFont;
                _controls.font = theme.BodyFont;
            }
            _title.rectTransform.offsetMin = new Vector2(contentPadding, -headerHeight);
            _title.rectTransform.offsetMax = new Vector2(-contentPadding, -4f);
            bool hasControls = !string.IsNullOrWhiteSpace(hint.ControlsText);
            float controlHeight = hasControls ? hint.ControlsText.Split('\n').Length * controlRowHeight : 0f;
            _controls.gameObject.SetActive(hasControls);
            _controls.text = hint.ControlsText;
            _controls.color = theme != null ? theme.textColor : messageColor;
            _controls.fontSize = messageFontSize;
            _controls.rectTransform.offsetMin = new Vector2(contentPadding, contentPadding);
            _controls.rectTransform.offsetMax = new Vector2(-contentPadding, contentPadding + controlHeight);
            SetMargins(_message.rectTransform, contentPadding,
                contentPadding + controlHeight, -contentPadding, -headerHeight - 12f);

            _illustration.sprite = hint.Illustration;
            _illustration.gameObject.SetActive(hint.Illustration != null);
            _message.rectTransform.offsetMin = new Vector2(
                hint.Illustration != null ? 140f : contentPadding,
                contentPadding + controlHeight);
            _panel.SetActive(true);
        }

        /// <summary>
        /// Применяет размеры к текущей подсказке в Play Mode без повторного события обучения.
        /// </summary>
        [ContextMenu("Apply Layout (Play Mode)")]
        private void ApplyLayout()
        {
            if (Application.isPlaying && _currentHint != null && _panel != null)
                ShowHint(_currentHint);
        }

        /// <summary>
        /// Создаёт канвас и панель, положение которых можно настроить в Inspector.
        /// </summary>
        private void BuildPanel()
        {
            GameObject canvasObject = new GameObject(
                "TutorialHintCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panel = new GameObject(
                "HintPanel", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image));
            _panel.transform.SetParent(canvasObject.transform, false);
            _panelImage = _panel.GetComponent<Image>();
            _panelImage.raycastTarget = false;
            RectTransform rect = _panelImage.rectTransform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(1f, 0f);

            _title = CreateText("Title", _panel.transform);
            _title.rectTransform.anchorMin = new Vector2(0f, 1f);
            _title.rectTransform.anchorMax = Vector2.one;
            _title.rectTransform.offsetMin = new Vector2(22f, -54f);
            _title.rectTransform.offsetMax = new Vector2(-22f, -12f);
            _title.alignment = TextAlignmentOptions.Center;

            _message = CreateText("Message", _panel.transform);
            SetMargins(_message.rectTransform, 22f, 16f, -22f, -60f);
            _message.alignment = TextAlignmentOptions.Center;
            _message.textWrappingMode = TextWrappingModes.Normal;
            _controls = CreateText("Controls", _panel.transform);
            _controls.rectTransform.anchorMin = Vector2.zero;
            _controls.rectTransform.anchorMax = new Vector2(1f, 0f);
            _controls.alignment = TextAlignmentOptions.Center;

            GameObject illustrationObject = new GameObject(
                "Illustration", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image));
            illustrationObject.transform.SetParent(_panel.transform, false);
            _illustration = illustrationObject.GetComponent<Image>();
            _illustration.raycastTarget = false;
            _illustration.preserveAspect = true;
            RectTransform illustrationRect = _illustration.rectTransform;
            illustrationRect.anchorMin = new Vector2(0f, 0.5f);
            illustrationRect.anchorMax = illustrationRect.anchorMin;
            illustrationRect.pivot = new Vector2(0f, 0.5f);
            illustrationRect.anchoredPosition = new Vector2(14f, 0f);
            illustrationRect.sizeDelta = new Vector2(110f, 110f);
        }

        /// <summary>
        /// Создаёт текст без перехвата игровых нажатий мышью.
        /// </summary>
        private static TextMeshProUGUI CreateText(string name, Transform parent)
        {
            GameObject textObject = new GameObject(
                name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            TextMeshProUGUI result = textObject.GetComponent<TextMeshProUGUI>();
            result.raycastTarget = false;
            return result;
        }

        /// <summary>
        /// Растягивает текст внутри панели с указанными отступами от её краёв.
        /// </summary>
        private static void SetMargins(
            RectTransform rect, float left, float bottom,
            float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(right, top);
        }
    }
}
