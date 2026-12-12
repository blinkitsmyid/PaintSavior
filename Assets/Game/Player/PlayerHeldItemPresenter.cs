using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Показывает визуальный префаб предмета, выбранного в PlayerEquipment.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Player/Held Item Presenter")]
    public sealed class PlayerHeldItemPresenter : MonoBehaviour
    {
        /// <summary>
        /// Связывает тип экипированного предмета с префабом его вида в руке.
        /// </summary>
        [System.Serializable]
        private sealed class HeldItemVisual
        {
            [SerializeField] private EquippedTool tool;
            [SerializeField] private GameObject visualPrefab;

            public EquippedTool Tool => tool;
            public GameObject VisualPrefab => visualPrefab;
            public GameObject Instance { get; set; }
        }

        [Header("References")]
        [Tooltip("Источник текущего предмета в руках игрока.")]
        [SerializeField] private PlayerEquipment equipment;

        [Tooltip("Точка крепления визуала; обычно дочерний объект MainCamera.")]
        [SerializeField] private Transform handAnchor;

        [Header("Visuals")]
        [Tooltip("Соответствия между предметами и их префабами. Существующие экземпляры скрываются и переиспользуются.")]
        [SerializeField] private HeldItemVisual[] heldItemVisuals =
            new HeldItemVisual[0];

        /// <summary>
        /// Находит PlayerEquipment, если ссылка не назначена в Inspector.
        /// </summary>
        private void Awake()
        {
            if (equipment == null)
            {
                equipment = GetComponent<PlayerEquipment>();
            }
        }

        /// <summary>
        /// Подписывается на смену предмета и показывает визуал текущей экипировки.
        /// </summary>
        private void OnEnable()
        {
            if (equipment != null)
            {
                equipment.ToolChanged += OnToolChanged;
                ApplyCurrentTool();
            }
        }

        /// <summary>
        /// Повторно синхронизирует вид предмета после инициализации всех компонентов игрока.
        /// </summary>
        private void Start()
        {
            ApplyCurrentTool();
        }

        /// <summary>
        /// Отписывается от события экипировки и скрывает управляемые визуалы.
        /// </summary>
        private void OnDisable()
        {
            if (equipment != null)
            {
                equipment.ToolChanged -= OnToolChanged;
            }

            SetAllVisualsInactive();
        }

        /// <summary>
        /// Удаляет созданные экземпляры визуалов при уничтожении Presenter.
        /// </summary>
        private void OnDestroy()
        {
            if (heldItemVisuals == null)
            {
                return;
            }

            for (int index = 0; index < heldItemVisuals.Length; index++)
            {
                HeldItemVisual visual = heldItemVisuals[index];
                if (visual != null && visual.Instance != null)
                {
                    Destroy(visual.Instance);
                    visual.Instance = null;
                }
            }
        }

        /// <summary>
        /// Обновляет отображение после смены предмета в PlayerEquipment.
        /// </summary>
        private void OnToolChanged(
            EquippedTool tool)
        {
            ApplyTool(tool);
        }

        /// <summary>
        /// Синхронизирует визуалы со значением текущего предмета в PlayerEquipment.
        /// </summary>
        private void ApplyCurrentTool()
        {
            if (equipment == null)
            {
                SetAllVisualsInactive();
                return;
            }

            ApplyTool(equipment.CurrentTool);
        }

        /// <summary>
        /// Включает визуал выбранного предмета, один раз создавая его экземпляр при первом показе.
        /// </summary>
        private void ApplyTool(
            EquippedTool tool)
        {
            if (heldItemVisuals == null)
            {
                return;
            }

            for (int index = 0; index < heldItemVisuals.Length; index++)
            {
                HeldItemVisual visual = heldItemVisuals[index];
                if (visual == null)
                {
                    continue;
                }

                bool shouldBeVisible = visual.Tool == tool;
                if (shouldBeVisible && !EnsureInstance(visual))
                {
                    continue;
                }

                if (visual.Instance != null &&
                    visual.Instance.activeSelf != shouldBeVisible)
                {
                    visual.Instance.SetActive(shouldBeVisible);
                }
            }
        }

        /// <summary>
        /// Создаёт визуал выбранного предмета под HandAnchor, если он ещё не создавался.
        /// </summary>
        private bool EnsureInstance(
            HeldItemVisual visual)
        {
            if (visual.Instance != null)
            {
                return true;
            }

            if (visual.VisualPrefab == null || handAnchor == null)
            {
                Debug.LogError(
                    $"{name}: назначьте Visual Prefab и Hand Anchor для предмета {visual.Tool}.",
                    this
                );
                return false;
            }

            visual.Instance = Instantiate(
                visual.VisualPrefab,
                handAnchor,
                false
            );
            visual.Instance.name = visual.VisualPrefab.name;
            return visual.Instance != null;
        }

        /// <summary>
        /// Выключает все ранее созданные визуалы, не уничтожая их экземпляры.
        /// </summary>
        private void SetAllVisualsInactive()
        {
            if (heldItemVisuals == null)
            {
                return;
            }

            for (int index = 0; index < heldItemVisuals.Length; index++)
            {
                HeldItemVisual visual = heldItemVisuals[index];
                if (visual != null && visual.Instance != null)
                {
                    visual.Instance.SetActive(false);
                }
            }
        }
    }
}
