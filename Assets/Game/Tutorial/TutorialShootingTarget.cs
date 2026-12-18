using Game.Paint;
using Game.Player;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Передаёт обучению приближение игрока к мишени и подтверждённое попадание ягоды.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshCollider), typeof(SphereCollider))]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Shooting Target")]
    public sealed class TutorialShootingTarget : MonoBehaviour, IPaintReceiver
    {
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private string targetId = "target";

        private MeshCollider _hitCollider;

        /// <summary>
        /// Находит коллайдер попадания и контроллер обучения, включая выключенный режим.
        /// </summary>
        private void Awake()
        {
            _hitCollider = GetComponent<MeshCollider>();
            if (tutorialController == null)
            {
                tutorialController = FindFirstObjectByType<TutorialController>(FindObjectsInactive.Include);
            }
        }

        /// <summary>
        /// Сохраняет сферическую зону приближения триггером при её настройке в Inspector.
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
        /// Засчитывает приближение, в том числе если игрок уже стоял в зоне при смене задания.
        /// </summary>
        private void OnTriggerStay(Collider other)
        {
            if (!isActiveAndEnabled || tutorialController == null || !tutorialController.IsRunning ||
                other == null)
            {
                return;
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player != null && player.isActiveAndEnabled)
            {
                tutorialController.ReportProgress(
                    TutorialConditionType.TargetZoneEntered,
                    targetId: targetId);
            }
        }

        /// <summary>
        /// Засчитывает только столкновение с твёрдым коллайдером этой мишени.
        /// </summary>
        public void ReceivePaint(PaintImpactData impact)
        {
            if (!isActiveAndEnabled || tutorialController == null ||
                impact.Collider != _hitCollider)
            {
                return;
            }

            tutorialController.ReportProgress(
                TutorialConditionType.TargetHit,
                targetId: targetId);
        }
    }
}
