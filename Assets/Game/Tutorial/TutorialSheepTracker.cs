using Game.Paint;
using Game.Sheep.AI;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Выбирает первую встреченную или поражённую овцу и отслеживает действия с ней.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialController))]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Sheep Tracker")]
    public sealed class TutorialSheepTracker : MonoBehaviour
    {
        [SerializeField] private string targetId = "sheep";

        private TutorialController _tutorialController;
        private SheepPaintController _foundSheep;
        private SheepBrain _foundSheepBrain;
        private SheepPaintCoverage _foundSheepCoverage;

        /// <summary>
        /// Получает контроллер текущего прохождения с того же объекта.
        /// </summary>
        private void Awake()
        {
            _tutorialController = GetComponent<TutorialController>();
        }

        /// <summary>
        /// Возобновляет наблюдение за найденной овцой после включения обучения.
        /// </summary>
        private void OnEnable()
        {
            if (_tutorialController != null)
            {
                _tutorialController.CurrentTaskChanged += OnCurrentTaskChanged;
            }

            SubscribeToSelectedSheep();
            CheckCurrentCoverage();
        }

        /// <summary>
        /// Прекращает наблюдение за кормлением при выключении обучения.
        /// </summary>
        private void OnDisable()
        {
            if (_tutorialController != null)
            {
                _tutorialController.CurrentTaskChanged -= OnCurrentTaskChanged;
            }

            UnsubscribeFromSelectedSheep();
        }

        /// <summary>
        /// Засчитывает приближение к выбранной овце или выбирает первую встреченную.
        /// </summary>
        public void ReportFound(SheepPaintController sheep)
        {
            if (!isActiveAndEnabled || sheep == null ||
                (_foundSheep != null && _foundSheep != sheep) ||
                _tutorialController == null ||
                !_tutorialController.HasActiveCondition(
                    TutorialConditionType.EnteredMeetingZone, targetId))
            {
                return;
            }

            if (_foundSheep == null)
            {
                SelectSheep(sheep);
            }

            _tutorialController.ReportProgress(
                TutorialConditionType.EnteredMeetingZone,
                targetId: targetId);
        }

        /// <summary>
        /// Выбирает первую поражённую овцу и засчитывает попадание по ней.
        /// </summary>
        public void ReportHit(SheepPaintController sheep)
        {
            if (!isActiveAndEnabled || sheep == null ||
                (_foundSheep != null && sheep != _foundSheep) ||
                _tutorialController == null ||
                !_tutorialController.HasActiveCondition(
                    TutorialConditionType.SheepPaintHit, targetId))
            {
                return;
            }

            if (_foundSheep == null)
            {
                SelectSheep(sheep);
            }

            _tutorialController.ReportProgress(
                TutorialConditionType.SheepPaintHit,
                targetId: targetId);
        }

        /// <summary>
        /// Закрепляет овцу за обучением и подключает её события после первого контакта.
        /// </summary>
        private void SelectSheep(SheepPaintController sheep)
        {
            _foundSheep = sheep;
            _foundSheepBrain = sheep.GetComponent<SheepBrain>();
            _foundSheepCoverage = sheep.GetComponent<SheepPaintCoverage>();
            SubscribeToSelectedSheep();
            CheckCurrentCoverage();
        }

        /// <summary>
        /// Завершает задание кормления после успешной реакции выбранной овцы.
        /// </summary>
        private void OnFeedSucceeded()
        {
            if (!isActiveAndEnabled || _foundSheepBrain == null ||
                _tutorialController == null || !_tutorialController.IsRunning)
            {
                return;
            }

            _tutorialController.ReportProgress(
                TutorialConditionType.SheepFedWithCarrot,
                targetId: targetId);
        }

        /// <summary>
        /// Подключает события кормления, покраски, мытья и стрижки выбранной овцы.
        /// </summary>
        private void SubscribeToSelectedSheep()
        {
            if (_foundSheepBrain != null)
            {
                _foundSheepBrain.FeedSucceeded += OnFeedSucceeded;
                _foundSheepBrain.StateChanged += OnSheepStateChanged;
                _foundSheepBrain.WashingCompleted += OnWashingCompleted;
                _foundSheepBrain.ShearingCompleted += OnShearingCompleted;
            }

            if (_foundSheepCoverage != null)
            {
                _foundSheepCoverage.CoverageThresholdReached += OnCoverageThresholdReached;
            }
        }

        /// <summary>
        /// Освобождает подписки на события овцы при отключении обучения.
        /// </summary>
        private void UnsubscribeFromSelectedSheep()
        {
            if (_foundSheepBrain != null)
            {
                _foundSheepBrain.FeedSucceeded -= OnFeedSucceeded;
                _foundSheepBrain.StateChanged -= OnSheepStateChanged;
                _foundSheepBrain.WashingCompleted -= OnWashingCompleted;
                _foundSheepBrain.ShearingCompleted -= OnShearingCompleted;
            }

            if (_foundSheepCoverage != null)
            {
                _foundSheepCoverage.CoverageThresholdReached -= OnCoverageThresholdReached;
            }
        }

        /// <summary>
        /// Проверяет уже набранное покрытие при переходе к заданию покраски.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            CheckCurrentCoverage();

            if (_foundSheepBrain != null &&
                _foundSheepBrain.CurrentStateId == SheepStateId.SeekingWater &&
                _tutorialController != null && _tutorialController.IsRunning)
            {
                _tutorialController.ReportSituationStarted();
            }
        }

        /// <summary>
        /// Засчитывает порог покрытия, даже если он был достигнут до начала задания.
        /// </summary>
        private void CheckCurrentCoverage()
        {
            if (!isActiveAndEnabled || _foundSheepCoverage == null ||
                !_foundSheepCoverage.IsThresholdReached ||
                _tutorialController == null || !_tutorialController.IsRunning)
            {
                return;
            }

            _tutorialController.ReportProgress(
                TutorialConditionType.SheepPaintCoverageReached,
                targetId: targetId);
        }

        /// <summary>
        /// Засчитывает достижение порога окрашенной шерсти у выбранной овцы.
        /// </summary>
        private void OnCoverageThresholdReached(float coverage)
        {
            CheckCurrentCoverage();
        }

        /// <summary>
        /// Показывает предупреждение, когда выбранная овца отправляется к воде.
        /// </summary>
        private void OnSheepStateChanged(
            SheepStateId previousState,
            SheepStateId nextState)
        {
            if (nextState == SheepStateId.SeekingWater &&
                _tutorialController != null && _tutorialController.IsRunning)
            {
                _tutorialController.ReportSituationStarted();
            }
        }

        /// <summary>
        /// Подсказывает перекрасить овцу, если она успела смыть краску до стрижки.
        /// </summary>
        private void OnWashingCompleted()
        {
            if (_tutorialController != null && _tutorialController.IsRunning &&
                _foundSheep != null && _foundSheep.BlobsInOrder.Count == 0)
            {
                _tutorialController.ReportSituationEnded();
            }
        }

        /// <summary>
        /// Засчитывает завершённую стрижку выбранной овцы.
        /// </summary>
        private void OnShearingCompleted()
        {
            if (_tutorialController != null && _tutorialController.IsRunning)
            {
                _tutorialController.ReportProgress(
                    TutorialConditionType.SheepSheared,
                    targetId: targetId);
            }
        }
    }
}
