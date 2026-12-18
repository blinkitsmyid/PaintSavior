using Game.Player;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Сообщает обучению, когда игрок находится в зоне обнаружения ягодного куста.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SphereCollider))]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Bush Zone")]
    public sealed class TutorialBushZone : MonoBehaviour
    {
        [SerializeField] private TutorialController tutorialController;

        /// <summary>
        /// Находит контроллер обучения на сцене один раз, включая выключенный режим обучения.
        /// </summary>
        private void Awake()
        {
            if (tutorialController == null)
            {
                tutorialController = FindFirstObjectByType<TutorialController>(FindObjectsInactive.Include);
            }
        }

        /// <summary>
        /// Оставляет зону триггером при настройке её радиуса в Inspector.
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
        /// Засчитывает обнаружение куста, даже если игрок вошёл в зону до начала задания.
        /// </summary>
        private void OnTriggerStay(Collider other)
        {
            if (!isActiveAndEnabled || other == null)
            {
                return;
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.isActiveAndEnabled)
            {
                return;
            }

            if (tutorialController != null && tutorialController.IsRunning)
            {
                tutorialController.ReportProgress(TutorialConditionType.BushFound);
            }
        }
    }
}
