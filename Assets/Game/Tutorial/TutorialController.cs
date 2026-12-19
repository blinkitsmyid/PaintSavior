using System;
using System.Collections.Generic;

using Game.Items;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Запускает обучение, отслеживает активную группу заданий и передаёт обновления интерфейсу.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Controller")]
    public sealed class TutorialController : MonoBehaviour
    {
        [Header("Tutorial")]
        [SerializeField] private TutorialDefinition definition;
        [SerializeField, Min(1)] private int tasksPerGroup = 5;

        private readonly Dictionary<string, int[]> _conditionProgress =
            new Dictionary<string, int[]>();
        private readonly HashSet<string> _completedTasks =
            new HashSet<string>();
        private readonly List<(TutorialChapterDefinition Chapter, TutorialTaskDefinition Task)>
            _orderedTasks = new List<(TutorialChapterDefinition, TutorialTaskDefinition)>();

        private int _currentTaskIndex;
        private bool _isRunning;
        private bool _isCompleted;

        /// <summary>
        /// Сообщает о выполнении задания или смене группы; null означает завершение обучения.
        /// </summary>
        public event Action<TutorialChapterDefinition, TutorialTaskDefinition> CurrentTaskChanged;

        /// <summary>
        /// Передаёт интерфейсу новое значение счётчика одного из условий активной группы.
        /// </summary>
        public event Action<TutorialTaskDefinition, int, int> ConditionProgressChanged;

        /// <summary>
        /// Передаёт интерфейсу и контроллеру подсказок сообщение, которое нужно показать.
        /// </summary>
        public event Action<TutorialHintDefinition> HintRequested;

        /// <summary>
        /// Сообщает о выполнении задания, чтобы отдельный компонент мог выдать его награды.
        /// </summary>
        public event Action<TutorialRewardDefinition> RewardRequested;

        /// <summary>
        /// Возвращает, принимает ли контроллер сообщения от игровых наблюдателей.
        /// </summary>
        public bool IsRunning => _isRunning;

        /// <summary>
        /// Возвращает, выполнены ли все главы назначенного обучения.
        /// </summary>
        public bool IsCompleted => _isCompleted;

        /// <summary>
        /// Предоставляет интерфейсу назначенные главы в порядке прохождения заданий.
        /// </summary>
        public TutorialDefinition Definition => definition;

        /// <summary>
        /// Возвращает число заданий, доступных одновременно в списке дел.
        /// </summary>
        public int TasksPerGroup => Mathf.Max(1, tasksPerGroup);

        /// <summary>
        /// Возвращает главу первого незавершённого задания или null после окончания обучения.
        /// </summary>
        public TutorialChapterDefinition CurrentChapter =>
            TryGetCurrentTask(out TutorialChapterDefinition chapter, out _)
                ? chapter
                : null;

        /// <summary>
        /// Возвращает первое незавершённое задание активной группы или null после окончания.
        /// </summary>
        public TutorialTaskDefinition CurrentTask =>
            TryGetCurrentTask(out _, out TutorialTaskDefinition task)
                ? task
                : null;

        /// <summary>
        /// Запускает обучение или возобновляет его с текущего задания после включения объекта.
        /// </summary>
        private void OnEnable()
        {
            if (definition == null)
            {
                Debug.LogError(
                    $"{name}: назначь Tutorial Definition в Inspector.",
                    this
                );
                return;
            }

            if (_isCompleted)
            {
                return;
            }

            _isRunning = true;

            if (_conditionProgress.Count == 0 && !_isCompleted)
            {
                InitializeProgress();
            }

            if (TryGetCurrentTask(out _, out TutorialTaskDefinition task))
            {
                PublishHints(task, TutorialHintTrigger.TaskStarted);
                CurrentTaskChanged?.Invoke(CurrentChapter, task);
            }
            else if (_isCompleted)
            {
                CurrentTaskChanged?.Invoke(null, null);
            }
        }

        /// <summary>
        /// Приостанавливает обработку обучения, сохраняя прогресс до следующего включения объекта.
        /// </summary>
        private void OnDisable()
        {
            _isRunning = false;
        }

        /// <summary>
        /// Принимает событие от игрового наблюдателя для всех незавершённых заданий активной группы.
        /// </summary>
        public void ReportProgress(
            TutorialConditionType conditionType,
            int amount = 1,
            ItemDefinition item = null,
            string targetId = null)
        {
            if (!_isRunning || amount <= 0 || !TryGetActiveGroupRange(out int start, out int end))
            {
                return;
            }

            for (int taskIndex = start; taskIndex < end; taskIndex++)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) =
                    _orderedTasks[taskIndex];
                if (IsTaskCompleted(chapter.Id, task.Id))
                {
                    continue;
                }

                int[] progress = GetProgressForTask(chapter, task);
                bool changed = false;
                for (int index = 0; index < task.Conditions.Count; index++)
                {
                    TutorialConditionDefinition condition = task.Conditions[index];
                    if (!MatchesCondition(condition, conditionType, item, targetId) ||
                        progress[index] >= condition.RequiredAmount)
                    {
                        continue;
                    }

                    progress[index] = Mathf.Min(condition.RequiredAmount,
                        progress[index] + amount);
                    ConditionProgressChanged?.Invoke(task, index, progress[index]);
                    changed = true;
                }

                if (changed)
                {
                    PublishHints(task, TutorialHintTrigger.ConditionProgressed);
                    TryCompleteTask(chapter, task, progress);
                }
            }
        }

        /// <summary>
        /// Показывает подсказки о начале ситуации для незавершённых заданий активной группы.
        /// </summary>
        public void ReportSituationStarted()
        {
            if (!_isRunning || !TryGetActiveGroupRange(out int start, out int end))
            {
                return;
            }

            for (int index = start; index < end; index++)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) = _orderedTasks[index];
                if (!IsTaskCompleted(chapter.Id, task.Id))
                {
                    PublishHints(task, TutorialHintTrigger.SituationStarted);
                }
            }
        }

        /// <summary>
        /// Показывает подсказки об окончании ситуации для незавершённых заданий активной группы.
        /// </summary>
        public void ReportSituationEnded()
        {
            if (!_isRunning || !TryGetActiveGroupRange(out int start, out int end))
            {
                return;
            }

            for (int index = start; index < end; index++)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) = _orderedTasks[index];
                if (!IsTaskCompleted(chapter.Id, task.Id))
                {
                    PublishHints(task, TutorialHintTrigger.SituationEnded);
                }
            }
        }

        /// <summary>
        /// Обновляет условие наличия предмета во всех незавершённых заданиях активной группы.
        /// </summary>
        public void ReportInventoryAmount(
            ItemDefinition item,
            int currentAmount)
        {
            if (!_isRunning || item == null ||
                !TryGetActiveGroupRange(out int start, out int end))
            {
                return;
            }

            for (int taskIndex = start; taskIndex < end; taskIndex++)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) =
                    _orderedTasks[taskIndex];
                if (IsTaskCompleted(chapter.Id, task.Id))
                {
                    continue;
                }

                int[] progress = GetProgressForTask(chapter, task);
                bool changed = false;
                for (int index = 0; index < task.Conditions.Count; index++)
                {
                    TutorialConditionDefinition condition = task.Conditions[index];
                    if (condition == null ||
                        condition.ConditionType != TutorialConditionType.InventoryContainsItem ||
                        condition.Item != item)
                    {
                        continue;
                    }

                    int updatedAmount = Mathf.Clamp(currentAmount, 0,
                        condition.RequiredAmount);
                    if (progress[index] == updatedAmount)
                    {
                        continue;
                    }

                    progress[index] = updatedAmount;
                    ConditionProgressChanged?.Invoke(task, index, updatedAmount);
                    changed = true;
                }

                if (changed)
                {
                    PublishHints(task, TutorialHintTrigger.ConditionProgressed);
                    TryCompleteTask(chapter, task, progress);
                }
            }
        }

        /// <summary>
        /// Возвращает текущий прогресс условия для отображения счётчика в списке дел.
        /// </summary>
        public int GetConditionProgress(
            string chapterId,
            string taskId,
            int conditionIndex)
        {
            string taskKey = CreateTaskKey(chapterId, taskId);

            if (!_conditionProgress.TryGetValue(taskKey, out int[] progress) ||
                conditionIndex < 0 || conditionIndex >= progress.Length)
            {
                return 0;
            }

            return progress[conditionIndex];
        }

        /// <summary>
        /// Показывает интерфейсу, выполнено ли задание с указанным ID в заданной главе.
        /// </summary>
        public bool IsTaskCompleted(
            string chapterId,
            string taskId)
        {
            return _completedTasks.Contains(
                CreateTaskKey(chapterId, taskId)
            );
        }

        /// <summary>
        /// Проверяет, доступно ли незавершённое условие в текущей пятёрке заданий.
        /// </summary>
        public bool HasActiveCondition(
            TutorialConditionType conditionType,
            string targetId = null)
        {
            if (!_isRunning || !TryGetActiveGroupRange(out int start, out int end))
            {
                return false;
            }

            for (int taskIndex = start; taskIndex < end; taskIndex++)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) =
                    _orderedTasks[taskIndex];
                if (IsTaskCompleted(chapter.Id, task.Id))
                {
                    continue;
                }

                int[] progress = GetProgressForTask(chapter, task);
                for (int index = 0; index < task.Conditions.Count; index++)
                {
                    TutorialConditionDefinition condition = task.Conditions[index];
                    if (condition != null && condition.ConditionType == conditionType &&
                        progress[index] < condition.RequiredAmount &&
                        (string.IsNullOrWhiteSpace(condition.TargetId) ||
                         string.Equals(condition.TargetId, targetId, StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Создаёт чистое состояние прохождения и выбирает первое задание, которое нужно выполнить.
        /// </summary>
        private void InitializeProgress()
        {
            _conditionProgress.Clear();
            _completedTasks.Clear();
            _orderedTasks.Clear();
            _currentTaskIndex = 0;
            _isCompleted = false;

            for (int chapterIndex = 0;
                 chapterIndex < definition.Chapters.Count;
                 chapterIndex++)
            {
                TutorialChapterDefinition chapter = definition.Chapters[chapterIndex];

                if (chapter == null)
                {
                    continue;
                }

                for (int taskIndex = 0; taskIndex < chapter.Tasks.Count; taskIndex++)
                {
                    TutorialTaskDefinition task = chapter.Tasks[taskIndex];

                    if (task != null)
                    {
                        _orderedTasks.Add((chapter, task));
                        _conditionProgress[CreateTaskKey(chapter.Id, task.Id)] =
                            new int[task.Conditions.Count];
                    }
                }
            }

            MoveToNextTask();
        }

        /// <summary>
        /// Продвигает указатель до первого незавершённого задания в общем порядке глав.
        /// </summary>
        private void MoveToNextTask()
        {
            while (_currentTaskIndex < _orderedTasks.Count)
            {
                (TutorialChapterDefinition chapter, TutorialTaskDefinition task) =
                    _orderedTasks[_currentTaskIndex];
                if (!IsTaskCompleted(chapter.Id, task.Id))
                {
                    return;
                }

                _currentTaskIndex++;
            }

            _isCompleted = true;
            _isRunning = false;
        }

        /// <summary>
        /// Возвращает описание текущей главы и задания, если курс обучения ещё не завершён.
        /// </summary>
        private bool TryGetCurrentTask(
            out TutorialChapterDefinition chapter,
            out TutorialTaskDefinition task)
        {
            chapter = null;
            task = null;

            if (definition == null || _isCompleted ||
                _currentTaskIndex < 0 || _currentTaskIndex >= _orderedTasks.Count)
            {
                return false;
            }

            (chapter, task) = _orderedTasks[_currentTaskIndex];
            return true;
        }

        /// <summary>
        /// Возвращает границы активной группы по первому незавершённому заданию.
        /// </summary>
        private bool TryGetActiveGroupRange(out int start, out int end)
        {
            start = 0;
            end = 0;
            if (_isCompleted || _currentTaskIndex >= _orderedTasks.Count)
            {
                return false;
            }

            start = _currentTaskIndex / TasksPerGroup * TasksPerGroup;
            end = Mathf.Min(start + TasksPerGroup, _orderedTasks.Count);
            return true;
        }

        /// <summary>
        /// Проверяет тип, предмет и идентификатор цели события против настроенного условия.
        /// </summary>
        private bool MatchesCondition(
            TutorialConditionDefinition condition,
            TutorialConditionType conditionType,
            ItemDefinition item,
            string targetId)
        {
            if (condition == null || condition.ConditionType != conditionType ||
                conditionType == TutorialConditionType.InventoryContainsItem)
            {
                return false;
            }

            if (condition.Item != null && condition.Item != item)
            {
                return false;
            }

            return string.IsNullOrWhiteSpace(condition.TargetId) ||
                string.Equals(condition.TargetId, targetId, StringComparison.Ordinal);
        }

        /// <summary>
        /// Проверяет все условия задания и завершает его только после достижения каждого порога.
        /// </summary>
        private void TryCompleteTask(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task,
            int[] progress)
        {
            for (int index = 0; index < task.Conditions.Count; index++)
            {
                TutorialConditionDefinition condition = task.Conditions[index];

                if (condition == null || progress[index] < condition.RequiredAmount)
                {
                    return;
                }
            }

            string taskKey = CreateTaskKey(chapter.Id, task.Id);
            if (!_completedTasks.Add(taskKey))
            {
                return;
            }

            TutorialTaskDefinition previousTask = CurrentTask;
            MoveToNextTask();

            PublishHints(task, TutorialHintTrigger.TaskCompleted);

            for (int index = 0; index < task.Rewards.Count; index++)
            {
                TutorialRewardDefinition reward = task.Rewards[index];

                if (reward != null && reward.Item != null)
                {
                    RewardRequested?.Invoke(reward);
                }
            }

            if (TryGetCurrentTask(out TutorialChapterDefinition nextChapter,
                    out TutorialTaskDefinition nextTask))
            {
                if (nextTask != previousTask)
                {
                    PublishHints(nextTask, TutorialHintTrigger.TaskStarted);
                }

                CurrentTaskChanged?.Invoke(nextChapter, nextTask);
            }
            else
            {
                CurrentTaskChanged?.Invoke(null, null);
            }
        }

        /// <summary>
        /// Передаёт подписчикам подсказки задания, настроенные на указанное событие.
        /// </summary>
        private void PublishHints(
            TutorialTaskDefinition task,
            TutorialHintTrigger trigger)
        {
            for (int index = 0; index < task.Hints.Count; index++)
            {
                TutorialHintDefinition hint = task.Hints[index];

                if (hint != null && hint.Trigger == trigger)
                {
                    HintRequested?.Invoke(hint);
                }
            }
        }

        /// <summary>
        /// Возвращает массив счётчиков условий по постоянному ключу главы и задания.
        /// </summary>
        private int[] GetProgressForTask(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            string taskKey = CreateTaskKey(chapter.Id, task.Id);

            if (_conditionProgress.TryGetValue(taskKey, out int[] progress))
            {
                return progress;
            }

            progress = new int[task.Conditions.Count];
            _conditionProgress.Add(taskKey, progress);
            return progress;
        }

        /// <summary>
        /// Создаёт ключ состояния задания из ID главы и задания.
        /// </summary>
        private static string CreateTaskKey(
            string chapterId,
            string taskId)
        {
            return $"{chapterId ?? string.Empty}/{taskId ?? string.Empty}";
        }
    }
}
