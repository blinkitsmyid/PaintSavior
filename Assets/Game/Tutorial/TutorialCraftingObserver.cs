using Game.Items;
using Game.UI;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Связывает открытие станции и успешное изготовление предмета с заданиями обучения.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialController))]
    public sealed class TutorialCraftingObserver : MonoBehaviour
    {
        [SerializeField] private CraftUI craftUI;
        [SerializeField] private ItemDefinition product;
        private TutorialController _controller;

        /// <summary>
        /// Находит контроллер обучения и панель вязания на сцене.
        /// </summary>
        private void Awake()
        {
            _controller = GetComponent<TutorialController>();
            if (craftUI == null)
            {
                craftUI = FindFirstObjectByType<CraftUI>();
            }
        }

        /// <summary>
        /// Подключает подтверждённые действия панели крафта.
        /// </summary>
        private void OnEnable()
        {
            if (craftUI != null)
            {
                craftUI.Opened += OnCraftOpened;
                craftUI.ProductCrafted += OnProductCrafted;
            }
        }

        /// <summary>
        /// Прекращает наблюдение за крафтом при отключении обучения.
        /// </summary>
        private void OnDisable()
        {
            if (craftUI != null)
            {
                craftUI.Opened -= OnCraftOpened;
                craftUI.ProductCrafted -= OnProductCrafted;
            }
        }

        /// <summary>
        /// Засчитывает поиск станции после успешного открытия её панели.
        /// </summary>
        private void OnCraftOpened(SpinningStation station)
        {
            if (station != null && _controller != null && _controller.IsRunning)
            {
                _controller.ReportProgress(TutorialConditionType.CraftingStationOpened);
            }
        }

        /// <summary>
        /// Засчитывает изготовление учебного предмета после его выдачи в инвентарь.
        /// </summary>
        private void OnProductCrafted(ItemDefinition item, Color32 color)
        {
            if (item == product && _controller != null && _controller.IsRunning)
            {
                _controller.ReportProgress(TutorialConditionType.ProductCrafted, item: item);
            }
        }
    }
}
