using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Отображает одну задачу списка дел и её состояние выполнения.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TaskRowUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text taskText;
        [SerializeField] private TMP_Text checkmarkText;
        [SerializeField] private Image rowBackground;
        [SerializeField] private CanvasGroup canvasGroup;

        /// <summary>
        /// Сохраняет ссылки на элементы строки, созданной панелью списка дел.
        /// </summary>
        public void Initialize(
            TMP_Text label,
            TMP_Text checkmark,
            Image background,
            CanvasGroup group)
        {
            taskText = label;
            checkmarkText = checkmark;
            rowBackground = background;
            canvasGroup = group;
        }

        /// <summary>
        /// Применяет оформление строки, назначенное для всей панели списка дел.
        /// </summary>
        public void SetAppearance(
            TMP_FontAsset font,
            Sprite background,
            Color textColor,
            Color backgroundColor,
            float fontSize)
        {
            if (taskText != null)
            {
                if (font != null)
                {
                    taskText.font = font;
                }

                taskText.color = textColor;
                taskText.fontSize = fontSize;
            }

            if (checkmarkText != null)
            {
                if (font != null)
                {
                    checkmarkText.font = font;
                }

                checkmarkText.color = textColor;
            }

            if (rowBackground != null)
            {
                rowBackground.sprite = background;
                rowBackground.type = background != null && background.border.sqrMagnitude > 0f
                    ? Image.Type.Sliced
                    : Image.Type.Simple;
                rowBackground.color = backgroundColor;
            }
        }

        /// <summary>
        /// Показывает текст и галочку, а выполненную задачу зачёркивает и делает прозрачнее.
        /// </summary>
        public void SetState(
            string label,
            bool completed,
            bool active,
            float completedAlpha,
            float pendingAlpha)
        {
            if (taskText != null)
            {
                taskText.text = label;
                taskText.fontStyle = completed
                    ? FontStyles.Strikethrough
                    : FontStyles.Normal;
            }

            if (checkmarkText != null)
            {
                checkmarkText.gameObject.SetActive(completed);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = completed
                    ? Mathf.Clamp01(completedAlpha)
                    : active ? 1f : Mathf.Clamp01(pendingAlpha);
            }
        }
    }
}
