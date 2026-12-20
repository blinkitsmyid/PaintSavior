using System;
using System.Collections.Generic;

using Game.Items;
using Game.Audio;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Описывает игровые события и состояния, по которым проверяется задание обучения.
    /// </summary>
    public enum TutorialConditionType
    {
        PlayerMoved = 0,
        CameraRotated = 1,
        PlayerJumped = 2,
        BerryPickedUp = 3,
        TargetHit = 4,
        RewardGranted = 5,
        EnteredMeetingZone = 6,
        BerrySelectedManually = 7,
        SheepPaintHit = 8,
        SheepFedWithCarrot = 9,
        SheepPaintCoverageReached = 10,
        SheepStartedMovingToWater = 11,
        SheepPaintWasWashed = 12,
        SheepSheared = 13,
        WoolPickedUp = 14,
        MailboxOpened = 15,
        OrderAccepted = 16,
        EnteredCraftingStationZone = 17,
        RecipeSelected = 18,
        MaterialsLoaded = 19,
        ProductCrafted = 20,
        ProductPickedUp = 21,
        OrderShipped = 22,
        InventoryContainsItem = 23,
        BushFound = 24,
        TargetZoneEntered = 25,
        CraftingStationOpened = 26
    }

    /// <summary>
    /// Определяет событие, при котором игроку следует показать подсказку.
    /// </summary>
    public enum TutorialHintTrigger
    {
        TaskStarted = 0,
        ConditionProgressed = 1,
        TaskCompleted = 2,
        SituationStarted = 3,
        SituationEnded = 4
    }

    /// <summary>
    /// Хранит условие, которое должно быть выполнено для продвижения задания обучения.
    /// </summary>
    [Serializable]
    public sealed class TutorialConditionDefinition
    {
        [SerializeField] private TutorialConditionType conditionType;
        [SerializeField, Min(1)] private int requiredAmount = 1;
        [SerializeField] private ItemDefinition item;
        [Tooltip("Идентификатор объекта или цели в сцене, например учебной овцы или мишени.")]
        [SerializeField] private string targetId;

        /// <summary>
        /// Возвращает тип события или состояния, которое проверяет это условие.
        /// </summary>
        public TutorialConditionType ConditionType => conditionType;

        /// <summary>
        /// Возвращает требуемое количество повторений для счётного условия.
        /// </summary>
        public int RequiredAmount => Mathf.Max(1, requiredAmount);

        /// <summary>
        /// Возвращает предмет, если условие относится к подбору или наличию предметов в инвентаре.
        /// </summary>
        public ItemDefinition Item => item;

        /// <summary>
        /// Возвращает необязательный идентификатор учебного объекта, для которого учитывается событие.
        /// </summary>
        public string TargetId => targetId;
    }

    /// <summary>
    /// Хранит текст и оформление подсказки вместе с условием её показа.
    /// </summary>
    [Serializable]
    public sealed class TutorialHintDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private TutorialHintTrigger trigger;
        [SerializeField] private string title;
        [TextArea(2, 6)]
        [SerializeField] private string message;
        [SerializeField] private Sprite illustration;
        [SerializeField] private AudioCue sound;
        [Tooltip("Пауза после начала подсказки перед звуком.")]
        [SerializeField, Min(0f)] private float delayBeforeSound;
        [Tooltip("Пауза после запуска звука перед показом текста.")]
        [SerializeField, Min(0f)] private float delayAfterSound;
        [SerializeField] private bool largePanel;
        [SerializeField, TextArea(1, 5)] private string controlsText;
        public bool LargePanel => largePanel;
        public string ControlsText => controlsText;
        [Tooltip("Интервал до следующего сообщения, если их несколько. Последнее сообщение остаётся до смены задания.")]
        [SerializeField, Min(0f)] private float visibleDuration = 5f;

        /// <summary>
        /// Возвращает постоянный идентификатор подсказки внутри обучения.
        /// </summary>
        public string Id => id;

        /// <summary>
        /// Возвращает событие задания, при котором нужно показать подсказку.
        /// </summary>
        public TutorialHintTrigger Trigger => trigger;

        /// <summary>
        /// Возвращает заголовок панели подсказок.
        /// </summary>
        public string Title => title;

        /// <summary>
        /// Возвращает основной текст подсказки.
        /// </summary>
        public string Message => message;

        /// <summary>
        /// Возвращает необязательную иллюстрацию для панели подсказок.
        /// </summary>
        public Sprite Illustration => illustration;

        /// <summary>
        /// Возвращает сигнал, который можно воспроизвести перед показом подсказки.
        /// </summary>
        public AudioCue Sound => sound;

        /// <summary>
        /// Возвращает паузу от начала задания до запуска звука подсказки.
        /// </summary>
        public float DelayBeforeSound => Mathf.Max(0f, delayBeforeSound);

        /// <summary>
        /// Возвращает паузу между запуском звука и показом текста подсказки.
        /// </summary>
        public float DelayAfterSound => Mathf.Max(0f, delayAfterSound);

        /// <summary>
        /// Возвращает интервал до следующего сообщения; последнее остаётся до смены задания.
        /// </summary>
        public float VisibleDuration => Mathf.Max(0f, visibleDuration);
    }

    /// <summary>
    /// Описывает награду, выдаваемую после выполнения задания обучения.
    /// </summary>
    [Serializable]
    public sealed class TutorialRewardDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int amount = 1;

        /// <summary>
        /// Возвращает постоянный идентификатор награды, предотвращающий повторную выдачу.
        /// </summary>
        public string Id => id;

        /// <summary>
        /// Возвращает вид предмета, который выдаётся игроку.
        /// </summary>
        public ItemDefinition Item => item;

        /// <summary>
        /// Возвращает количество предметов в награде.
        /// </summary>
        public int Amount => Mathf.Max(1, amount);
    }

    /// <summary>
    /// Описывает одно задание, его проверяемые условия, подсказки и награды.
    /// </summary>
    [Serializable]
    public sealed class TutorialTaskDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string checklistText;
        [SerializeField] private List<TutorialConditionDefinition> conditions =
            new List<TutorialConditionDefinition>();
        [SerializeField] private List<TutorialHintDefinition> hints =
            new List<TutorialHintDefinition>();
        [SerializeField] private List<TutorialRewardDefinition> rewards =
            new List<TutorialRewardDefinition>();

        /// <summary>
        /// Возвращает постоянный идентификатор задания внутри обучения.
        /// </summary>
        public string Id => id;

        /// <summary>
        /// Возвращает короткий текст задания для списка дел.
        /// </summary>
        public string ChecklistText => checklistText;

        /// <summary>
        /// Возвращает условия, которые требуется выполнить для завершения задания.
        /// </summary>
        public IReadOnlyList<TutorialConditionDefinition> Conditions => conditions;

        /// <summary>
        /// Возвращает подсказки, связанные с событиями этого задания.
        /// </summary>
        public IReadOnlyList<TutorialHintDefinition> Hints => hints;

        /// <summary>
        /// Возвращает награды, которые контроллер обучения выдаёт после выполнения задания.
        /// </summary>
        public IReadOnlyList<TutorialRewardDefinition> Rewards => rewards;
    }

    /// <summary>
    /// Группирует упорядоченные задания в отдельную главу обучения.
    /// </summary>
    [Serializable]
    public sealed class TutorialChapterDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string title;
        [SerializeField] private List<TutorialTaskDefinition> tasks =
            new List<TutorialTaskDefinition>();

        /// <summary>
        /// Возвращает постоянный идентификатор главы обучения.
        /// </summary>
        public string Id => id;

        /// <summary>
        /// Возвращает название главы для интерфейса обучения.
        /// </summary>
        public string Title => title;

        /// <summary>
        /// Возвращает упорядоченный список заданий главы.
        /// </summary>
        public IReadOnlyList<TutorialTaskDefinition> Tasks => tasks;
    }

    /// <summary>
    /// Хранит редактируемую в Inspector последовательность глав, заданий, подсказок и наград обучения.
    /// </summary>
    [CreateAssetMenu(
        fileName = "TutorialDefinition",
        menuName = "Paint Savior/Tutorial/Training Definition"
    )]
    public sealed class TutorialDefinition : ScriptableObject
    {
        [SerializeField] private string tutorialId = "main_training";
        [SerializeField] private List<TutorialChapterDefinition> chapters =
            new List<TutorialChapterDefinition>();

        /// <summary>
        /// Возвращает постоянный идентификатор набора данных обучения.
        /// </summary>
        public string TutorialId => tutorialId;

        /// <summary>
        /// Возвращает главы обучения в порядке их прохождения.
        /// </summary>
        public IReadOnlyList<TutorialChapterDefinition> Chapters => chapters;
    }
}
