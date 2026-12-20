using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Хранит общее оформление интерфейса со ссылками на сохранённые TMP-шрифты.
    /// </summary>
    [CreateAssetMenu(fileName = "GameUITheme", menuName = "Paint Savior/UI Theme")]
    public sealed class GameUITheme : ScriptableObject
    {
        // Keep the entire design area visible. Extra space belongs to the wider axis.
        public static void ConfigureCanvas(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        [Header("Fonts")]
        public TMP_FontAsset titleSource;
        public TMP_FontAsset bodySource;
        public Color textColor = new Color32(123, 27, 23, 255);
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
        [Header("Tutorial control icons")]
        public Sprite controlWasd;
        public Sprite controlSpace;
        public Sprite controlMouse;
        public Sprite controlShift;
        public Sprite controlE;
        public Sprite controlQ;
        public Sprite controlI;
        public Sprite controlLeftMouse;
        public Sprite controlMiddleMouse;
        public Sprite controlRightMouse;
        [Header("Colored wool and socks")]
        [Tooltip("Порядок: красный, жёлтый, синий, зелёный, голубой, розовый, фиолетовый.")]
        public Color[] woolPaletteColors;
        [Tooltip("Тот же порядок, что у Wool Palette Colors.")]
        public Sprite[] woolColors;
        [Tooltip("Тот же порядок, что у Wool Palette Colors.")]
        public Sprite[] sockSketches;
        [Tooltip("Готовые носки в том же порядке, что у Wool Palette Colors.")]
        public Sprite[] sockProducts;

        public TMP_FontAsset TitleFont =>
            titleSource != null ? titleSource : TMP_Settings.defaultFontAsset;

        public TMP_FontAsset BodyFont =>
            bodySource != null ? bodySource : TMP_Settings.defaultFontAsset;

        /// <summary>
        /// Возвращает изображение клавиши для строки управления в подсказке.
        /// </summary>
        public Sprite GetControlIcon(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            switch (key.Trim().ToLowerInvariant())
            {
                case "wasd": return controlWasd;
                case "space": return controlSpace;
                case "мышь": return controlMouse;
                case "shift": return controlShift;
                case "e": return controlE;
                case "q": return controlQ;
                case "i": return controlI;
                case "лкм": return controlLeftMouse;
                case "колёсико": return controlMiddleMouse;
                case "пкм": return controlRightMouse;
                default: return null;
            }
        }

        /// <summary>
        /// Находит близкий цвет палитры для игрового варианта шерсти.
        /// </summary>
        public int FindWoolColorIndex(Color32 color)
        {
            if (woolPaletteColors == null || woolPaletteColors.Length == 0)
            {
                return -1;
            }

            int bestIndex = -1;
            int bestDistance = int.MaxValue;
            for (int index = 0; index < woolPaletteColors.Length; index++)
            {
                Color32 paletteColor = woolPaletteColors[index];
                int red = color.r - paletteColor.r;
                int green = color.g - paletteColor.g;
                int blue = color.b - paletteColor.b;
                int distance = red * red + green * green + blue * blue;
                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                bestIndex = index;
            }

            return bestDistance <= 900 ? bestIndex : -1;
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
