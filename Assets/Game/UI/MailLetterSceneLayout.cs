using Game.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Хранит редактируемые элементы письма и обновляет их предпросмотр вне игры.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MailLetterSceneLayout : MonoBehaviour
    {
        public MailPanelUI source;
        public MailLetter previewLetter;
        [HideInInspector] public RectTransform portraitFrame, portrait, sender, messageArea;
        [HideInInspector] public RectTransform sketchFrame, claim, reply, close, attachment, productIcon;
        [HideInInspector] public TMP_Text bodySide, bodyAbove, bodyBelow, bodyPortrait;
        [HideInInspector] public ScrollRect messageScroll;
        [HideInInspector] public Image sketchIcon;
        public RectTransform Root => (RectTransform)transform;
        public bool HasContent => portraitFrame != null && messageScroll != null && bodySide != null;

#if UNITY_EDITOR
        private MailPanelUI _renderer;
        private int _signature;

        /// <summary>
        /// Подключает очистку временного отрисовщика перед запуском игры.
        /// </summary>
        private void OnEnable()
        {
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
            _signature = 0;
        }

        /// <summary>
        /// Обновляет обтекание после перемещения элементов, не пересоздавая сохранённые объекты.
        /// </summary>
        private void Update()
        {
            if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
                !HasContent || source == null || previewLetter == null) return;
            int signature = GetLayoutSignature();
            if (_renderer != null && signature == _signature) return;
            if (_renderer == null)
            {
                GameObject temporary = new GameObject("Mail preview renderer");
                temporary.hideFlags = HideFlags.HideAndDontSave;
                _renderer = temporary.AddComponent<MailPanelUI>();
            }
            UnityEditor.EditorUtility.CopySerialized(source, _renderer);
            _renderer.RenderScenePreview(this);
            _signature = GetLayoutSignature();
        }

        /// <summary>
        /// Учитывает геометрию, настройки текста и изменения исходного письма.
        /// </summary>
        private int GetLayoutSignature()
        {
            unchecked
            {
                int hash = UnityEditor.EditorUtility.GetDirtyCount(source) * 397 +
                    UnityEditor.EditorUtility.GetDirtyCount(previewLetter);
                foreach (RectTransform rect in new[] { Root, portraitFrame, portrait, sender, messageArea,
                    sketchFrame, claim, reply, close, attachment, productIcon })
                {
                    if (rect == null) continue;
                    hash = hash * 397 ^ rect.localPosition.GetHashCode();
                    hash = hash * 397 ^ rect.rect.GetHashCode();
                    hash = hash * 397 ^ rect.localScale.GetHashCode();
                }
                hash = hash * 397 ^ bodySide.fontSize.GetHashCode();
                hash = hash * 397 ^ bodySide.lineSpacing.GetHashCode();
                hash = hash * 397 ^ bodySide.paragraphSpacing.GetHashCode();
                hash = hash * 397 ^ (int)bodySide.alignment;
                hash = hash * 397 ^ sender.GetComponent<TMP_Text>().fontSize.GetHashCode();
                return hash;
            }
        }

        /// <summary>
        /// Удаляет временный компонент до запуска игровых методов жизненного цикла.
        /// </summary>
        private void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingEditMode) ReleaseRenderer();
        }

        /// <summary>
        /// Снимает редакторскую подписку и освобождает только временный отрисовщик.
        /// </summary>
        private void OnDisable()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            ReleaseRenderer();
        }

        /// <summary>
        /// Освобождает временный объект, сохраняя редактируемую иерархию письма.
        /// </summary>
        private void ReleaseRenderer()
        {
            if (_renderer == null) return;
            if (Application.isPlaying) Destroy(_renderer.gameObject);
            else DestroyImmediate(_renderer.gameObject);
            _renderer = null;
        }
#endif
    }
}
