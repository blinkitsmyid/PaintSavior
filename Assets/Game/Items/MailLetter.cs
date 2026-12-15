using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Хранит данные письма и предмет эскиза, который игрок может забрать.
    /// </summary>
    [CreateAssetMenu(fileName = "MailLetter", menuName = "Paint Savior/Mail/Letter")]
    public sealed class MailLetter : ScriptableObject
    {
        [SerializeField] private string senderName;
        [SerializeField] private Sprite senderPortrait;
        [SerializeField, TextArea(4, 12)] private string message;
        [SerializeField] private ItemDefinition sketchItem;

        [Header("Order reply")]
        [Tooltip("Готовый предмет, который нужно передать с ответом.")]
        [SerializeField] private ItemDefinition completedProduct;
        [SerializeField, Min(1)] private int requiredAmount = 1;
        [Tooltip("Используется, если готовый предмет учитывает цветовые варианты.")]
        [SerializeField] private Color productColor = Color.white;
        [Tooltip("Разрешает сдать готовый предмет любого цвета.")]
        [SerializeField] private bool acceptAnyColor = true;
        [SerializeField, TextArea(3, 10)] private string replyMessage;

        public string SenderName => senderName;
        public Sprite SenderPortrait => senderPortrait;
        public string Message => message;
        public ItemDefinition SketchItem => sketchItem;
        public ItemDefinition CompletedProduct => completedProduct;
        public int RequiredAmount => Mathf.Max(1, requiredAmount);
        public Color32 ProductColor => productColor;
        public bool AcceptAnyColor => acceptAnyColor;
        public string ReplyMessage => replyMessage;
    }
}
