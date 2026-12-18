using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Показывает фоны панелей в редакторе и хранит их размеры для игровых окон сцены.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GameUIEditorLayout : MonoBehaviour
    {
        public enum PreviewGroup { TasksAndHints, LongHint, Crafting, Mail }

        [SerializeField] private PreviewGroup visibleGroup;
        [SerializeField] private Canvas previewCanvas;
        [SerializeField] private RectTransform tasks;
        [SerializeField] private RectTransform hintSmall;
        [SerializeField] private RectTransform hintLarge;
        [SerializeField] private RectTransform crafting;
        [SerializeField] private RectTransform mailList;
        [SerializeField] private RectTransform letter;

        public RectTransform Tasks => tasks;
        public RectTransform HintSmall => hintSmall;
        public RectTransform HintLarge => hintLarge;
        public RectTransform Crafting => crafting;
        public RectTransform MailList => mailList;
        public RectTransform Letter => letter;

        /// <summary>
        /// Запоминает созданные в сцене панели предварительного просмотра.
        /// </summary>
        public void Configure(Canvas canvas, RectTransform taskPanel, RectTransform smallHint,
            RectTransform largeHint, RectTransform craftPanel, RectTransform mailListPanel,
            RectTransform letterPanel)
        {
            previewCanvas = canvas;
            tasks = taskPanel;
            hintSmall = smallHint;
            hintLarge = largeHint;
            crafting = craftPanel;
            mailList = mailListPanel;
            letter = letterPanel;
            UpdatePreview();
        }

        /// <summary>
        /// Оставляет макет видимым в редакторе и скрывает его при запуске игры.
        /// </summary>
        private void OnEnable()
        {
            UpdatePreview();
        }

        /// <summary>
        /// Переключает группу макетов после выбора в Inspector.
        /// </summary>
        private void OnValidate()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= ApplyDeferredPreview;
            UnityEditor.EditorApplication.delayCall += ApplyDeferredPreview;
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        /// Обновляет видимые макеты после завершения редакторского изменения Inspector.
        /// </summary>
        private void ApplyDeferredPreview()
        {
            if (this != null) UpdatePreview();
        }
#endif

        /// <summary>
        /// Показывает одну группу панелей и убирает наложение редакторских фонов на игровой UI.
        /// </summary>
        private void UpdatePreview()
        {
            if (previewCanvas == null) return;
            previewCanvas.enabled = !Application.isPlaying;
            SetVisible(tasks, visibleGroup == PreviewGroup.TasksAndHints ||
                visibleGroup == PreviewGroup.LongHint);
            SetVisible(hintSmall, visibleGroup == PreviewGroup.TasksAndHints);
            SetVisible(hintLarge, visibleGroup == PreviewGroup.LongHint);
            SetVisible(crafting, visibleGroup == PreviewGroup.Crafting);
            SetVisible(mailList, visibleGroup == PreviewGroup.Mail);
            SetVisible(letter, visibleGroup == PreviewGroup.Mail);
        }

        /// <summary>
        /// Управляет только отображением редакторской картинки, сохраняя её RectTransform.
        /// </summary>
        private static void SetVisible(RectTransform panel, bool visible)
        {
            if (panel != null && panel.gameObject.activeSelf != visible)
                panel.gameObject.SetActive(visible);
        }
    }
}
