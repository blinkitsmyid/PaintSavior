using UnityEngine;

namespace Game.Interaction
{
    /// <summary>
    /// Хранит настройки точки и текста подсказки для интерактивной цели наведения.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractionPromptTarget : MonoBehaviour
    {
        [Header("Prompt")]
        [Tooltip("Точка над объектом, в которой должна появляться подсказка.")]
        [SerializeField]
        private Transform promptAnchor;

        [Tooltip("Текст действия, который будет показан игроку.")]
        [SerializeField]
        private string promptText = "E";

        [Tooltip("Разрешает показывать подсказку для этой цели.")]
        [SerializeField]
        private bool promptEnabled = true;

        /// <summary>
        /// Возвращает назначенную точку подсказки или корень объекта как резервный вариант.
        /// </summary>
        public Transform PromptAnchor => promptAnchor != null
            ? promptAnchor
            : transform;

        /// <summary>
        /// Возвращает текст действия и подставляет E, если поле оставлено пустым.
        /// </summary>
        public string PromptText => string.IsNullOrWhiteSpace(promptText)
            ? "E"
            : promptText;

        /// <summary>
        /// Показывает, разрешено ли отображать подсказку для этой цели.
        /// </summary>
        public bool PromptEnabled => promptEnabled;

        /// <summary>
        /// Восстанавливает безопасный текст подсказки при очистке поля в Inspector.
        /// </summary>
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(promptText))
            {
                promptText = "E";
            }
        }
    }
}
