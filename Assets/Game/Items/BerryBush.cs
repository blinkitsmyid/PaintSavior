using System.Collections;

using UnityEngine;

using Game.Audio;
using Game.VFX;

namespace Game.Items
{
    /// <summary>
    /// Представляет куст с настраиваемым визуальным запасом ягод и добавляет их в инвентарь игрока.
    /// </summary>
    public sealed class BerryBush : MonoBehaviour
    {
        [Header("Berry")]
        [SerializeField] private BerryType berryType = BerryType.Red;
        [SerializeField, Min(1)] private int berriesPerCollection = 1;

        [Header("Visual Stock")]
        [Tooltip("Модели ягод на кусте в порядке их исчезновения. Пустой список сохраняет прежнее бесконечное поведение куста.")]
        [SerializeField] private GameObject[] berryVisuals;
        [SerializeField, Min(0f)] private float berryRespawnDelay = 30f;

        [Header("Collection Feedback")]
        [SerializeField] private AudioSource collectionAudioSource;
        [SerializeField] private AudioClip collectionAudioClip;
        [Tooltip("Старый прямой ParticleSystem. Используется только как резервный вариант на время миграции.")]
        [SerializeField] private ParticleSystem leafParticles;

        [Header("VFX")]
        [Tooltip("Cue эффекта листвы, который будет запущен через общий ParticleEffectService.")]
        [SerializeField] private ParticleEffectCue collectionEffectCue;
        [Tooltip("Общий сервис запуска визуальных эффектов. Если не задан, ищется один раз при успешном сборе.")]
        [SerializeField] private ParticleEffectService particleEffectService;
        [Tooltip("Точка появления эффекта. Если не задана, используется Transform куста.")]
        [SerializeField] private Transform collectionEffectPoint;

        [Header("Audio Service")]
        [Tooltip("Необязательный AudioCue для нового общего аудиосервиса.")]
        [SerializeField] private AudioCue collectionCue;
        [Tooltip("Общий сервис воспроизведения звуков. Если не задан, ищется один раз при успешном сборе.")]
        [SerializeField] private AudioService audioService;

        public BerryType Type => berryType;

        /// <summary>
        /// Находит AudioSource на кусте, если источник не был назначен через Inspector.
        /// </summary>
        private void Awake()
        {
            if (collectionAudioSource == null)
            {
                collectionAudioSource =
                    GetComponent<AudioSource>();
            }
        }

        /// <summary>
        /// Пытается добавить ягоды этого куста в инвентарь и запускает обратную связь только при успешном сборе.
        /// </summary>
        public bool TryCollect(
            BerryInventory inventory)
        {
            if (inventory == null)
            {
                return false;
            }

            int availableVisualBerryCount =
                GetAvailableVisualBerryCount();

            if (availableVisualBerryCount == 0)
            {
                return false;
            }

            int requestedAmount =
                Mathf.Min(
                    Mathf.Max(1, berriesPerCollection),
                    availableVisualBerryCount
                );

            bool collected =
                inventory.TryAddBerry(
                    berryType,
                    requestedAmount,
                    out int addedAmount,
                    notifyAsPickup: true
                );

            if (!collected || addedAmount <= 0)
            {
                return false;
            }

            DeactivateCollectedVisuals(addedAmount);
            PlayCollectionFeedback();
            return true;
        }

        /// <summary>
        /// Возвращает число доступных моделей ягод или неограниченное значение для старого куста без визуального запаса.
        /// </summary>
        private int GetAvailableVisualBerryCount()
        {
            if (!UsesVisualStock())
            {
                return int.MaxValue;
            }

            int availableCount = 0;

            for (int index = 0; index < berryVisuals.Length; index++)
            {
                GameObject berryVisual =
                    berryVisuals[index];

                if (berryVisual != null && berryVisual.activeInHierarchy)
                {
                    availableCount++;
                }
            }

            return availableCount;
        }

        /// <summary>
        /// Выключает столько активных моделей ягод, сколько экземпляров было успешно добавлено в инвентарь.
        /// </summary>
        private void DeactivateCollectedVisuals(
            int collectedAmount)
        {
            if (!UsesVisualStock() || collectedAmount <= 0)
            {
                return;
            }

            int remainingAmount =
                collectedAmount;

            for (int index = 0;
                 index < berryVisuals.Length && remainingAmount > 0;
                 index++)
            {
                GameObject berryVisual =
                    berryVisuals[index];

                if (berryVisual == null || !berryVisual.activeInHierarchy)
                {
                    continue;
                }

                berryVisual.SetActive(false);
                StartCoroutine(RespawnBerryVisual(berryVisual));
                remainingAmount--;
            }
        }

        /// <summary>
        /// Возвращает собранную визуальную ягоду на куст после заданной задержки.
        /// </summary>
        private IEnumerator RespawnBerryVisual(
            GameObject berryVisual)
        {
            yield return new WaitForSeconds(berryRespawnDelay);

            if (berryVisual != null)
            {
                berryVisual.SetActive(true);
            }
        }

        /// <summary>
        /// Определяет, настроен ли для куста конечный запас через список моделей ягод.
        /// </summary>
        private bool UsesVisualStock()
        {
            return berryVisuals != null && berryVisuals.Length > 0;
        }

        /// <summary>
        /// Проигрывает звук на самом кусте и запускает частицы листвы после успешного сбора.
        /// </summary>
        private void PlayCollectionFeedback()
        {
            if (collectionCue != null)
            {
                PlayCollectionAudio();
            }
            else if (collectionAudioSource != null &&
                collectionAudioClip != null)
            {
                collectionAudioSource.PlayOneShot(
                    collectionAudioClip
                );
            }

            bool playedThroughService =
                PlayCollectionEffect();

            if (!playedThroughService && leafParticles != null)
            {
                leafParticles.Play(true);
            }
        }

        /// <summary>
        /// Запускает эффект сбора ягоды через общий сервис визуальных эффектов.
        /// </summary>
        private bool PlayCollectionEffect()
        {
            if (collectionEffectCue == null)
            {
                return false;
            }

            ResolveParticleEffectService();

            if (particleEffectService == null)
            {
                return false;
            }

            Transform effectPoint =
                collectionEffectPoint != null
                    ? collectionEffectPoint
                    : transform;

            return particleEffectService.Play(
                    collectionEffectCue,
                    effectPoint.position,
                    effectPoint.rotation) != null;
        }

        /// <summary>
        /// Воспроизводит новый AudioCue сбора ягод через общий AudioService.
        /// </summary>
        private void PlayCollectionAudio()
        {
            ResolveAudioService();

            if (audioService == null)
            {
                return;
            }

            audioService.TryPlay(
                collectionCue,
                transform.position,
                transform
            );
        }

        /// <summary>
        /// Находит AudioService в родителях или сцене, если он не задан вручную.
        /// </summary>
        private void ResolveAudioService()
        {
            if (audioService != null)
            {
                return;
            }

            audioService = GetComponentInParent<AudioService>();

            if (audioService == null)
            {
                audioService = FindFirstObjectByType<AudioService>();
            }
        }

        /// <summary>
        /// Находит ParticleEffectService в родителях или сцене, если он не назначен вручную.
        /// </summary>
        private void ResolveParticleEffectService()
        {
            if (particleEffectService != null)
            {
                return;
            }

            particleEffectService =
                GetComponentInParent<ParticleEffectService>();

            if (particleEffectService == null)
            {
                particleEffectService =
                    FindFirstObjectByType<ParticleEffectService>();
            }
        }
    }
}
