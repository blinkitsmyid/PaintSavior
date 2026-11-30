using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Определяет группу предмета для интерфейса и будущих игровых систем.
    /// </summary>
    public enum ItemCategory
    {
        Berry = 0,
        Material = 1,
        Currency = 2,
        Product = 3,
        Other = 4
    }

    /// <summary>
    /// Хранит неизменяемые настройки вида предмета, используемые инвентарём и интерфейсом.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ItemDefinition",
        menuName = "Paint Savior/Inventory/Item Definition"
    )]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Уникальный стабильный ID предмета для игровых систем и будущего сохранения.")]
        [SerializeField] private string itemId;

        [SerializeField] private string displayName;

        [SerializeField] private Sprite icon;

        [SerializeField] private ItemCategory category = ItemCategory.Other;

        [Header("Stack")]
        [Tooltip("Максимальное количество предмета в одном стеке или цветовом варианте.")]
        [SerializeField, Min(1)] private int maxStack = 99;

        [Tooltip("Включите для предметов, которые складываются отдельно по цвету, например для цветной шерсти.")]
        [SerializeField] private bool usesColorVariant;

        /// <summary>
        /// Возвращает стабильный идентификатор предмета.
        /// </summary>
        public string ItemId => itemId;

        /// <summary>
        /// Возвращает отображаемое название предмета.
        /// </summary>
        public string DisplayName => displayName;

        /// <summary>
        /// Возвращает иконку предмета для пользовательского интерфейса.
        /// </summary>
        public Sprite Icon => icon;

        /// <summary>
        /// Возвращает категорию предмета.
        /// </summary>
        public ItemCategory Category => category;

        /// <summary>
        /// Возвращает максимальное количество предмета в одном стеке.
        /// </summary>
        public int MaxStack => Mathf.Max(1, maxStack);

        /// <summary>
        /// Показывает, должен ли инвентарь учитывать цвет как часть вида предмета.
        /// </summary>
        public bool UsesColorVariant => usesColorVariant;

        /// <summary>
        /// Поддерживает допустимое значение лимита стека при настройке предмета в Inspector.
        /// </summary>
        private void OnValidate()
        {
            maxStack = Mathf.Max(1, maxStack);
        }
    }
}
