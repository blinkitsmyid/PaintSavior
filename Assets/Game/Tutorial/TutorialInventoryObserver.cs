using System.Collections.Generic;

using Game.Items;
using Game.Player;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Передаёт обучению подтверждённый подбор предметов и изменение их количества в инвентаре игрока.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Tutorial/Tutorial Inventory Observer")]
    public sealed class TutorialInventoryObserver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private ItemInventory inventory;

        [Header("Tutorial Items")]
        [Tooltip("Укажи ItemDefinition шерсти, чтобы различать её подбор и другие материалы.")]
        [SerializeField] private ItemDefinition woolItem;
        [Tooltip("Предметы, для которых нужно показать исходный остаток в задании обучения.")]
        [SerializeField] private ItemDefinition[] inventoryItemsToWatch;

        private readonly Dictionary<ItemDefinition, Dictionary<Color32, int>>
            _amountByItemAndColor =
                new Dictionary<ItemDefinition, Dictionary<Color32, int>>();

        /// <summary>
        /// Находит ссылки на компоненты игрока, если они находятся на том же объекте.
        /// </summary>
        private void Awake()
        {
            if (tutorialController == null)
            {
                tutorialController = GetComponentInParent<TutorialController>();
            }

            if (inventory == null)
            {
                inventory = GetComponent<ItemInventory>();
            }
        }

        /// <summary>
        /// Находит инвентарь игрока, подключается к его событиям и передаёт начальные остатки.
        /// </summary>
        private void OnEnable()
        {
            if (inventory == null)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player != null)
                {
                    inventory = player.GetComponent<ItemInventory>();
                }
            }

            if (tutorialController == null || inventory == null)
            {
                Debug.LogError(
                    $"{name}: назначь Tutorial Controller и Item Inventory в Inspector.",
                    this
                );
                return;
            }

            inventory.ItemPickedUp += OnItemPickedUp;
            inventory.ItemAmountChanged += OnItemAmountChanged;
            ReportInitialAmounts();
        }

        /// <summary>
        /// Отписывается от событий инвентаря при выключении обучения.
        /// </summary>
        private void OnDisable()
        {
            if (inventory == null)
            {
                return;
            }

            inventory.ItemPickedUp -= OnItemPickedUp;
            inventory.ItemAmountChanged -= OnItemAmountChanged;
        }

        /// <summary>
        /// Передаёт событие успешного подбора ягод или назначенного предмета шерсти.
        /// </summary>
        private void OnItemPickedUp(
            ItemDefinition item,
            Color32 colorVariant,
            int amount)
        {
            if (item == null || amount <= 0)
            {
                return;
            }

            if (item.Category == ItemCategory.Berry)
            {
                tutorialController.ReportProgress(
                    TutorialConditionType.BerryPickedUp,
                    amount,
                    item
                );
            }

            if (item == woolItem)
            {
                tutorialController.ReportProgress(
                    TutorialConditionType.WoolPickedUp,
                    amount,
                    item
                );
            }
        }

        /// <summary>
        /// Обновляет суммарное количество изменившегося предмета с учётом его цветовых вариантов.
        /// </summary>
        private void OnItemAmountChanged(
            ItemDefinition item,
            Color32 colorVariant,
            int newAmount,
            int capacity)
        {
            if (item == null)
            {
                return;
            }

            if (!_amountByItemAndColor.TryGetValue(
                    item,
                    out Dictionary<Color32, int> amountsByColor))
            {
                amountsByColor = new Dictionary<Color32, int>();
                _amountByItemAndColor.Add(item, amountsByColor);
            }

            if (newAmount <= 0)
            {
                amountsByColor.Remove(colorVariant);
            }
            else
            {
                amountsByColor[colorVariant] = newAmount;
            }

            if (IsWatchedItem(item))
            {
                tutorialController.ReportInventoryAmount(
                    item,
                    GetObservedTotalAmount(amountsByColor)
                );
            }
        }

        /// <summary>
        /// Передаёт контроллеру обучения количество предметов, уже находящихся у игрока.
        /// </summary>
        private void ReportInitialAmounts()
        {
            if (inventoryItemsToWatch == null)
            {
                return;
            }

            for (int index = 0; index < inventoryItemsToWatch.Length; index++)
            {
                ItemDefinition item = inventoryItemsToWatch[index];

                if (item == null || item.UsesColorVariant)
                {
                    continue;
                }

                tutorialController.ReportInventoryAmount(
                    item,
                    inventory.GetAmount(item)
                );
            }
        }

        /// <summary>
        /// Проверяет, добавлен ли предмет в список наблюдаемых остатков обучения.
        /// </summary>
        private bool IsWatchedItem(
            ItemDefinition item)
        {
            if (inventoryItemsToWatch == null)
            {
                return false;
            }

            for (int index = 0; index < inventoryItemsToWatch.Length; index++)
            {
                if (inventoryItemsToWatch[index] == item)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Суммирует остатки всех известных цветовых вариантов одного предмета.
        /// </summary>
        private int GetObservedTotalAmount(
            Dictionary<Color32, int> amountsByColor)
        {
            int totalAmount = 0;

            foreach (KeyValuePair<Color32, int> variant in amountsByColor)
            {
                totalAmount += variant.Value;
            }

            return totalAmount;
        }
    }
}
