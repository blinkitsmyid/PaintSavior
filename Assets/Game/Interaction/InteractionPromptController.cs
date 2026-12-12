using System.Collections.Generic;
using TMPro;
using UnityEngine;

using Game.Sheep.AI;

namespace Game.Interaction
{
    /// <summary>
    /// Показывает экранные подсказки над целью наведения и готовыми к стрижке овцами.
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
        private readonly List<ShearPromptView> _shearPromptViews = new();

        private sealed class ShearPromptView
        {
            public readonly SheepBrain SheepBrain;
            public readonly InteractionPromptTarget PromptTarget;
            public readonly GameObject Root;
            public readonly RectTransform RectTransform;

            /// <summary>
            /// Хранит овцу и созданный для неё экранный маркер стрижки.
            /// </summary>
            public ShearPromptView(
                SheepBrain sheepBrain,
                InteractionPromptTarget promptTarget,
                GameObject root,
                RectTransform rectTransform)
            {
                SheepBrain = sheepBrain;
                PromptTarget = promptTarget;
                Root = root;
                RectTransform = rectTransform;
            }
        }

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
        /// Создаёт экранные маркеры для овец, размещённых в загруженной сцене.
        /// </summary>
        private void Start()
        {
            CreateShearPromptViews();
        }

        /// <summary>
        /// Обновляет экранную позицию подсказки после движения камеры или цели.
        /// </summary>
        private void LateUpdate()
        {
            UpdateShearPromptViews();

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

            for (int i = 0; i < _shearPromptViews.Count; i++)
            {
                SetObjectVisible(_shearPromptViews[i].Root, false);
            }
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

            for (int i = 0; i < _shearPromptViews.Count; i++)
            {
                GameObject root = _shearPromptViews[i].Root;
                if (root != null)
                {
                    Destroy(root);
                }
            }
        }

        /// <summary>
        /// Создаёт экранные копии существующей UI-подсказки для овец сцены.
        /// </summary>
        private void CreateShearPromptViews()
        {
            if (promptCanvas == null || promptRoot == null)
            {
                return;
            }

            SheepBrain[] sheepBrains =
                FindObjectsByType<SheepBrain>(FindObjectsSortMode.None);

            for (int i = 0; i < sheepBrains.Length; i++)
            {
                SheepBrain sheepBrain = sheepBrains[i];
                InteractionPromptTarget target =
                    sheepBrain.GetComponent<InteractionPromptTarget>();

                if (target == null)
                {
                    continue;
                }

                GameObject marker = Instantiate(
                    promptRoot,
                    promptCanvas.transform,
                    false
                );
                marker.name = $"ShearPrompt_{sheepBrain.name}";

                RectTransform markerRect =
                    marker.GetComponent<RectTransform>();
                TMP_Text markerLabel =
                    marker.GetComponentInChildren<TMP_Text>(true);

                if (markerRect == null || markerLabel == null)
                {
                    Destroy(marker);
                    continue;
                }

                markerLabel.text = target.PromptText;
                marker.SetActive(false);
                _shearPromptViews.Add(
                    new ShearPromptView(
                        sheepBrain,
                        target,
                        marker,
                        markerRect
                    )
                );
            }
        }

        /// <summary>
        /// Обновляет экранные маркеры всех готовых к стрижке овец без проверки наведения.
        /// </summary>
        private void UpdateShearPromptViews()
        {
            for (int i = 0; i < _shearPromptViews.Count; i++)
            {
                ShearPromptView view = _shearPromptViews[i];
                if (view.Root == null ||
                    view.SheepBrain == null ||
                    view.PromptTarget == null ||
                    !view.PromptTarget.PromptEnabled ||
                    !view.SheepBrain.CanBeSheared ||
                    playerCamera == null)
                {
                    SetObjectVisible(view.Root, false);
                    continue;
                }

                Vector3 screenPosition = playerCamera.WorldToScreenPoint(
                    view.PromptTarget.PromptAnchor.position
                );

                if (!IsScreenPositionVisible(screenPosition))
                {
                    SetObjectVisible(view.Root, false);
                    continue;
                }

                screenPosition += new Vector3(
                    screenOffset.x,
                    screenOffset.y,
                    0f
                );

                if (!TrySetScreenPosition(view.RectTransform, screenPosition))
                {
                    SetObjectVisible(view.Root, false);
                    continue;
                }

                SetObjectVisible(view.Root, true);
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

            if (sheepBrain != null &&
                sheepBrain.CanBeSheared)
            {
                return false;
            }

            return hoverController != null &&
                hoverController.IsCurrentTargetActionAvailable;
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

            if (!TrySetScreenPosition(promptRect, screenPosition))
            {
                SetPromptVisible(false);
                return;
            }

            SetPromptVisible(true);
        }

        /// <summary>
        /// Размещает UI-элемент в экранной точке с учётом режима Canvas.
        /// </summary>
        private bool TrySetScreenPosition(
            RectTransform promptRect,
            Vector3 screenPosition)
        {
            if (promptCanvas == null || promptRect == null)
            {
                return false;
            }

            if (promptCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                promptRect.position = screenPosition;
                return true;
            }

            RectTransform canvasRect =
                promptCanvas.transform as RectTransform;
            Camera eventCamera = promptCanvas.worldCamera != null
                ? promptCanvas.worldCamera
                : playerCamera;

            if (canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    screenPosition,
                    eventCamera,
                    out Vector2 localPosition))
            {
                return false;
            }

            promptRect.anchoredPosition = localPosition;
            return true;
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

        /// <summary>
        /// Меняет активность UI-объекта только при фактическом изменении состояния.
        /// </summary>
        private void SetObjectVisible(GameObject target, bool visible)
        {
            if (target != null && target.activeSelf != visible)
            {
                target.SetActive(visible);
            }
        }
    }
}
