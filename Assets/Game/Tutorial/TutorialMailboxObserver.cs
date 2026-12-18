using Game.Items;
using Game.UI;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Доставляет учебное письмо и отслеживает открытие почты, получение эскиза и отправку носков.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialController))]
    public sealed class TutorialMailboxObserver : MonoBehaviour
    {
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private Mailbox mailbox;
        [SerializeField] private MailPanelUI mailPanel;
        [SerializeField] private MailLetter letter;

        private bool _letterDelivered;

        /// <summary>
        /// Находит контроллер, игровой ящик и панель писем на текущей сцене.
        /// </summary>
        private void Awake()
        {
            if (tutorialController == null)
            {
                tutorialController = GetComponent<TutorialController>();
            }

            if (mailbox == null)
            {
                mailbox = FindFirstObjectByType<Mailbox>();
            }

            if (mailPanel == null)
            {
                mailPanel = FindFirstObjectByType<MailPanelUI>();
            }
        }

        /// <summary>
        /// Подключает события и доставляет письмо, если задание почты уже активно.
        /// </summary>
        private void OnEnable()
        {
            if (tutorialController != null)
            {
                tutorialController.CurrentTaskChanged += OnCurrentTaskChanged;
            }

            if (mailPanel != null)
            {
                mailPanel.MailboxOpened += OnMailboxOpened;
            }

            if (mailbox != null)
            {
                mailbox.MailChanged += ReportLetterProgress;
            }

            TryDeliverLetterForCurrentTask();
            ReportLetterProgress();
        }

        /// <summary>
        /// Прекращает слушать почту при выключении режима обучения.
        /// </summary>
        private void OnDisable()
        {
            if (tutorialController != null)
            {
                tutorialController.CurrentTaskChanged -= OnCurrentTaskChanged;
            }

            if (mailPanel != null)
            {
                mailPanel.MailboxOpened -= OnMailboxOpened;
            }

            if (mailbox != null)
            {
                mailbox.MailChanged -= ReportLetterProgress;
            }
        }

        /// <summary>
        /// Доставляет письмо при переходе к почте и сверяет новое задание с состоянием учебного письма.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            TryDeliverLetterForCurrentTask();
            ReportLetterProgress();
        }

        /// <summary>
        /// Засчитывает получение эскиза и подтверждённую отправку заказа из учебного письма.
        /// </summary>
        private void ReportLetterProgress()
        {
            if (mailbox == null || letter == null || tutorialController == null ||
                !tutorialController.IsRunning)
            {
                return;
            }

            foreach (Mailbox.Entry entry in mailbox.Letters)
            {
                if (entry.Letter != letter)
                {
                    continue;
                }

                if (entry.SketchClaimed)
                {
                    tutorialController.ReportProgress(
                        TutorialConditionType.OrderAccepted, item: letter.SketchItem);
                }

                if (entry.ReplySent)
                {
                    tutorialController.ReportProgress(
                        TutorialConditionType.OrderShipped, item: letter.CompletedProduct);
                }
                return;
            }
        }

        /// <summary>
        /// Воспроизводит доставку один раз, когда игрок уже собрал цветную шерсть.
        /// </summary>
        private void TryDeliverLetterForCurrentTask()
        {
            if (_letterDelivered || mailbox == null || letter == null ||
                tutorialController == null || !tutorialController.IsRunning ||
                !IsMailboxTask(tutorialController.CurrentTask))
            {
                return;
            }

            _letterDelivered = mailbox.Receive(letter);
        }

        /// <summary>
        /// Засчитывает открытие того ящика, в который доставили учебное письмо.
        /// </summary>
        private void OnMailboxOpened(Mailbox openedMailbox)
        {
            if (_letterDelivered && openedMailbox == mailbox &&
                tutorialController != null && tutorialController.IsRunning)
            {
                tutorialController.ReportProgress(
                    TutorialConditionType.MailboxOpened);
            }
        }

        /// <summary>
        /// Проверяет, ожидает ли активное задание открытия почтового ящика.
        /// </summary>
        private static bool IsMailboxTask(TutorialTaskDefinition task)
        {
            if (task == null)
            {
                return false;
            }

            foreach (TutorialConditionDefinition condition in task.Conditions)
            {
                if (condition != null &&
                    condition.ConditionType == TutorialConditionType.MailboxOpened)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
