using System;
using System.Collections.Generic;

using Game.Items;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Запускает обучение на сцене, отслеживает текущие задания и передаёт обновления интерфейсу.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Controller")]
    public sealed class TutorialController : MonoBehaviour
    {
        [Header("Tutorial")]
        [SerializeField] private TutorialDefinition definition;

        private readonly Dictionary<string, int[]> _conditionProgress =
            new Dictionary<string, int[]>();
        private readonly HashSet<string> _completedTasks =
            new HashSet<string>();

        private int _chapterIndex;
        private int _taskIndex;
        private bool _isRunning;
        private bool _isCompleted;

        /// <summary>
        /// Сообщает об изменении текущего задания; null означает, что обучение завершено.
        /// </summary>
        public event Action<TutorialChapterDefinition, TutorialTaskDefinition> CurrentTaskChanged;

        /// <summary>
        /// Передаёт интерфейсу новое значение счётчика одного из условий текущего задания.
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
        /// Возвращает текущую главу или null, если её нет либо обучение закончено.
        /// </summary>
        public TutorialChapterDefinition CurrentChapter =>
            TryGetCurrentTask(out TutorialChapterDefinition chapter, out _)
                ? chapter
                : null;

        /// <summary>
        /// Возвращает текущее задание или null, если все главы выполнены.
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
        /// Принимает событие от игрового наблюдателя и увеличивает подходящие счётчики активного задания.
        /// </summary>
        public void ReportProgress(
            TutorialConditionType conditionType,
            int amount = 1,
            ItemDefinition item = null,
            string targetId = null)
        {
            if (!_isRunning || amount <= 0 ||
                !TryGetCurrentTask(out _, out TutorialTaskDefinition task))
            {
                return;
            }

            int[] progress = GetProgressForTask(task);
            bool changed = false;

            for (int index = 0; index < task.Conditions.Count; index++)
            {
                TutorialConditionDefinition condition = task.Conditions[index];

                if (!MatchesCondition(condition, conditionType, item, targetId))
                {
                    continue;
                }

                progress[index] += Mathf.Min(
                    condition.RequiredAmount - progress[index],
                    amount
                );
                ConditionProgressChanged?.Invoke(
                    task,
                    index,
                    progress[index]
                );
                changed = true;
            }

            if (!changed)
            {
                return;
            }

            PublishHints(task, TutorialHintTrigger.ConditionProgressed);
            TryCompleteCurrentTask(task, progress);
        }

        /// <summary>
        /// Показывает подсказки о начале ситуации для текущего задания, например о приближении овцы к воде.
        /// </summary>
        public void ReportSituationStarted()
        {
            if (_isRunning && TryGetCurrentTask(out _, out TutorialTaskDefinition task))
            {
                PublishHints(task, TutorialHintTrigger.SituationStarted);
            }
        }

        /// <summary>
        /// Показывает подсказки об окончании ситуации для текущего задания.
        /// </summary>
        public void ReportSituationEnded()
        {
            if (_isRunning && TryGetCurrentTask(out _, out TutorialTaskDefinition task))
            {
                PublishHints(task, TutorialHintTrigger.SituationEnded);
            }
        }

        /// <summary>
        /// Устанавливает текущий остаток предмета для условия наличия этого предмета в инвентаре.
        /// </summary>
        public void ReportInventoryAmount(
            ItemDefinition item,
            int currentAmount)
        {
            if (!_isRunning || item == null ||
                !TryGetCurrentTask(out _, out TutorialTaskDefinition task))
            {
                return;
            }

            int[] progress = GetProgressForTask(task);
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

                int updatedAmount = Mathf.Clamp(
                    currentAmount,
                    0,
                    condition.RequiredAmount
                );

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
                TryCompleteCurrentTask(task, progress);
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
        /// Создаёт чистое состояние прохождения и выбирает первое задание, которое нужно выполнить.
        /// </summary>
        private void InitializeProgress()
        {
            _conditionProgress.Clear();
            _completedTasks.Clear();
            _chapterIndex = 0;
            _taskIndex = 0;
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

                    if (task != null && !string.IsNullOrWhiteSpace(task.Id))
                    {
                        _conditionProgress[CreateTaskKey(chapter.Id, task.Id)] =
                            new int[task.Conditions.Count];
                    }
                }
            }

            MoveToNextTask();
        }

        /// <summary>
        /// Находит первое незавершённое задание, переходя к следующей главе при необходимости.
        /// </summary>
        private void MoveToNextTask()
        {
            while (_chapterIndex < definition.Chapters.Count)
            {
                TutorialChapterDefinition chapter = definition.Chapters[_chapterIndex];

                if (chapter == null || chapter.Tasks.Count == 0)
                {
                    _chapterIndex++;
                    _taskIndex = 0;
                    continue;
                }

                if (_taskIndex < chapter.Tasks.Count)
                {
                    TutorialTaskDefinition task = chapter.Tasks[_taskIndex];

                    if (task != null)
                    {
                        return;
                    }

                    _taskIndex++;
                    continue;
                }

                _chapterIndex++;
                _taskIndex = 0;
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
                _chapterIndex < 0 || _chapterIndex >= definition.Chapters.Count)
            {
                return false;
            }

            chapter = definition.Chapters[_chapterIndex];

            if (chapter == null || _taskIndex < 0 || _taskIndex >= chapter.Tasks.Count)
            {
                chapter = null;
                return false;
            }

            task = chapter.Tasks[_taskIndex];
            return task != null;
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
        private void TryCompleteCurrentTask(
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

            string taskKey = CreateTaskKey(CurrentChapter.Id, task.Id);
            _completedTasks.Add(taskKey);
            _taskIndex++;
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

            if (TryGetCurrentTask(out TutorialChapterDefinition chapter,
                    out TutorialTaskDefinition nextTask))
            {
                PublishHints(nextTask, TutorialHintTrigger.TaskStarted);
                CurrentTaskChanged?.Invoke(chapter, nextTask);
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
            TutorialTaskDefinition task)
        {
            string taskKey = CreateTaskKey(CurrentChapter.Id, task.Id);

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
