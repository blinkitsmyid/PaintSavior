using System.Collections.Generic;

using UnityEngine;
using UnityEngine.Rendering;

using Game.Sheep.AI;

namespace Game.Paint
{
    [RequireComponent(typeof(SheepPaintController))]
    public sealed class SheepPaintRenderer : MonoBehaviour
    {
        /// <summary>
        /// Описывает долю одного фактически присутствующего цвета в текущей UV-маске краски.
        /// </summary>
        public readonly struct PaintColorCoverage
        {
            /// <summary>
            /// Создаёт неизменяемую запись цвета, числа его пикселей и нормализованной доли.
            /// </summary>
            public PaintColorCoverage(
                Color color,
                int pixelCount,
                float normalizedShare)
            {
                Color = color;
                PixelCount = Mathf.Max(0, pixelCount);
                NormalizedShare = Mathf.Clamp01(normalizedShare);
            }

            /// <summary>
            /// Возвращает фактический цвет краски, найденный на поверхности.
            /// </summary>
            public Color Color { get; }

            /// <summary>
            /// Возвращает число окрашенных пикселей, отнесённых к этому цвету.
            /// </summary>
            public int PixelCount { get; }

            /// <summary>
            /// Возвращает долю цвета среди всех окрашенных пикселей в диапазоне от нуля до единицы.
            /// </summary>
            public float NormalizedShare { get; }
        }

        private const string CoverageStampShaderName =
            "Hidden/Game/PaintCoverageStamp";

        private const string PaintShaderName =
            "Game/Paint/SheepPaint";

        private const int BytesPerPixel = 4;
        private const int AlphaByteIndex = 3;
        private const byte AlphaCutoff = 2;
        private const int ExpectedPaintColorCount = 7;

        private static readonly int PaintBlobMaskId =
            Shader.PropertyToID("_PaintBlobMask");

        private static readonly int PaintCoverageTextureId =
            Shader.PropertyToID("_PaintCoverageTexture");

        private static readonly int PaintSpreadTextureId =
            Shader.PropertyToID("_PaintSpreadTexture");

        private static readonly int PaintSpreadProgressId =
            Shader.PropertyToID("_PaintSpreadProgress");

        private static readonly int StampDataId =
            Shader.PropertyToID("_StampData");

        private static readonly int StampColorId =
            Shader.PropertyToID("_StampColor");

        [Header("Paint Mask")]
        [SerializeField] private int paintTextureSize = 256;

        private SheepPaintController _paintController;
        private SheepPaintCoverage _paintCoverage;
        private SheepWoolGrowth _woolGrowth;
        private MaterialPropertyBlock _propertyBlock;
        private Renderer _renderer;
        private Material _stampMaterial;
        private RenderTexture _paintTexture;
        private RenderTexture _paintScratchTexture;
        private bool _coverageReadbackInFlight;
        private bool _coverageReadbackQueued;
        private bool _isDestroying;
        private readonly List<PaintColorCoverage> _colorCoverage =
            new(ExpectedPaintColorCount);
        private readonly List<Color32> _trackedPaintColors =
            new(ExpectedPaintColorCount);
        private readonly List<int> _trackedColorPixelCounts =
            new(ExpectedPaintColorCount);

        /// <summary>
        /// Возвращает фактический размер текстур, используемый Renderer для маски покраски.
        /// </summary>
        public int PaintTextureSize =>
            Mathf.Max(32, paintTextureSize);

        /// <summary>
        /// Возвращает актуальное распределение цветов среди уже окрашенных пикселей UV-маски.
        /// </summary>
        public IReadOnlyList<PaintColorCoverage> ColorCoverage =>
            _colorCoverage;

        /// <summary>
        /// Находит зависимости и создаёт ресурсы постоянной UV-маски овцы.
        /// </summary>
        private void Awake()
        {
            _paintController =
                GetComponent<SheepPaintController>();

            _paintCoverage =
                GetComponent<SheepPaintCoverage>();

            _woolGrowth =
                GetComponent<SheepWoolGrowth>();

            _renderer =
                FindActivePaintRenderer();

            _propertyBlock =
                new MaterialPropertyBlock();

            if (_renderer == null)
            {
                Debug.LogWarning(
                    $"{name}: paint surface Renderer is missing."
                );

                return;
            }

            CreateStampMaterial();
            CreatePaintTextures();
        }

