using System;
using System.Collections;
using System.Collections.Generic;
using Game.Audio;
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
        [SerializeField] private AudioService audioService;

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
        [SerializeField] private Vector2 controlIconSize = new Vector2(86f, 42f);
        [SerializeField, Min(1f)] private float wasdIconScale = 1.35f;
        [SerializeField, Min(0f)] private float controlTextGap = 12f;
        [SerializeField, Min(1f)] private float titleFontSize = 27f;
        [SerializeField, Min(1f)] private float messageFontSize = 21f;

        private readonly Queue<TutorialHintDefinition> _pendingHints =
            new Queue<TutorialHintDefinition>();
        private GameObject _panel;
        private Image _panelImage;
        private Image _illustration;
        private TMP_Text _title;
        private TMP_Text _message;
        private RectTransform _controlsRoot;
        private readonly List<RectTransform> _controlRows = new List<RectTransform>();
        private readonly List<Image> _controlIcons = new List<Image>();
        private readonly List<TMP_Text> _controlLabels = new List<TMP_Text>();
        private Coroutine _displayRoutine;
        private TutorialHintDefinition _currentHint;
        private TutorialTaskDefinition _shownTask;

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
            if (audioService == null)
            {
                audioService = FindFirstObjectByType<AudioService>();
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
            tutorialController.CurrentTaskChanged += OnCurrentTaskChanged;
            TutorialTaskDefinition task = tutorialController.CurrentTask;
            _shownTask = task;
            QueueTaskHints(task, TutorialHintTrigger.TaskStarted);
        }

        /// <summary>
        /// Удаляет очередь подсказок и подписку при отключении режима обучения.
        /// </summary>
        private void OnDisable()
        {
            if (tutorialController != null)
            {
                tutorialController.HintRequested -= OnHintRequested;
                tutorialController.CurrentTaskChanged -= OnCurrentTaskChanged;
            }

            if (_displayRoutine != null)
            {
                StopCoroutine(_displayRoutine);
                _displayRoutine = null;
            }

            _pendingHints.Clear();
            _shownTask = null;
            _currentHint = null;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        /// <summary>
        /// Сбрасывает устаревшие сообщения и показывает подсказки нового задания без ожидания старой очереди.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            if (ReferenceEquals(_shownTask, task))
            {
                return;
            }

            TutorialTaskDefinition previousTask = _shownTask;
            _shownTask = task;
            if (_displayRoutine != null)
            {
                StopCoroutine(_displayRoutine);
                _displayRoutine = null;
            }

            _pendingHints.Clear();
            _currentHint = null;
            _panel.SetActive(false);

            if (!QueueTaskHints(task, TutorialHintTrigger.TaskStarted))
            {
                QueueTaskHints(previousTask, TutorialHintTrigger.TaskCompleted);
            }
        }

        /// <summary>
        /// Добавляет все сообщения одного события задания, сохраняя их порядок внутри текущего шага.
        /// </summary>
        private bool QueueTaskHints(TutorialTaskDefinition task, TutorialHintTrigger trigger)
        {
            if (task == null)
            {
                return false;
            }

            bool found = false;
            foreach (TutorialHintDefinition hint in task.Hints)
            {
                if (hint == null || hint.Trigger != trigger)
                {
                    continue;
                }

                OnHintRequested(hint);
                found = true;
            }

            return found;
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
        /// Проигрывает настроенный сигнал перед подсказкой и оставляет последнее сообщение до смены задания.
        /// </summary>
        private IEnumerator DisplayHints()
        {
            while (_pendingHints.Count > 0)
            {
                TutorialHintDefinition hint = _pendingHints.Dequeue();
                if (hint.Sound != null && hint.DelayBeforeSound > 0f)
                {
                    yield return new WaitForSecondsRealtime(hint.DelayBeforeSound);
                }

                bool soundStarted = hint.Sound != null && audioService != null &&
                    audioService.TryPlay(hint.Sound, Vector3.zero);
                if (soundStarted && hint.DelayAfterSound > 0f)
                {
                    yield return new WaitForSecondsRealtime(hint.DelayAfterSound);
                }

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

            _displayRoutine = null;
        }

        /// <summary>
        /// Заполняет подсказку и размещает текст с управлением компактно в короткой панели.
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
            }
            _title.rectTransform.offsetMin = new Vector2(contentPadding, -headerHeight);
            _title.rectTransform.offsetMax = new Vector2(-contentPadding, -4f);
            bool hasControls = !string.IsNullOrWhiteSpace(hint.ControlsText);
            string[] controlLines = hasControls ? hint.ControlsText.Split('\n') : Array.Empty<string>();
            float controlHeight = controlLines.Length * controlRowHeight;
            _controlsRoot.gameObject.SetActive(hasControls);
            UpdateControlRows(controlLines);

            _illustration.sprite = hint.Illustration;
            _illustration.gameObject.SetActive(hint.Illustration != null);

            float messageLeft = hint.Illustration != null ? 140f : contentPadding;
            if (hint.LargePanel)
            {
                _controlsRoot.offsetMin = new Vector2(contentPadding, contentPadding);
                _controlsRoot.offsetMax = new Vector2(-contentPadding,
                    contentPadding + controlHeight);
                SetMargins(_message.rectTransform, messageLeft,
                    contentPadding + controlHeight, -contentPadding,
                    -headerHeight - 12f);
            }
            else
            {
                Vector2 panelDimensions = _panelImage.rectTransform.sizeDelta;
                float messageWidth = Mathf.Max(1f,
                    panelDimensions.x - messageLeft - contentPadding);
                float messageHeight = Mathf.Ceil(
                    _message.GetPreferredValues(hint.Message, messageWidth, 0f).y) + 4f;
                float gap = hasControls ? 12f : 0f;
                float availableHeight = panelDimensions.y - headerHeight - 12f -
                    contentPadding;
                float blockHeight = messageHeight + gap + controlHeight;
                float top = headerHeight + 12f +
                    Mathf.Max(0f, (availableHeight - blockHeight) * 0.5f);
                float messageBottom = panelDimensions.y - top - messageHeight;

                SetMargins(_message.rectTransform, messageLeft, messageBottom,
                    -contentPadding, -top);
                float controlsBottom = messageBottom - gap - controlHeight;
                _controlsRoot.offsetMin = new Vector2(contentPadding, controlsBottom);
                _controlsRoot.offsetMax = new Vector2(-contentPadding,
                    controlsBottom + controlHeight);
            }
            _panel.SetActive(true);
        }

        /// <summary>
        /// Распознаёт клавиши и выравнивает их спрайты по общей центральной колонке.
        /// </summary>
        private void UpdateControlRows(string[] lines)
        {
            while (_controlRows.Count < lines.Length)
            {
                CreateControlRow();
            }

            float iconSlotWidth = Mathf.Max(1f, controlIconSize.x);
            float maximumLabelWidth = Mathf.Max(1f,
                _panelImage.rectTransform.sizeDelta.x - contentPadding * 2f -
                iconSlotWidth - controlTextGap);
            float widestLabel = 0f;
            for (int index = 0; index < _controlRows.Count; index++)
            {
                bool visible = index < lines.Length && !string.IsNullOrWhiteSpace(lines[index]);
                _controlRows[index].gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                string line = lines[index].Trim();
                int separator = line.IndexOf('—');
                if (separator < 0)
                {
                    separator = line.IndexOf('–');
                }
                if (separator < 0)
                {
                    separator = line.IndexOf('-');
                }
                string key = separator >= 0 ? line.Substring(0, separator).Trim() : line;
                Sprite icon = theme != null ? theme.GetControlIcon(key) : null;
                Image image = _controlIcons[index];
                image.sprite = icon;
                image.gameObject.SetActive(icon != null);
                bool isWasd = string.Equals(key, "WASD", StringComparison.OrdinalIgnoreCase);
                float iconHeight = isWasd
                    ? Mathf.Clamp(controlIconSize.y * wasdIconScale,
                        1f, controlRowHeight * 1.2f)
                    : Mathf.Clamp(controlIconSize.y, 1f, controlRowHeight);
                float iconWidth = icon != null && icon.rect.height > 0f
                    ? Mathf.Min(Mathf.Max(1f, controlIconSize.x),
                        iconHeight * icon.rect.width / icon.rect.height)
                    : 0f;
                image.rectTransform.sizeDelta = new Vector2(
                    iconWidth,
                    iconHeight);

                TMP_Text label = _controlLabels[index];
                label.text = icon != null && separator >= 0
                    ? line.Substring(separator + 1).Trim()
                    : line;
                label.color = theme != null ? theme.textColor : messageColor;
                label.fontSize = messageFontSize;
                if (theme != null)
                {
                    label.font = theme.BodyFont;
                }
                else if (font != null)
                {
                    label.font = font;
                }

                float labelWidth = Mathf.Min(
                    label.GetPreferredValues(label.text).x,
                    maximumLabelWidth);
                label.rectTransform.sizeDelta = new Vector2(labelWidth, controlRowHeight);
                if (icon != null)
                {
                    widestLabel = Mathf.Max(widestLabel, labelWidth);
                }
                _controlRows[index].sizeDelta = new Vector2(0f, controlRowHeight);
                _controlRows[index].anchoredPosition =
                    new Vector2(0f, (lines.Length - index - 1) * controlRowHeight);
            }

            float groupWidth = iconSlotWidth + controlTextGap + widestLabel;
            for (int index = 0; index < lines.Length; index++)
            {
                if (!_controlRows[index].gameObject.activeSelf)
                {
                    continue;
                }

                RectTransform iconRect = _controlIcons[index].rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.anchoredPosition = new Vector2(
                    -groupWidth * 0.5f + iconSlotWidth * 0.5f, 0f);

                RectTransform labelRect = _controlLabels[index].rectTransform;
                labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0.5f);
                labelRect.pivot = new Vector2(0f, 0.5f);
                labelRect.anchoredPosition = new Vector2(
                    _controlIcons[index].gameObject.activeSelf
                        ? -groupWidth * 0.5f + iconSlotWidth + controlTextGap
                        : -labelRect.sizeDelta.x * 0.5f,
                    0f);
            }
        }

        /// <summary>
        /// Создаёт строку управления с изображением клавиши и отдельной подписью.
        /// </summary>
        private void CreateControlRow()
        {
            GameObject rowObject = new GameObject("Control row", typeof(RectTransform));
            RectTransform row = rowObject.GetComponent<RectTransform>();
            row.SetParent(_controlsRoot, false);
            row.anchorMin = Vector2.zero;
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);

            GameObject iconObject = new GameObject(
                "Key icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Image icon = iconObject.GetComponent<Image>();
            icon.transform.SetParent(row, false);
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = controlIconSize;

            TMP_Text label = CreateText("Action", row);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMax = Vector2.zero;

            _controlRows.Add(row);
            _controlIcons.Add(icon);
            _controlLabels.Add(label);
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
            GameObject controlsObject = new GameObject("Controls", typeof(RectTransform));
            controlsObject.transform.SetParent(_panel.transform, false);
            _controlsRoot = controlsObject.GetComponent<RectTransform>();
            _controlsRoot.anchorMin = Vector2.zero;
            _controlsRoot.anchorMax = new Vector2(1f, 0f);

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
