using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Хранит общее оформление интерфейса и создаёт по одному динамическому TMP-шрифту для каждого начертания.
    /// </summary>
    [CreateAssetMenu(fileName = "GameUITheme", menuName = "Paint Savior/UI Theme")]
    public sealed class GameUITheme : ScriptableObject
    {
        [Header("Fonts")]
        public Font titleSource;
        public Font bodySource;
        public Color textColor = new Color32(139, 28, 20, 255);
        [Header("Panels")]
        public Sprite tasks;
        public Sprite hintLarge;
        public Sprite hintSmall;
        public Sprite crafting;
        public Sprite confirmation;
        public Sprite mailList;
        public Sprite letter;
        [Header("Details")]
        public Sprite button;
        public Sprite checkboxEmpty;
        public Sprite checkboxDone;
        public Sprite separator;
        public Sprite close;
        public Sprite mailItem;
        public Sprite craftSlot;
        public Sprite sketchFrame;
        public Sprite sketch;
        [Tooltip("Порядок: красный, жёлтый, синий, зелёный, голубой, розовый, фиолетовый.")]
        public Sprite[] woolColors;

        [System.NonSerialized] private TMP_FontAsset _title;
        [System.NonSerialized] private TMP_FontAsset _body;
        public TMP_FontAsset TitleFont => GetFont(titleSource, ref _title);
        public TMP_FontAsset BodyFont => GetFont(bodySource, ref _body);

        /// <summary>
        /// Создаёт шрифт с динамическим атласом, чтобы поддерживать изменяемый русский текст писем.
        /// </summary>
        private static TMP_FontAsset GetFont(Font source, ref TMP_FontAsset cached)
        {
            if (source == null) return TMP_Settings.defaultFontAsset;
            if (cached == null)
            {
                cached = TMP_FontAsset.CreateFontAsset(source, 64, 6,
                    GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                cached.name = source.name + " Runtime SDF";
                cached.hideFlags = HideFlags.DontSave;
            }
            return cached;
        }

        /// <summary>
        /// Освобождает созданные атласы и материалы при выгрузке оформления.
        /// </summary>
        private void OnDisable()
        {
            ReleaseFont(ref _title);
            ReleaseFont(ref _body);
        }

        /// <summary>
        /// Удаляет только временные объекты шрифта, не изменяя исходный файл TTF.
        /// </summary>
        private static void ReleaseFont(ref TMP_FontAsset font)
        {
            if (font == null) return;
            foreach (Texture2D atlas in font.atlasTextures)
                ReleaseObject(atlas);
            ReleaseObject(font.material);
            ReleaseObject(font);
            font = null;
        }

        /// <summary>
        /// Удаляет временный объект шрифта способом, допустимым в текущем режиме Unity.
        /// </summary>
        private static void ReleaseObject(Object temporary)
        {
            if (temporary == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                DestroyImmediate(temporary);
                return;
            }
#endif
            Destroy(temporary);
        }

        /// <summary>
        /// Назначает цветной рисунок без дополнительного оттенка; границы спрайта включают растяжение рамки.
        /// </summary>
        public static void Apply(Image image, Sprite sprite)
        {
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.color = Color.white;
            image.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        }
    }
}