        /// <summary>
        /// Подписывается на добавление и удаление пятен для изменения UV-маски.
        /// </summary>
        private void OnEnable()
        {
            if (_paintController == null)
            {
                return;
            }

            _paintController.BlobCreated += OnBlobCreated;
            _paintController.BlobRemoved += OnBlobRemoved;

            if (_woolGrowth != null)
            {
                _woolGrowth.StageChanged += OnWoolStageChanged;
            }
        }

        /// <summary>
        /// Отписывается от событий контроллера при отключении рендерера.
        /// </summary>
        private void OnDisable()
        {
            if (_paintController != null)
            {
                _paintController.BlobCreated -= OnBlobCreated;
                _paintController.BlobRemoved -= OnBlobRemoved;
            }

            if (_woolGrowth != null)
            {
                _woolGrowth.StageChanged -= OnWoolStageChanged;
            }
        }

        /// <summary>
        /// Восстанавливает маску из текущего глобального списка пятен после запуска объекта.
        /// </summary>
        private void Start()
        {
            RefreshActiveRenderer();
            RebuildPaintTexture();
        }

        /// <summary>
        /// Обновляет ссылку на активную визуальную модель с шейдером покраски.
        /// </summary>
        private void RefreshActiveRenderer()
        {
            Renderer activeRenderer =
                FindActivePaintRenderer();

            if (activeRenderer == null)
            {
                Debug.LogWarning(
                    $"{name}: active renderer with shader " +
                    $"'{PaintShaderName}' is missing.",
                    this
                );
                return;
            }

            _renderer = activeRenderer;
            UpdateStampMaterialMask();
        }

        /// <summary>
        /// Находит активный Renderer, у которого хотя бы один материал использует шейдер покраски.
        /// </summary>
        private Renderer FindActivePaintRenderer()
        {
            Renderer[] renderers =
                GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer candidate = renderers[i];

                if (!candidate.gameObject.activeInHierarchy ||
                    !UsesPaintShader(candidate))
                {
                    continue;
                }

                return candidate;
            }

            return null;
        }

        /// <summary>
        /// Проверяет, содержит ли Renderer материал с шейдером покраски.
        /// </summary>
        private static bool UsesPaintShader(
            Renderer candidate)
        {
            Material[] materials = candidate.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if (material != null &&
                    material.shader != null &&
                    material.shader.name == PaintShaderName)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Обновляет визуальную поверхность и повторно применяет накопленные кляксы после смены шерсти.
        /// </summary>
        private void OnWoolStageChanged(
            WoolGrowthStage previousStage,
            WoolGrowthStage nextStage)
        {
            RefreshActiveRenderer();
            RebuildPaintTexture();
        }

        /// <summary>
        /// Наносит новое пятно в постоянную UV-маску.
        /// </summary>
        private void OnBlobCreated(
            PaintHit hit,
            PaintBlobData blob)
        {
            StampBlob(blob);
            ApplyPaintTextureToSurface();
            RequestCoverageReadback();
        }

        /// <summary>
        /// Пересобирает маску после удаления пятна, чтобы корректно убрать его вклад.
        /// </summary>
        private void OnBlobRemoved(
            PaintBlobData blob)
        {
            RebuildPaintTexture();
        }

        /// <summary>
        /// Создаёт материал, который наносит одно пятно поверх предыдущего состояния маски.
        /// </summary>
        private void CreateStampMaterial()
        {
            Shader stampShader =
                Shader.Find(CoverageStampShaderName);

            if (stampShader == null)
            {
                Debug.LogError(
                    $"{name}: shader '{CoverageStampShaderName}' was not found."
                );

                return;
            }

            _stampMaterial =
                new Material(stampShader)
                {
                    name = $"{name}_PaintCoverageStamp",
                    hideFlags = HideFlags.HideAndDontSave
                };

            Texture blobMask =
                _renderer.sharedMaterial != null
                    ? _renderer.sharedMaterial.GetTexture(PaintBlobMaskId)
                    : null;

            _stampMaterial.SetTexture(
                PaintBlobMaskId,
                blobMask != null
                    ? blobMask
                    : Texture2D.whiteTexture
            );
        }

        /// <summary>
        /// Обновляет текстуру формы кляксы из текущего активного материала.
        /// </summary>
        private void UpdateStampMaterialMask()
        {
            if (_stampMaterial == null || _renderer == null)
            {
                return;
            }

            Texture blobMask = null;
            Material[] materials = _renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if (material == null ||
                    !material.HasProperty(PaintBlobMaskId))
                {
                    continue;
                }

                blobMask = material.GetTexture(PaintBlobMaskId);
                break;
            }

            _stampMaterial.SetTexture(
                PaintBlobMaskId,
                blobMask != null
                    ? blobMask
                    : Texture2D.whiteTexture
            );
        }

