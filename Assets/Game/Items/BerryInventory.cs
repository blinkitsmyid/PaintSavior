using System;

using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Тип ягоды, который связывает старые игровые системы с определением предмета.
    /// </summary>
    public enum BerryType
    {
        Red = 0,
        Blue = 1,
        Yellow = 2,
        Green = 3,
        Cyan = 4,
        Pink = 5,
        Purple = 6,
        Count = 7
    }

    /// <summary>
    /// Сохраняет прежний API ягод, направляя их количество в общий ItemInventory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BerryInventory : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ItemInventory itemInventory;
        [SerializeField] private ItemDefinition redBerryDefinition;
        [SerializeField] private ItemDefinition blueBerryDefinition;
        [SerializeField] private ItemDefinition yellowBerryDefinition;
        [SerializeField] private ItemDefinition greenBerryDefinition;
        [SerializeField] private ItemDefinition cyanBerryDefinition;
        [SerializeField] private ItemDefinition pinkBerryDefinition;
        [SerializeField] private ItemDefinition purpleBerryDefinition;

        [Header("Berry Capacities")]
        [SerializeField, Min(0)] private int redCapacity = 3;
        [SerializeField, Min(0)] private int blueCapacity = 3;
        [SerializeField, Min(0)] private int yellowCapacity = 3;
        [SerializeField, Min(0)] private int greenCapacity = 3;
        [SerializeField, Min(0)] private int cyanCapacity = 3;
        [SerializeField, Min(0)] private int pinkCapacity = 3;
        [SerializeField, Min(0)] private int purpleCapacity = 3;

        [Header("Starting Amounts")]
        [SerializeField, Min(0)] private int startingRedAmount;
        [SerializeField, Min(0)] private int startingBlueAmount;
        [SerializeField, Min(0)] private int startingYellowAmount;
        [SerializeField, Min(0)] private int startingGreenAmount;
        [SerializeField, Min(0)] private int startingCyanAmount;
        [SerializeField, Min(0)] private int startingPinkAmount;
        [SerializeField, Min(0)] private int startingPurpleAmount;

        /// <summary>
        /// Возвращает выбранный тип ягоды для существующих систем стрельбы и UI.
        /// </summary>
        public BerryType SelectedBerryType { get; private set; }

        /// <summary>
        /// Сообщает об изменении количества ягод, сохраняя прежний контракт подписчиков.
        /// </summary>
        public event Action<BerryType, int, int> AmountChanged;

        /// <summary>
        /// Сообщает о выборе другого типа ягоды.
        /// </summary>
        public event Action<BerryType> SelectedBerryChanged;

        /// <summary>
        /// Находит общий инвентарь игрока и задаёт исходный выбранный тип ягоды.
        /// </summary>
        private void Awake()
        {
            if (itemInventory == null)
            {
                itemInventory = GetComponent<ItemInventory>();
            }

            SelectedBerryType = BerryType.Red;

            if (itemInventory == null)
            {
                Debug.LogError(
                    $"{name}: BerryInventory requires ItemInventory on the same GameObject.",
                    this
                );
            }

            if (redBerryDefinition == null ||
                blueBerryDefinition == null ||
                yellowBerryDefinition == null)
            {
                Debug.LogError(
                    $"{name}: assign Red, Blue and Yellow berry ItemDefinition assets.",
                    this
                );
            }
        }

        /// <summary>
        /// Подписывается на изменения общего инвентаря и добавляет настроенные стартовые ягоды.
        /// </summary>
        private void OnEnable()
        {
            if (itemInventory != null)
            {
                itemInventory.ItemAmountChanged += OnItemAmountChanged;
            }
        }

        /// <summary>
        /// Наполняет общий инвентарь стартовыми количествами после установки подписок.
        /// </summary>
        private void Start()
        {
            AddStartingAmount(BerryType.Red, startingRedAmount);
            AddStartingAmount(BerryType.Blue, startingBlueAmount);
            AddStartingAmount(BerryType.Yellow, startingYellowAmount);
            AddStartingAmount(BerryType.Green, startingGreenAmount);
            AddStartingAmount(BerryType.Cyan, startingCyanAmount);
            AddStartingAmount(BerryType.Pink, startingPinkAmount);
            AddStartingAmount(BerryType.Purple, startingPurpleAmount);
        }

        /// <summary>
        /// Отписывается от общего инвентаря, чтобы не оставить зависший обработчик события.
        /// </summary>
        private void OnDisable()
        {
            if (itemInventory != null)
            {
                itemInventory.ItemAmountChanged -= OnItemAmountChanged;
            }
        }

        /// <summary>
        /// Добавляет ягоды до доступного лимита игрока, используя общий предметный инвентарь.
        /// </summary>
        public bool TryAddBerry(
            BerryType type,
            int amount,
            out int addedAmount,
            bool notifyAsPickup = false)
        {
            addedAmount = 0;

            if (!IsValidType(type) ||
                itemInventory == null ||
                amount <= 0)
            {
                return false;
            }

            ItemDefinition definition = GetDefinition(type);
            int freeCapacity = GetCapacity(type) - GetAmount(type);
            int requestedAmount = Mathf.Min(amount, Mathf.Max(0, freeCapacity));

            if (definition == null || requestedAmount <= 0)
            {
                return false;
            }

            return itemInventory.TryAddItem(
                definition,
                requestedAmount,
                out addedAmount,
                notifyAsPickup: notifyAsPickup
            );
        }

        /// <summary>
        /// Расходует указанное количество ягод из общего инвентаря.
        /// </summary>
        public bool TryConsumeBerry(
            BerryType type,
            int amount = 1)
        {
            if (!IsValidType(type) || itemInventory == null)
            {
                return false;
            }

            ItemDefinition definition = GetDefinition(type);

            return definition != null &&
                itemInventory.TryConsumeItem(
                    definition,
                    amount
                );
        }

        /// <summary>
        /// Возвращает количество ягод указанного типа из общего хранилища.
        /// </summary>
        public int GetAmount(
            BerryType type)
        {
            if (!IsValidType(type) || itemInventory == null)
            {
                return 0;
            }

            ItemDefinition definition = GetDefinition(type);

            return definition != null
                ? itemInventory.GetAmount(definition)
                : 0;
        }

        /// <summary>
        /// Возвращает действующую вместимость ягод с учётом настройки игрока и ItemDefinition.
        /// </summary>
        public int GetCapacity(
            BerryType type)
        {
            if (!IsValidType(type))
            {
                return 0;
            }

            ItemDefinition definition = GetDefinition(type);

            if (definition == null)
            {
                return 0;
            }

            return Mathf.Min(
                GetConfiguredCapacity(type),
                definition.MaxStack
            );
        }

        /// <summary>
        /// Проверяет, осталось ли место для ягод указанного типа.
        /// </summary>
        public bool HasFreeSpace(
            BerryType type)
        {
            return IsValidType(type) &&
                GetAmount(type) < GetCapacity(type);
        }

        /// <summary>
        /// Проверяет наличие хотя бы одной ягоды для выбора или выстрела.
        /// </summary>
        public bool HasBerry(
            BerryType type)
        {
            return IsValidType(type) &&
                GetAmount(type) > 0;
        }

        /// <summary>
        /// Выбирает тип ягоды только при наличии соответствующего предмета в инвентаре.
        /// </summary>
        public bool TrySelectBerry(
            BerryType type)
        {
            if (!HasBerry(type) || SelectedBerryType == type)
            {
                return false;
            }

            SelectedBerryType = type;
            SelectedBerryChanged?.Invoke(type);
            return true;
        }

        /// <summary>
        /// Выбирает первую доступную ягоду в порядке значений BerryType среди всех семи цветов.
        /// </summary>
        public bool TrySelectFirstAvailableBerry()
        {
            for (int index = 0; index < (int)BerryType.Count; index++)
            {
                BerryType type = (BerryType)index;

                if (!HasBerry(type))
                {
                    continue;
                }

                if (SelectedBerryType != type)
                {
                    TrySelectBerry(type);
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// Добавляет стартовое количество конкретного вида ягод с учётом свободного места.
        /// </summary>
        private void AddStartingAmount(
            BerryType type,
            int startingAmount)
        {
            if (itemInventory == null || startingAmount <= 0)
            {
                return;
            }

            ItemDefinition definition = GetDefinition(type);

            if (definition == null)
            {
                return;
            }

            int freeCapacity = GetCapacity(type) - GetAmount(type);
            int amountToAdd = Mathf.Min(startingAmount, Mathf.Max(0, freeCapacity));

            if (amountToAdd > 0)
            {
                itemInventory.TryAddItem(
                    definition,
                    amountToAdd,
                    out _
                );
            }
        }

        /// <summary>
        /// Переводит событие общего инвентаря в прежнее событие количества ягод.
        /// </summary>
        private void OnItemAmountChanged(
            ItemDefinition definition,
            Color32 colorVariant,
            int amount,
            int itemCapacity)
        {
            if (!TryGetBerryType(definition, out BerryType type))
            {
                return;
            }

            AmountChanged?.Invoke(
                type,
                amount,
                GetCapacity(type)
            );
        }

        /// <summary>
        /// Возвращает определение предмета, соответствующее выбранному типу ягоды.
        /// </summary>
        private ItemDefinition GetDefinition(
            BerryType type)
        {
            switch (type)
            {
                case BerryType.Red:
                    return redBerryDefinition;
                case BerryType.Blue:
                    return blueBerryDefinition;
                case BerryType.Yellow:
                    return yellowBerryDefinition;
                case BerryType.Green:
                    return greenBerryDefinition;
                case BerryType.Cyan:
                    return cyanBerryDefinition;
                case BerryType.Pink:
                    return pinkBerryDefinition;
                case BerryType.Purple:
                    return purpleBerryDefinition;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Возвращает лимит ягод, заданный для игрока в Inspector.
        /// </summary>
        private int GetConfiguredCapacity(
            BerryType type)
        {
            switch (type)
            {
                case BerryType.Red:
                    return Mathf.Max(0, redCapacity);
                case BerryType.Blue:
                    return Mathf.Max(0, blueCapacity);
                case BerryType.Yellow:
                    return Mathf.Max(0, yellowCapacity);
                case BerryType.Green:
                    return Mathf.Max(0, greenCapacity);
                case BerryType.Cyan:
                    return Mathf.Max(0, cyanCapacity);
                case BerryType.Pink:
                    return Mathf.Max(0, pinkCapacity);
                case BerryType.Purple:
                    return Mathf.Max(0, purpleCapacity);
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Находит тип ягоды по ссылке на её ItemDefinition для передачи старым подписчикам.
        /// </summary>
        private bool TryGetBerryType(
            ItemDefinition definition,
            out BerryType type)
        {
            if (definition == null)
            {
                type = BerryType.Red;
                return false;
            }

            if (definition == redBerryDefinition)
            {
                type = BerryType.Red;
                return true;
            }

            if (definition == blueBerryDefinition)
            {
                type = BerryType.Blue;
                return true;
            }

            if (definition == yellowBerryDefinition)
            {
                type = BerryType.Yellow;
                return true;
            }

            if (definition == greenBerryDefinition)
            {
                type = BerryType.Green;
                return true;
            }

            if (definition == cyanBerryDefinition)
            {
                type = BerryType.Cyan;
                return true;
            }

            if (definition == pinkBerryDefinition)
            {
                type = BerryType.Pink;
                return true;
            }

            if (definition == purpleBerryDefinition)
            {
                type = BerryType.Purple;
                return true;
            }

            type = BerryType.Red;
            return false;
        }

        /// <summary>
        /// Проверяет, что значение обозначает один из семи типов ягод.
        /// </summary>
        private static bool IsValidType(
            BerryType type)
        {
            return type >= BerryType.Red &&
                type < BerryType.Count;
        }
    }
}
