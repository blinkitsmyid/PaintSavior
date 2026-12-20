using System.Collections;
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
        private int _pendingWoolPickups;
        private Coroutine _pendingWoolRoutine;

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
        /// Подключает события инвентаря и обучения, затем передаёт доступный прогресс.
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
            tutorialController.CurrentTaskChanged += OnCurrentTaskChanged;
            ReportInitialAmounts();
            SchedulePendingWoolReport();
        }

        /// <summary>
        /// Отписывается от событий и останавливает отложенный зачёт при выключении обучения.
        /// </summary>
        private void OnDisable()
        {
            if (tutorialController != null)
            {
                tutorialController.CurrentTaskChanged -= OnCurrentTaskChanged;
            }

            if (_pendingWoolRoutine != null)
            {
                StopCoroutine(_pendingWoolRoutine);
                _pendingWoolRoutine = null;
            }

            if (inventory == null)
            {
                return;
            }

            inventory.ItemPickedUp -= OnItemPickedUp;
            inventory.ItemAmountChanged -= OnItemAmountChanged;
        }

        /// <summary>
        /// Передаёт подбор ягод и сохраняет ранний подбор шерсти до открытия её задания.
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
                if (tutorialController.HasActiveCondition(TutorialConditionType.WoolPickedUp))
                {
                    int amountToReport = amount + _pendingWoolPickups;
                    _pendingWoolPickups = 0;
                    tutorialController.ReportProgress(
                        TutorialConditionType.WoolPickedUp,
                        amountToReport,
                        item
                    );
                }
                else
                {
                    _pendingWoolPickups += amount;
                }
            }
        }

        /// <summary>
        /// Проверяет, можно ли зачесть шерсть, подобранную до открытия её группы заданий.
        /// </summary>
        private void OnCurrentTaskChanged(
            TutorialChapterDefinition chapter,
            TutorialTaskDefinition task)
        {
            SchedulePendingWoolReport();
        }

        /// <summary>
        /// Откладывает зачёт раннего подбора до завершения уведомлений о смене задания.
        /// </summary>
        private void SchedulePendingWoolReport()
        {
            if (_pendingWoolPickups > 0 && _pendingWoolRoutine == null &&
                tutorialController.HasActiveCondition(TutorialConditionType.WoolPickedUp))
            {
                _pendingWoolRoutine = StartCoroutine(ReportPendingWoolNextFrame());
            }
        }

        /// <summary>
        /// Передаёт накопленный подбор новой группе после завершения текущего перехода.
        /// </summary>
        private IEnumerator ReportPendingWoolNextFrame()
        {
            yield return null;
            _pendingWoolRoutine = null;

            if (_pendingWoolPickups <= 0 ||
                !tutorialController.HasActiveCondition(TutorialConditionType.WoolPickedUp))
            {
                yield break;
            }

            int amountToReport = _pendingWoolPickups;
            _pendingWoolPickups = 0;
            tutorialController.ReportProgress(
                TutorialConditionType.WoolPickedUp,
                amountToReport,
                woolItem
            );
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
