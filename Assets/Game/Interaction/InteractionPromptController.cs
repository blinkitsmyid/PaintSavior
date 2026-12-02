using TMPro;
using UnityEngine;

using Game.Sheep.AI;

namespace Game.Interaction
{
    /// <summary>
    /// Показывает одну общую TextMeshPro-подсказку над текущей целью наведения.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractionPromptController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Контроллер, который определяет цель лучом из центра камеры.")]
        [SerializeField]
        private OutlineHoverController hoverController;

        [Tooltip("Canvas, на котором находится подсказка.")]
        [SerializeField]
        private Canvas promptCanvas;

        [Tooltip("Корень UI-подсказки, который включается только при наличии цели.")]
        [SerializeField]
        private GameObject promptRoot;

        [Tooltip("TextMeshPro-текст, отображающий кнопку или действие.")]
        [SerializeField]
        private TMP_Text promptLabel;

        [Header("Position")]
        [Tooltip("Камера, которая используется для перевода позиции объекта в экранные координаты.")]
        [SerializeField]
        private Camera playerCamera;

        [Tooltip("Смещение подсказки в экранных пикселях относительно точки над объектом.")]
        [SerializeField]
        private Vector2 screenOffset = new Vector2(0f, 40f);

        [Tooltip("Скрывать подсказку, если объект находится за камерой или за пределами экрана.")]
        [SerializeField]
        private bool hideOutsideScreen = true;

        private InteractionPromptTarget _currentPromptTarget;

        /// <summary>
        /// Находит связанные компоненты и скрывает подсказку до первого наведения.
        /// </summary>
        private void Awake()
        {
            if (hoverController == null)
            {
                hoverController = FindFirstObjectByType<OutlineHoverController>();
            }

            if (promptCanvas == null)
            {
                promptCanvas = GetComponentInParent<Canvas>();
            }

            if (playerCamera == null)
            {
                playerCamera = Camera.main;
            }

            if (promptRoot == null && promptLabel != null)
            {
                promptRoot = promptLabel.gameObject;
            }

            SetPromptVisible(false);
        }

        /// <summary>
        /// Подписывается на смену цели наведения и синхронизирует начальное состояние.
        /// </summary>
        private void OnEnable()
        {
            if (hoverController == null)
            {
                return;
            }

            hoverController.TargetChanged += OnTargetChanged;
            OnTargetChanged(hoverController.CurrentTarget);
        }

        /// <summary>
        /// Обновляет экранную позицию подсказки после движения камеры или цели.
        /// </summary>
        private void LateUpdate()
        {
            if (_currentPromptTarget == null)
            {
                return;
            }

            if (!IsPromptAvailable())
            {
                SetPromptVisible(false);
                return;
            }

            UpdatePromptPosition();
        }

        /// <summary>
        /// Отписывается от контроллера наведения и скрывает UI при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            if (hoverController != null)
            {
                hoverController.TargetChanged -= OnTargetChanged;
            }

            _currentPromptTarget = null;
            SetPromptVisible(false);
        }

        /// <summary>
        /// Освобождает подсказку при уничтожении связанного контроллера наведения.
        /// </summary>
        private void OnDestroy()
        {
            if (hoverController != null)
            {
                hoverController.TargetChanged -= OnTargetChanged;
            }
        }

        /// <summary>
        /// Находит настройки подсказки на новой OutlineTarget и обновляет текст.
        /// </summary>
        private void OnTargetChanged(OutlineTarget target)
        {
            _currentPromptTarget = target == null
                ? null
                : target.GetComponentInParent<InteractionPromptTarget>();

            if (_currentPromptTarget == null ||
                promptLabel == null)
            {
                SetPromptVisible(false);
                return;
            }

            if (!IsPromptAvailable())
            {
                SetPromptVisible(false);
                return;
            }

            promptLabel.text = _currentPromptTarget.PromptText;
            SetPromptVisible(true);
            UpdatePromptPosition();
        }

        /// <summary>
        /// Проверяет, разрешено ли показывать подсказку для текущей цели наведения.
        /// </summary>
        private bool IsPromptAvailable()
        {
            if (_currentPromptTarget == null ||
                !_currentPromptTarget.PromptEnabled)
            {
                return false;
            }

            SheepBrain sheepBrain =
                _currentPromptTarget.GetComponentInParent<SheepBrain>();

            return sheepBrain == null || sheepBrain.CanBeSheared;
        }

        /// <summary>
        /// Переводит мировую позицию якоря в координаты выбранного Canvas.
        /// </summary>
        private void UpdatePromptPosition()
        {
            if (promptCanvas == null ||
                promptLabel == null ||
                playerCamera == null)
            {
                SetPromptVisible(false);
                return;
            }

            Vector3 worldPosition =
                _currentPromptTarget.PromptAnchor.position;
            Vector3 screenPosition =
                playerCamera.WorldToScreenPoint(worldPosition);

            if (hideOutsideScreen && !IsScreenPositionVisible(screenPosition))
            {
                SetPromptVisible(false);
                return;
            }

            screenPosition +=
                new Vector3(screenOffset.x, screenOffset.y, 0f);

            RectTransform promptRect =
                GetPromptRectTransform();

            if (promptRect == null)
            {
                SetPromptVisible(false);
                return;
            }

            if (promptCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                promptRect.position = screenPosition;
                SetPromptVisible(true);
                return;
            }

            RectTransform canvasRect =
                promptCanvas.transform as RectTransform;
            Camera eventCamera =
                promptCanvas.worldCamera != null
                    ? promptCanvas.worldCamera
                    : playerCamera;

            if (canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    screenPosition,
                    eventCamera,
                    out Vector2 localPosition))
            {
                SetPromptVisible(false);
                return;
            }

            promptRect.anchoredPosition = localPosition;
            SetPromptVisible(true);
        }

        /// <summary>
        /// Возвращает RectTransform всего блока подсказки или текста как резервный вариант.
        /// </summary>
        private RectTransform GetPromptRectTransform()
        {
            if (promptRoot != null &&
                promptRoot.TryGetComponent(
                    out RectTransform promptRootRect))
            {
                return promptRootRect;
            }

            return promptLabel != null
                ? promptLabel.rectTransform
                : null;
        }

        /// <summary>
        /// Проверяет, находится ли экранная точка перед камерой и в пределах экрана.
        /// </summary>
        private bool IsScreenPositionVisible(Vector3 screenPosition)
        {
            return screenPosition.z > 0f &&
                screenPosition.x >= 0f &&
                screenPosition.x <= Screen.width &&
                screenPosition.y >= 0f &&
                screenPosition.y <= Screen.height;
        }

        /// <summary>
        /// Меняет активность корня подсказки без создания и уничтожения UI-объектов.
        /// </summary>
        private void SetPromptVisible(bool visible)
        {
            if (promptRoot != null && promptRoot.activeSelf != visible)
            {
                promptRoot.SetActive(visible);
            }
        }
    }
}
