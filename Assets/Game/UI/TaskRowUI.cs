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
        private Image _checkbox;
        private GameUITheme _theme;

        /// <summary>
        /// Добавляет рисованную галочку и разделитель, сохраняя отдельную прозрачность текста задания.
        /// </summary>
        public void SetTheme(GameUITheme theme)
        {
            if (theme == null) return;
            _theme = theme;
            if (_checkbox == null)
            {
                GameObject box = new GameObject("Checkbox", typeof(RectTransform), typeof(Image));
                box.transform.SetParent(transform, false);
                _checkbox = box.GetComponent<Image>();
                _checkbox.raycastTarget = false;
                _checkbox.preserveAspect = true;
                RectTransform rect = _checkbox.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(22f, 0f);
                rect.sizeDelta = new Vector2(36f, 36f);
                GameObject line = new GameObject("Separator", typeof(RectTransform), typeof(Image));
                line.transform.SetParent(transform, false);
                Image image = line.GetComponent<Image>();
                GameUITheme.Apply(image, theme.separator);
                image.raycastTarget = false;
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = new Vector2(1f, 0f);
                image.rectTransform.sizeDelta = new Vector2(-6f, 4f);
                image.rectTransform.anchoredPosition = new Vector2(0f, -1f);
            }
            taskText.rectTransform.offsetMin = new Vector2(54f, 7f);
        }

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
                checkmarkText.gameObject.SetActive(_theme == null && completed);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = _theme != null ? 1f : completed
                    ? Mathf.Clamp01(completedAlpha)
                    : active ? 1f : Mathf.Clamp01(pendingAlpha);
            }
            if (_theme != null)
            {
                GameUITheme.Apply(_checkbox, completed ? _theme.checkboxDone : _theme.checkboxEmpty);
                taskText.alpha = completed ? completedAlpha : active ? 1f : pendingAlpha;
            }
        }
    }
}
