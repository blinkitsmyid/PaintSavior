using System.Collections;

using UnityEngine;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Показывает короткую визуальную реакцию-сердечко после успешного кормления овцы.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Sheep/Feed Heart Presenter")]
    public sealed class SheepFeedHeartPresenter : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Источник события об успешном кормлении.")]
        [SerializeField] private SheepBrain sheepBrain;

        [Tooltip("Точка над овцой, где появляется сердечко.")]
        [SerializeField] private Transform effectAnchor;

        [Tooltip("Визуальный префаб сердечка.")]
        [SerializeField] private GameObject heartPrefab;

        [Header("Display")]
        [Tooltip("Смещение визуала относительно точки появления.")]
        [SerializeField] private Vector3 localOffset = new Vector3(0f, 0.3f, 0f);

        [Tooltip("Масштаб сердечка в пике анимации.")]
        [SerializeField, Min(0f)] private float heartScale = 0.2f;

        [Tooltip("Время увеличения и последующего уменьшения сердечка.")]
        [SerializeField, Min(0f)] private float scaleAnimationDuration = 0.2f;

        [Tooltip("Время, в течение которого сердечко остаётся видимым в полном размере.")]
        [SerializeField, Min(0f)] private float holdDuration = 0.8f;

        private GameObject _heartInstance;
        private Coroutine _displayRoutine;

        /// <summary>
        /// Находит логику овцы, задаёт точку по умолчанию и заранее создаёт скрытый визуал.
        /// </summary>
        private void Awake()
        {
            if (sheepBrain == null)
            {
                sheepBrain = GetComponent<SheepBrain>();
            }

            if (effectAnchor == null)
            {
                effectAnchor = transform;
            }

            CreateHeartInstance();
        }

        /// <summary>
        /// Подписывается на событие только пока компонент активен.
        /// </summary>
        private void OnEnable()
        {
            if (sheepBrain != null)
            {
                sheepBrain.FeedSucceeded += OnFeedSucceeded;
            }
        }

        /// <summary>
        /// Отписывается от овцы и прячет сердечко при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            if (sheepBrain != null)
            {
                sheepBrain.FeedSucceeded -= OnFeedSucceeded;
            }

            if (_displayRoutine != null)
            {
                StopCoroutine(_displayRoutine);
                _displayRoutine = null;
            }

            if (_heartInstance != null)
            {
                _heartInstance.SetActive(false);
            }
        }

        /// <summary>
        /// Освобождает созданный экземпляр визуала вместе с компонентом.
        /// </summary>
        private void OnDestroy()
        {
            if (_heartInstance != null)
            {
                Destroy(_heartInstance);
                _heartInstance = null;
            }
        }

        /// <summary>
        /// Запускает или перезапускает эффект после принятого овцой кормления.
        /// </summary>
        private void OnFeedSucceeded()
        {
            if (_heartInstance == null)
            {
                CreateHeartInstance();
            }

            if (_heartInstance == null)
            {
                Debug.LogWarning(
                    $"{name}: не назначен Heart Prefab для реакции на кормление.",
                    this
                );
                return;
            }

            if (_displayRoutine != null)
            {
                StopCoroutine(_displayRoutine);
            }

            _heartInstance.SetActive(true);
            _displayRoutine = StartCoroutine(AnimateHeart());
        }

        /// <summary>
        /// Создаёт один дочерний экземпляр сердечка и повторно использует его при следующих кормлениях.
        /// </summary>
        private void CreateHeartInstance()
        {
            if (_heartInstance != null || heartPrefab == null || effectAnchor == null)
            {
                return;
            }

            _heartInstance = Instantiate(
                heartPrefab,
                effectAnchor,
                false
            );
            _heartInstance.name = $"{heartPrefab.name} (Feed Reaction)";
            _heartInstance.transform.localPosition = localOffset;
            _heartInstance.transform.localRotation = Quaternion.identity;
            _heartInstance.transform.localScale = Vector3.zero;
            _heartInstance.SetActive(false);
        }

        /// <summary>
        /// Плавно увеличивает сердечко, удерживает его и затем уменьшает до скрытого состояния.
        /// </summary>
        private IEnumerator AnimateHeart()
        {
            Transform heartTransform = _heartInstance.transform;
            Vector3 targetScale = Vector3.one * heartScale;
            float animationDuration = Mathf.Max(0f, scaleAnimationDuration);

            yield return AnimateScale(
                heartTransform,
                Vector3.zero,
                targetScale,
                animationDuration
            );

            if (holdDuration > 0f)
            {
                yield return new WaitForSeconds(holdDuration);
            }

            yield return AnimateScale(
                heartTransform,
                targetScale,
                Vector3.zero,
                animationDuration
            );

            _heartInstance.SetActive(false);
            _displayRoutine = null;
        }

        /// <summary>
        /// Изменяет масштаб между двумя значениями с плавным началом и завершением.
        /// </summary>
        private IEnumerator AnimateScale(
            Transform target,
            Vector3 startScale,
            Vector3 endScale,
            float duration)
        {
            if (duration <= 0f)
            {
                target.localScale = endScale;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
                target.localScale = Vector3.LerpUnclamped(
                    startScale,
                    endScale,
                    easedProgress
                );
                yield return null;
            }

            target.localScale = endScale;
        }
    }
}
