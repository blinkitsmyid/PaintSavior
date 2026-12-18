using Game.Paint;
using Game.Player;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Передаёт наблюдателю обучения приближение игрока и попадания по этой овце.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SphereCollider), typeof(SheepPaintController))]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Sheep Observer")]
    public sealed class TutorialSheepObserver : MonoBehaviour
    {
        [SerializeField] private TutorialSheepTracker tracker;

        private SheepPaintController _paintController;

        /// <summary>
        /// Находит получателя попаданий и состояние выбора учебной овцы.
        /// </summary>
        private void Awake()
        {
            _paintController = GetComponent<SheepPaintController>();
            if (tracker == null)
            {
                tracker = FindFirstObjectByType<TutorialSheepTracker>(FindObjectsInactive.Include);
            }
        }

        /// <summary>
        /// Оставляет зону обнаружения овцы триггером при настройке её радиуса.
        /// </summary>
        private void OnValidate()
        {
            SphereCollider zone = GetComponent<SphereCollider>();
            if (zone != null)
            {
                zone.isTrigger = true;
            }
        }

        /// <summary>
        /// Подписывается на реальные попадания, которые обработала поверхность овцы.
        /// </summary>
        private void OnEnable()
        {
            if (_paintController == null)
            {
                _paintController = GetComponent<SheepPaintController>();
            }

            if (_paintController != null)
            {
                _paintController.PaintHitReceived += OnPaintHitReceived;
            }
        }

        /// <summary>
        /// Прекращает наблюдение за попаданиями при выключении овцы.
        /// </summary>
        private void OnDisable()
        {
            if (_paintController != null)
            {
                _paintController.PaintHitReceived -= OnPaintHitReceived;
            }
        }

        /// <summary>
        /// Засчитывает обнаружение овцы, если игрок находится в её зоне.
        /// </summary>
        private void OnTriggerStay(Collider other)
        {
            if (!isActiveAndEnabled || tracker == null || other == null)
            {
                return;
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player != null && player.isActiveAndEnabled)
            {
                tracker.ReportFound(_paintController);
            }
        }

        /// <summary>
        /// Увеличивает счётчик попаданий после подтверждённого столкновения ягоды с овцой.
        /// </summary>
        private void OnPaintHitReceived(PaintHit hit, Color color)
        {
            if (tracker != null)
            {
                tracker.ReportHit(_paintController);
            }
        }
    }
}