        /// <summary>
        /// Создаёт две одинаковые текстуры для безопасного ping-pong нанесения пятен.
        /// </summary>
        private void CreatePaintTextures()
        {
            int textureSize =
                Mathf.Max(32, paintTextureSize);

            _paintTexture =
                CreatePaintTexture(
                    $"{name}_PaintMask_A",
                    textureSize
                );

            _paintScratchTexture =
                CreatePaintTexture(
                    $"{name}_PaintMask_B",
                    textureSize
                );

            ClearRenderTexture(_paintTexture);
            ClearRenderTexture(_paintScratchTexture);
        }

        /// <summary>
        /// Создаёт одну линейную ARGB-текстуру для хранения цвета и степени покрытия.
        /// </summary>
        private RenderTexture CreatePaintTexture(
            string textureName,
            int textureSize)
        {
            RenderTexture texture =
                new RenderTexture(
                    textureSize,
                    textureSize,
                    0,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Linear
                )
                {
                    name = textureName,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };

            texture.Create();
            return texture;
        }

        /// <summary>
        /// Наносит одно пятно поверх текущей текстуры и меняет активную сторону ping-pong пары.
        /// </summary>
        private void StampBlob(
            PaintBlobData blob)
        {
            if (_stampMaterial == null ||
                _paintTexture == null ||
                _paintScratchTexture == null)
            {
                return;
            }

            _stampMaterial.SetVector(
                StampDataId,
                new Vector4(
                    blob.UV.x,
                    blob.UV.y,
                    blob.Size,
                    blob.Rotation * Mathf.Deg2Rad
                )
            );

            _stampMaterial.SetColor(
                StampColorId,
                blob.Color
            );

            Graphics.Blit(
                _paintTexture,
                _paintScratchTexture,
                _stampMaterial
            );

            SwapPaintTextures();
        }

        /// <summary>
        /// Пересобирает постоянную маску из всех пятен в глобальном порядке нанесения.
        /// </summary>
        private void RebuildPaintTexture()
        {
            if (_paintController == null ||
                _paintTexture == null ||
                _paintScratchTexture == null)
            {
                return;
            }

            ClearRenderTexture(_paintTexture);
            ClearRenderTexture(_paintScratchTexture);

            if (_paintController.BlobsInOrder.Count == 0)
            {
                ClearColorCoverage();
            }

            for (int i = 0; i < _paintController.BlobsInOrder.Count; i++)
            {
                StampBlob(
                    _paintController.BlobsInOrder[i]
                );
            }

            ApplyPaintTextureToSurface();
            RequestCoverageReadback();
        }

        /// <summary>
        /// Передаёт текущую текстуру покрытия в материал поверхности через MaterialPropertyBlock.
        /// </summary>
        private void ApplyPaintTextureToSurface()
        {
            if (_renderer == null || _paintTexture == null)
            {
                return;
            }

            _renderer.GetPropertyBlock(
                _propertyBlock
            );

            _propertyBlock.SetTexture(
                PaintCoverageTextureId,
                _paintTexture
            );

            _renderer.SetPropertyBlock(
                _propertyBlock
            );
        }

