using System.Collections.Generic;

using Game.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает группы задач обучения, которые можно выполнять в произвольном порядке.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TaskTabUI : MonoBehaviour
    {
        [Header("Tutorial")]
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private RectTransform taskContainer;
        [SerializeField] private TaskRowUI rowTemplate;
        [SerializeField] private GameUITheme theme;
        [SerializeField] private bool showChapterTitle;
        [SerializeField, Min(30f)] private float rowHeight = 60f;
        [SerializeField, Min(0)] private int minimumVisibleRows = 5;
        [SerializeField, Min(20f)] private float headerHeight = 76f;

        [Header("Panel")]
        [SerializeField] private Image panelImage;
        [SerializeField] private Image headerImage;
        [SerializeField] private Sprite panelBackground;
        [SerializeField] private Sprite headerBackground;
        [SerializeField] private Color panelColor = new Color(1f, 0.91f, 0.78f);
        [SerializeField] private Color headerColor = new Color(0.55f, 0.32f, 0.18f);
        [SerializeField] private Vector2 panelSize = new Vector2(380f, 340f);
        [SerializeField] private Vector2 panelOffset = new Vector2(20f, -20f);

        [Header("Text")]
        [SerializeField] private TMP_Text chapterText;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Color titleColor = Color.white;
        [SerializeField] private Color taskTextColor = new Color(0.38f, 0.23f, 0.15f);
        [SerializeField, Min(1f)] private float titleFontSize = 25f;
        [SerializeField, Min(1f)] private float taskFontSize = 20f;

        [Header("Task Rows")]
        [SerializeField] private Sprite taskBackground;
        [SerializeField] private Color taskBackgroundColor = Color.clear;
        [SerializeField, Range(0f, 1f)] private float completedAlpha = 0.45f;
        [SerializeField, Range(0f, 1f)] private float pendingAlpha = 0.7f;

        private readonly List<TaskRowUI> _rows = new List<TaskRowUI>();
        private readonly List<(TutorialChapterDefinition Chapter, TutorialTaskDefinition Task)> _visibleTasks =
            new List<(TutorialChapterDefinition, TutorialTaskDefinition)>();
        private int _shownGroupStart = -1;
        private int TasksPerGroup => tutorialController != null
            ? tutorialController.TasksPerGroup
            : 5;

        /// <summary>
        /// Находит контроллер обучения на родительском объекте, если ссылка не задана вручную.
        /// </summary>
        private void Awake()
        {
            GameUIEditorLayout editorLayout = FindFirstObjectByType<GameUIEditorLayout>();
            if (editorLayout != null && editorLayout.Tasks != null)
            {
                panelSize = editorLayout.Tasks.sizeDelta;
                panelOffset = editorLayout.Tasks.anchoredPosition;
            }
            if (tutorialController == null)
            {
                tutorialController = GetComponentInParent<TutorialController>();
            }

            if (panelImage == null || taskContainer == null || rowTemplate == null)
            {
                BuildPanel();
            }

            if (rowTemplate != null)
            {
                rowTemplate.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Подписывается на изменение прогресса и сразу восстанавливает текущую группу задач.
        /// </summary>
        private void OnEnable()
        {
            if (tutorialController == null)
            {
                Debug.LogWarning($"{name}: назначь Tutorial Controller в Inspector.", this);
                return;
            }

            tutorialController.CurrentTaskChanged += OnCurrentTaskChanged;
            tutorialController.ConditionProgressChanged += OnConditionProgressChanged;
            Refresh();
        }

        /// <summary>
        /// Отписывается от событий обучения при выключении панели.
        /// </summary>
        private void OnDisable()
        {
            if (tutorialController == null)
            {
                return;
            }

            tutorialController.CurrentTaskChanged -= OnCurrentTaskChanged;
            tutorialController.ConditionProgressChanged -= OnConditionProgressChanged;
        }

        /// <summary>
        /// Обновляет список при смене задания или переходе к следующей группе.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            Refresh();
        }

        /// <summary>
        /// Обновляет отображаемый счётчик после изменения одного из условий задания.
        /// </summary>
        private void OnConditionProgressChanged(
            TutorialTaskDefinition task,
            int conditionIndex,
            int amount)
        {
            RefreshRows();
        }

        /// <summary>
        /// Обновляет фон, шрифт и группу задач из состояния контроллера обучения.
        /// </summary>
        private void Refresh()
        {
            ApplyAppearance();

            TutorialDefinition definition = tutorialController.Definition;

            if (definition == null || !SelectVisibleTasks(definition, out int groupStart))
            {
                if (chapterText != null)
                {
                    chapterText.text = tutorialController.IsCompleted
                        ? "Все дела выполнены"
                        : "Список дел";
                }

                ClearRows();
                return;
            }

            if (chapterText != null)
            {
                TutorialChapterDefinition firstChapter = _visibleTasks[0].Chapter;
                TutorialChapterDefinition lastChapter = _visibleTasks[_visibleTasks.Count - 1].Chapter;
                chapterText.text = tutorialController.IsCompleted
                    ? "Все дела выполнены"
                    : showChapterTitle && firstChapter == lastChapter &&
                      !string.IsNullOrWhiteSpace(firstChapter.Title)
                        ? firstChapter.Title
                        : "Список дел";
            }

            if (_shownGroupStart != groupStart ||
                _rows.Count != Mathf.Max(minimumVisibleRows, TasksPerGroup))
            {
                BuildRows(groupStart);
            }

            RefreshRows();
        }

        /// <summary>
        /// Находит текущую группу в общем порядке глав и пропускает пустые задания.
        /// </summary>
        private bool SelectVisibleTasks(TutorialDefinition definition, out int groupStart)
        {
            _visibleTasks.Clear();
            groupStart = 0;
            int taskCount = 0;
            int currentIndex = -1;
            TutorialTaskDefinition currentTask = tutorialController.CurrentTask;
            TutorialChapterDefinition currentChapter = tutorialController.CurrentChapter;

            foreach (TutorialChapterDefinition chapter in definition.Chapters)
            {
                if (chapter == null) continue;
                foreach (TutorialTaskDefinition task in chapter.Tasks)
                {
                    if (task == null) continue;
                    if (chapter == currentChapter && task == currentTask)
                        currentIndex = taskCount;
                    taskCount++;
                }
            }

            if (taskCount == 0) return false;
            if (tutorialController.IsCompleted) currentIndex = taskCount - 1;
            groupStart = Mathf.Max(0, currentIndex) / TasksPerGroup * TasksPerGroup;

            int orderedIndex = 0;
            foreach (TutorialChapterDefinition chapter in definition.Chapters)
            {
                if (chapter == null) continue;
                foreach (TutorialTaskDefinition task in chapter.Tasks)
                {
                    if (task == null) continue;
                    if (orderedIndex++ < groupStart) continue;
                    if (_visibleTasks.Count == TasksPerGroup) return true;
                    _visibleTasks.Add((chapter, task));
                }
            }

            return _visibleTasks.Count > 0;
        }

        /// <summary>
        /// Создаёт постоянное количество строк для текущей группы из шаблона префаба.
        /// </summary>
        private void BuildRows(int groupStart)
        {
            ClearRows();
            _shownGroupStart = groupStart;

            if (rowTemplate == null || taskContainer == null)
            {
                Debug.LogWarning($"{name}: назначь Task Container и Row Template.", this);
                return;
            }

            for (int index = 0; index < Mathf.Max(minimumVisibleRows, TasksPerGroup); index++)
            {
                TaskRowUI row = Instantiate(rowTemplate, taskContainer);
                row.gameObject.SetActive(true);
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, rowHeight);
                row.GetComponent<LayoutElement>().preferredHeight = rowHeight;
                row.SetTheme(theme);
                row.SetAppearance(
                    font,
                    taskBackground,
                    taskTextColor,
                    taskBackgroundColor,
                    taskFontSize
                );
                _rows.Add(row);
            }
        }

        /// <summary>
        /// Отображает все незавершённые строки группы как доступные и обновляет их счётчики.
        /// </summary>
        private void RefreshRows()
        {
            if (_visibleTasks.Count == 0 || tutorialController == null)
            {
                return;
            }

            for (int index = 0; index < _rows.Count; index++)
            {
                if (index >= _visibleTasks.Count)
                {
                    _rows[index].gameObject.SetActive(false);
                    continue;
                }

                _rows[index].gameObject.SetActive(true);
                TutorialChapterDefinition chapter = _visibleTasks[index].Chapter;
                TutorialTaskDefinition task = _visibleTasks[index].Task;

                bool completed = tutorialController.IsTaskCompleted(
                    chapter.Id,
                    task.Id
                );
                bool active = !completed && tutorialController.IsRunning;
                string text = string.IsNullOrWhiteSpace(task.ChecklistText)
                    ? "Новое задание"
                    : task.ChecklistText;

                if (active && !completed)
                {
                    text = AppendCounter(text, chapter, task);
                }

                _rows[index].SetState(
                    text,
                    completed,
                    active,
                    completedAlpha,
                    pendingAlpha
                );
            }
        }

        /// <summary>
        /// Добавляет к задаче счётчик первого условия, требующего нескольких действий.
        /// </summary>
        private string AppendCounter(
            string text,
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            for (int index = 0; index < task.Conditions.Count; index++)
            {
                TutorialConditionDefinition condition = task.Conditions[index];

                if (condition == null || condition.RequiredAmount <= 1)
                {
                    continue;
                }

                int progress = tutorialController.GetConditionProgress(
                    chapter.Id,
                    task.Id,
                    index
                );

                return $"{text} {progress}/{condition.RequiredAmount}";
            }

            return text;
        }

        /// <summary>
        /// Удаляет созданные строки, сохраняя исходный шаблон префаба.
        /// </summary>
        private void ClearRows()
        {
            foreach (TaskRowUI row in _rows)
            {
                if (row != null)
                {
                    row.gameObject.SetActive(false);
                    Destroy(row.gameObject);
                }
            }

            _rows.Clear();
            _shownGroupStart = -1;
        }

        /// <summary>
        /// Создаёт канвас, заголовок, прокручиваемый список и шаблон строки для префаба панели.
        /// </summary>
        private void BuildPanel()
        {
            GameObject canvasObject = new GameObject(
                "TaskTabCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panel = CreateImage("TaskTabPanel", canvasObject.transform);
            panelImage = panel.GetComponent<Image>();
            panelImage.raycastTarget = false;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = panelOffset;
            panelRect.sizeDelta = panelSize;

            GameObject header = CreateImage("Header", panel.transform);
            headerImage = header.GetComponent<Image>();
            headerImage.raycastTarget = false;
            SetStretch(header.GetComponent<RectTransform>(),
                new Vector2(0f, 1f), new Vector2(0f, -62f), Vector2.zero);

            chapterText = CreateText("ChapterTitle", header.transform);
            SetStretch(chapterText.rectTransform, Vector2.zero,
                new Vector2(12f, 0f), new Vector2(-12f, 0f));
            chapterText.alignment = TextAlignmentOptions.Center;

            GameObject scrollObject = new GameObject(
                "TaskScrollView", typeof(RectTransform),
                typeof(Image), typeof(ScrollRect));
            scrollObject.transform.SetParent(panel.transform, false);
            SetStretch(scrollObject.GetComponent<RectTransform>(), Vector2.zero,
                new Vector2(22f, 30f), new Vector2(-22f, -headerHeight - 10f));
            scrollObject.GetComponent<Image>().color =
                new Color(1f, 1f, 1f, 0.001f);

            GameObject viewportObject = new GameObject(
                "Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObject.transform.SetParent(scrollObject.transform, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            SetStretch(viewport, Vector2.zero, Vector2.zero, Vector2.zero);

            GameObject contentObject = new GameObject(
                "Tasks", typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            taskContainer = contentObject.GetComponent<RectTransform>();
            taskContainer.anchorMin = new Vector2(0f, 1f);
            taskContainer.anchorMax = new Vector2(1f, 1f);
            taskContainer.pivot = new Vector2(0.5f, 1f);
            taskContainer.anchoredPosition = Vector2.zero;
            taskContainer.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = taskContainer;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            GameObject rowObject = CreateImage("TaskRowTemplate", taskContainer);
            Image rowImage = rowObject.GetComponent<Image>();
            rowImage.raycastTarget = false;
            CanvasGroup group = rowObject.AddComponent<CanvasGroup>();
            rowObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            rowTemplate = rowObject.AddComponent<TaskRowUI>();

            TMP_Text checkmark = CreateText("Checkmark", rowObject.transform);
            RectTransform checkRect = checkmark.rectTransform;
            checkRect.anchorMin = new Vector2(0f, 0.5f);
            checkRect.anchorMax = new Vector2(0f, 0.5f);
            checkRect.pivot = new Vector2(0f, 0.5f);
            checkRect.anchoredPosition = new Vector2(8f, 0f);
            checkRect.sizeDelta = new Vector2(32f, 45f);
            checkmark.text = "✓";
            checkmark.fontSize = 29f;
            checkmark.alignment = TextAlignmentOptions.Center;

            TMP_Text taskText = CreateText("TaskText", rowObject.transform);
            SetStretch(taskText.rectTransform, Vector2.zero,
                new Vector2(42f, 4f), new Vector2(-8f, -4f));
            taskText.alignment = TextAlignmentOptions.MidlineLeft;
            taskText.textWrappingMode = TextWrappingModes.Normal;
            rowTemplate.Initialize(taskText, checkmark, rowImage, group);
        }

        /// <summary>
        /// Создаёт изображение с RectTransform под указанным родителем.
        /// </summary>
        private static GameObject CreateImage(string name, Transform parent)
        {
            GameObject result = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            result.transform.SetParent(parent, false);
            return result;
        }

        /// <summary>
        /// Создаёт текстовый элемент, который не перехватывает нажатия и прокрутку списка.
        /// </summary>
        private static TextMeshProUGUI CreateText(string name, Transform parent)
        {
            GameObject result = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            result.transform.SetParent(parent, false);
            TextMeshProUGUI text = result.GetComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// Растягивает UI-элемент между указанными якорями с отступами.
        /// </summary>
        private static void SetStretch(
            RectTransform rect,
            Vector2 minAnchor,
            Vector2 minOffset,
            Vector2 maxOffset)
        {
            rect.anchorMin = minAnchor;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = minOffset;
            rect.offsetMax = maxOffset;
        }

        /// <summary>
        /// Применяет параметры панели и заголовка, доступные в Inspector.
        /// </summary>
        private void ApplyAppearance()
        {
            if (theme != null)
            {
                panelBackground = theme.tasks;
                panelColor = Color.white;
                headerColor = Color.clear;
                font = theme.BodyFont;
                taskTextColor = theme.textColor;
            }
            ApplyImage(panelImage, panelBackground, panelColor);
            ApplyImage(headerImage, headerBackground, headerColor);

            if (panelImage != null)
            {
                RectTransform panelRect = panelImage.rectTransform;
                panelRect.sizeDelta = panelSize;
                panelRect.anchoredPosition = panelOffset;
            }

            if (chapterText == null)
            {
                return;
            }

            if (font != null)
            {
                chapterText.font = theme != null ? theme.TitleFont : font;
            }

            if (headerImage != null)
                headerImage.rectTransform.offsetMin = new Vector2(0f, -headerHeight);

            chapterText.fontSize = titleFontSize;
            chapterText.color = titleColor;
        }

        /// <summary>
        /// Обновляет размеры списка в Play Mode, сохраняя выполненные задания контроллера.
        /// </summary>
        [ContextMenu("Apply Layout (Play Mode)")]
        private void ApplyLayout()
        {
            if (!Application.isPlaying || panelImage == null) return;
            GameObject previousCanvas = panelImage.canvas.gameObject;
            ClearRows();
            _shownGroupStart = -1;
            previousCanvas.SetActive(false);
            Destroy(previousCanvas);
            BuildPanel();
            rowTemplate.gameObject.SetActive(false);
            Refresh();
        }

        /// <summary>
        /// Назначает спрайт и цвет фона, поддерживая рамки с настроенными границами.
        /// </summary>
        private static void ApplyImage(
            Image image,
            Sprite sprite,
            Color color)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0f
                ? Image.Type.Sliced
                : Image.Type.Simple;
            image.color = color;
        }
    }
}
