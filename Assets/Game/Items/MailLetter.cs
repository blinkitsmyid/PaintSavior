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

        public string SenderName => senderName;
        public Sprite SenderPortrait => senderPortrait;
        public string Message => message;
        public ItemDefinition SketchItem => sketchItem;
    }
}