        /// <summary>
        /// Передаёт целевую карту и степень её смешивания в активный материал овцы.
        /// </summary>
        public void ApplySpreadVisual(
            Texture spreadTexture,
            float progress)
        {
            if (_renderer == null)
            {
                return;
            }

            _renderer.GetPropertyBlock(
                _propertyBlock
            );

            _propertyBlock.SetTexture(
                PaintSpreadTextureId,
                spreadTexture
            );

            _propertyBlock.SetFloat(
                PaintSpreadProgressId,
                Mathf.Clamp01(progress)
            );

            _renderer.SetPropertyBlock(
                _propertyBlock
            );
        }

        /// <summary>
        /// Отключает визуальное распространение и возвращает отображение к отдельным кляксам.
        /// </summary>
        public void ResetSpreadVisual()
        {
            ApplySpreadVisual(
                Texture2D.blackTexture,
                0f
            );
        }

        /// <summary>
        /// Очищает RenderTexture прозрачным цветом и восстанавливает предыдущую активную текстуру.
        /// </summary>
        private void ClearRenderTexture(
            RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            RenderTexture previous =
                RenderTexture.active;

            RenderTexture.active = texture;
            GL.Clear(
                true,
                true,
                Color.clear
            );
            RenderTexture.active = previous;
        }

        /// <summary>
        /// Меняет местами исходную и промежуточную текстуры маски.
        /// </summary>
        private void SwapPaintTextures()
        {
            RenderTexture temporary =
                _paintTexture;

            _paintTexture =
                _paintScratchTexture;

            _paintScratchTexture =
                temporary;
        }

        /// <summary>
        /// Освобождает графические ресурсы маски и временного материала при уничтожении объекта.
        /// </summary>
        private void OnDestroy()
        {
            _isDestroying = true;

            ReleasePaintTexture(_paintTexture);
            ReleasePaintTexture(_paintScratchTexture);

            if (_stampMaterial != null)
            {
                Destroy(_stampMaterial);
            }

        }

        /// <summary>
        /// Запрашивает асинхронное чтение цвета и альфа-канала текущей UV-маски.
        /// </summary>
        private void RequestCoverageReadback()
        {
            if (_paintTexture == null ||
                _isDestroying)
            {
                return;
            }

            if (_coverageReadbackInFlight)
            {
                _coverageReadbackQueued = true;
                return;
            }

            _coverageReadbackInFlight = true;

            AsyncGPUReadback.Request(
                _paintTexture,
                0,
                TextureFormat.RGBA32,
                OnCoverageReadbackCompleted
            );
        }

        /// <summary>
        /// Обрабатывает результат чтения маски, обновляет доли цветов и передаёт покрытие компоненту состояния.
        /// </summary>
        private void OnCoverageReadbackCompleted(
            AsyncGPUReadbackRequest request)
        {
            _coverageReadbackInFlight = false;

            if (!_isDestroying &&
                !request.hasError)
            {
                var data =
                    request.GetData<byte>();

                float coverage =
                    UpdateCoverageData(data);

                if (_paintCoverage != null)
                {
                    _paintCoverage.SetCoverage(coverage);
                }
            }

            if (!_coverageReadbackQueued || _isDestroying)
            {
                _coverageReadbackQueued = false;
                return;
            }

            _coverageReadbackQueued = false;
            RequestCoverageReadback();
        }

