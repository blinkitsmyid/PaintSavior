using System;

using UnityEngine;

namespace Game.Items
{
    /// <summary>
    /// Хранит соответствие цвета шерсти и пары Mesh + Material для визуального клочка.
    /// </summary>
    [CreateAssetMenu(
        fileName = "WoolClumpVisualPalette",
        menuName = "Paint Savior/Items/Wool Clump Visual Palette"
    )]
    public sealed class WoolClumpVisualPalette : ScriptableObject
    {
        /// <summary>
        /// Описывает цвет шерсти, меш и материал одного визуального варианта.
        /// </summary>
        [Serializable]
        private sealed class Entry
        {
            [SerializeField] private Color color = Color.white;
            [SerializeField] private Mesh mesh;
            [SerializeField] private Material material;

            /// <summary>
            /// Возвращает цвет, которому соответствует текстура записи.
            /// </summary>
            public Color Color => color;

            /// <summary>
            /// Возвращает меш визуального варианта.
            /// </summary>
            public Mesh Mesh => mesh;

            /// <summary>
            /// Возвращает материал визуального варианта.
            /// </summary>
            public Material Material => material;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        /// <summary>
        /// Находит Mesh и Material ближайшего цветового варианта шерсти.
        /// </summary>
        public bool TryGetVisualVariant(
            Color color,
            out Mesh mesh,
            out Material material)
        {
            mesh = null;
            material = null;

            if (entries == null ||
                entries.Length == 0)
            {
                return false;
            }

            Color32 targetColor = (Color32)color;
            int bestDistance = int.MaxValue;

            for (int index = 0; index < entries.Length; index++)
            {
                Entry entry = entries[index];

                if (entry == null ||
                    entry.Mesh == null ||
                    entry.Material == null)
                {
                    continue;
                }

                int distance =
                    GetColorDistanceSquared(
                        targetColor,
                        (Color32)entry.Color
                    );

                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                mesh = entry.Mesh;
                material = entry.Material;
            }

            return mesh != null && material != null;
        }

        /// <summary>
        /// Вычисляет квадрат расстояния между двумя цветами в формате Color32.
        /// </summary>
        private static int GetColorDistanceSquared(
            Color32 first,
            Color32 second)
        {
            int redDifference = first.r - second.r;
            int greenDifference = first.g - second.g;
            int blueDifference = first.b - second.b;

            return redDifference * redDifference +
                greenDifference * greenDifference +
                blueDifference * blueDifference;
        }
    }
}
