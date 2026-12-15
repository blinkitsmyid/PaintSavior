using System;
using System.Collections.Generic;

using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Хранит количества предметов игрока и сообщает об изменениях для интерфейса и игровых систем.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Inventory/Item Inventory")]
    public sealed class ItemInventory : MonoBehaviour
    {
        private readonly Dictionary<ItemDefinition, Dictionary<Color32, int>> _amounts =
            new Dictionary<ItemDefinition, Dictionary<Color32, int>>();

        /// <summary>
        /// Передаёт вид предмета, цветовой вариант, новое количество и лимит стека после изменения.
        /// </summary>
        public event Action<ItemDefinition, Color32, int, int> ItemAmountChanged;

        /// <summary>
        /// Сообщает о предметах, явно добавленных в результате подбора в игровом мире.
        /// </summary>
        public event Action<ItemDefinition, Color32, int> ItemPickedUp;

        /// <summary>
        /// Возвращает количество предмета с указанным цветовым вариантом.
        /// </summary>
        public int GetAmount(
            ItemDefinition definition,
            Color32 colorVariant = default)
        {
            if (definition == null)
            {
                return 0;
            }

            Color32 normalizedColor =
                NormalizeColorVariant(
                    definition,
                    colorVariant
                );

            return _amounts.TryGetValue(
                    definition,
                    out Dictionary<Color32, int> variants
                ) &&
                variants.TryGetValue(
                    normalizedColor,
                    out int amount
                )
                    ? amount
                    : 0;
        }

        /// <summary>
        /// Проверяет, достаточно ли предметов указанного варианта для операции.
        /// </summary>
        public bool HasItem(
            ItemDefinition definition,
            int requiredAmount = 1,
            Color32 colorVariant = default)
        {
            return requiredAmount > 0 &&
                GetAmount(
                    definition,
                    colorVariant
                ) >= requiredAmount;
        }

        /// <summary>
        /// Находит цветовой стек, которого достаточно для передачи заказа.
        /// </summary>
        public bool TryFindColor(ItemDefinition definition, int amount, out Color32 color)
        {
            color = default;
            if (definition == null || !definition.UsesColorVariant || amount <= 0 ||
                !_amounts.TryGetValue(definition, out Dictionary<Color32, int> variants))
                return false;

            foreach (KeyValuePair<Color32, int> variant in variants)
            {
                if (variant.Value < amount) continue;
                color = variant.Key;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Добавляет предметы до лимита стека и при необходимости сообщает об успешном подборе.
        /// </summary>
        public bool TryAddItem(
            ItemDefinition definition,
            int amount,
            out int addedAmount,
            Color32 colorVariant = default,
            bool notifyAsPickup = false)
        {
            addedAmount = 0;

            if (definition == null || amount <= 0)
            {
                return false;
            }

            Color32 normalizedColor =
                NormalizeColorVariant(
                    definition,
                    colorVariant
                );

            Dictionary<Color32, int> variants =
                GetOrCreateVariants(definition);

            variants.TryGetValue(
                normalizedColor,
                out int currentAmount
            );

            int freeCapacity =
                Mathf.Max(
                    0,
                    definition.MaxStack - currentAmount
                );

            addedAmount =
                Mathf.Min(
                    amount,
                    freeCapacity
                );

            if (addedAmount <= 0)
            {
                return false;
            }

            int newAmount =
                currentAmount + addedAmount;

            variants[normalizedColor] = newAmount;
            ItemAmountChanged?.Invoke(
                definition,
                normalizedColor,
                newAmount,
                definition.MaxStack
            );

            if (notifyAsPickup)
            {
                ItemPickedUp?.Invoke(
                    definition,
                    normalizedColor,
                    addedAmount
                );
            }

            return true;
        }

        /// <summary>
        /// Расходует предметы указанного варианта только при достаточном количестве.
        /// </summary>
        public bool TryConsumeItem(
            ItemDefinition definition,
            int amount = 1,
            Color32 colorVariant = default)
        {
            if (definition == null || amount <= 0)
            {
                return false;
            }

            Color32 normalizedColor =
                NormalizeColorVariant(
                    definition,
                    colorVariant
                );

            if (!_amounts.TryGetValue(
                    definition,
                    out Dictionary<Color32, int> variants
                ) ||
                !variants.TryGetValue(
                    normalizedColor,
                    out int currentAmount
                ) ||
                currentAmount < amount)
            {
                return false;
            }

            int newAmount =
                currentAmount - amount;

            if (newAmount == 0)
            {
                variants.Remove(normalizedColor);

                if (variants.Count == 0)
                {
                    _amounts.Remove(definition);
                }
            }
            else
            {
                variants[normalizedColor] = newAmount;
            }

            ItemAmountChanged?.Invoke(
                definition,
                normalizedColor,
                newAmount,
                definition.MaxStack
            );

            return true;
        }

        /// <summary>
        /// Возвращает или создаёт таблицу цветовых вариантов для указанного вида предмета.
        /// </summary>
        private Dictionary<Color32, int> GetOrCreateVariants(
            ItemDefinition definition)
        {
            if (_amounts.TryGetValue(
                    definition,
                    out Dictionary<Color32, int> variants
                ))
            {
                return variants;
            }

            variants =
                new Dictionary<Color32, int>();

            _amounts.Add(
                definition,
                variants
            );

            return variants;
        }

        /// <summary>
        /// Сбрасывает цвет у обычных предметов и сохраняет его только для предметов с цветовыми вариантами.
        /// </summary>
        private static Color32 NormalizeColorVariant(
            ItemDefinition definition,
            Color32 colorVariant)
        {
            return definition.UsesColorVariant
                ? colorVariant
                : default;
        }
    }
}