        /// <summary>
        /// Вычисляет общее покрытие и группирует окрашенные пиксели по ближайшему фактическому цвету пятен.
        /// </summary>
        private float UpdateCoverageData(
            Unity.Collections.NativeArray<byte> data)
        {
            ClearColorCoverage();
            CollectTrackedPaintColors();

            int totalPixelCount =
                data.Length / BytesPerPixel;

            if (totalPixelCount == 0)
            {
                return 0f;
            }

            int paintedPixelCount = 0;
            bool hasTrackedPaintColors =
                _trackedPaintColors.Count > 0;

            for (int dataIndex = 0;
                 dataIndex + AlphaByteIndex < data.Length;
                 dataIndex += BytesPerPixel)
            {
                if (data[dataIndex + AlphaByteIndex] <= AlphaCutoff)
                {
                    continue;
                }

                paintedPixelCount++;

                if (!hasTrackedPaintColors)
                {
                    continue;
                }

                Color32 pixelColor =
                    new Color32(
                        data[dataIndex],
                        data[dataIndex + 1],
                        data[dataIndex + 2],
                        255
                    );

                int colorIndex =
                    FindClosestTrackedColorIndex(pixelColor);

                if (colorIndex < 0)
                {
                    continue;
                }

                _trackedColorPixelCounts[colorIndex]++;
            }

            if (!hasTrackedPaintColors ||
                paintedPixelCount == 0)
            {
                return paintedPixelCount /
                    (float)totalPixelCount;
            }

            for (int colorIndex = 0;
                 colorIndex < _trackedPaintColors.Count;
                 colorIndex++)
            {
                int colorPixelCount =
                    _trackedColorPixelCounts[colorIndex];

                if (colorPixelCount == 0)
                {
                    continue;
                }

                _colorCoverage.Add(
                    new PaintColorCoverage(
                        _trackedPaintColors[colorIndex],
                        colorPixelCount,
                        colorPixelCount /
                            (float)paintedPixelCount
                    )
                );
            }

            return paintedPixelCount /
                (float)totalPixelCount;
        }

        /// <summary>
        /// Собирает уникальные цвета существующих пятен, которые являются эталонами для анализа маски.
        /// </summary>
        private void CollectTrackedPaintColors()
        {
            if (_paintController == null)
            {
                return;
            }

            for (int blobIndex = 0;
                 blobIndex < _paintController.BlobsInOrder.Count;
                 blobIndex++)
            {
                Color32 blobColor =
                    (Color32)_paintController.BlobsInOrder[
                        blobIndex
                    ].Color;

                if (FindTrackedColorIndex(blobColor) >= 0)
                {
                    continue;
                }

                _trackedPaintColors.Add(blobColor);
                _trackedColorPixelCounts.Add(0);
            }
        }

        /// <summary>
        /// Возвращает индекс точного эталонного цвета или -1, если цвет ещё не был зарегистрирован.
        /// </summary>
        private int FindTrackedColorIndex(
            Color32 color)
        {
            for (int colorIndex = 0;
                 colorIndex < _trackedPaintColors.Count;
                 colorIndex++)
            {
                if (_trackedPaintColors[colorIndex].Equals(color))
                {
                    return colorIndex;
                }
            }

            return -1;
        }

        /// <summary>
        /// Возвращает индекс эталонного цвета с наименьшей квадратичной дистанцией до пикселя маски.
        /// </summary>
        private int FindClosestTrackedColorIndex(
            Color32 pixelColor)
        {
            int closestIndex = -1;
            int closestDistance = int.MaxValue;

            for (int colorIndex = 0;
                 colorIndex < _trackedPaintColors.Count;
                 colorIndex++)
            {
                int distance =
                    GetColorDistanceSquared(
                        pixelColor,
                        _trackedPaintColors[colorIndex]
                    );

                if (distance >= closestDistance)
                {
                    continue;
                }

                closestDistance = distance;
                closestIndex = colorIndex;
            }

            return closestIndex;
        }

        /// <summary>
        /// Вычисляет квадрат расстояния между двумя цветами без создания временных объектов.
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

        /// <summary>
        /// Очищает предыдущее распределение и буферы анализа перед новым чтением маски.
        /// </summary>
        private void ClearColorCoverage()
        {
            _colorCoverage.Clear();
            _trackedPaintColors.Clear();
            _trackedColorPixelCounts.Clear();
        }

        /// <summary>
        /// Освобождает одну RenderTexture, если она была создана.
        /// </summary>
        private void ReleasePaintTexture(
            RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            texture.Release();
            Destroy(texture);
        }
    }
}
