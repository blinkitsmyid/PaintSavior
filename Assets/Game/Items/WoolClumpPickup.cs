using System.Collections;

using UnityEngine;

using Game.Audio;
using Game.Sheep.AI;

namespace Game.Items
{
    /// <summary>
    /// Хранит данные выпавшего клочка шерсти и подготавливает его визуал и Trigger-зону к подбору.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SphereCollider))]
    public sealed class WoolClumpPickup : MonoBehaviour
    {
        private static readonly int BaseColorId =
            Shader.PropertyToID("_BaseColor");

        private static readonly int ColorId =
            Shader.PropertyToID("_Color");

        [Header("Wool Data")]
        [SerializeField] private WoolGrowthStage sourceStage =
            WoolGrowthStage.Full;

        [SerializeField] private Color woolColor = Color.white;

        [SerializeField] private ItemDefinition woolItemDefinition;

        [Header("Visual")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private WoolClumpVisualPalette visualPalette;

        [Header("Pickup")]
        [Tooltip("Скорость притягивания клочка к игроку после входа в Trigger.")]
        [SerializeField, Min(0.01f)] private float attractionSpeed = 8f;

        [Tooltip("Расстояние до точки игрока, при котором клочок считается собранным.")]
        [SerializeField, Min(0.01f)] private float collectionDistance = 0.1f;

        [SerializeField] private AudioCue pickupCue;
        [SerializeField] private AudioService audioService;

        [Tooltip("Выводит в Console количество шерсти после успешного подбора.")]
        [SerializeField] private bool logSuccessfulPickup;

        private SphereCollider _pickupCollider;
        private MeshFilter _visualMeshFilter;
        private Renderer[] _visualRenderers;
        private MaterialPropertyBlock _propertyBlock;
        private bool _isCollecting;

        /// <summary>
        /// Возвращает стадию шерсти, из которой был создан клочок.
        /// </summary>
        public WoolGrowthStage SourceStage => sourceStage;

        /// <summary>
        /// Возвращает цвет шерсти, который должен отображаться на клочке.
        /// </summary>
        public Color WoolColor => woolColor;

        /// <summary>
        /// Находит визуальные компоненты и подготавливает Trigger-коллайдер клочка.
        /// </summary>
        private void Awake()
        {
            if (audioService == null)
            {
                audioService = FindFirstObjectByType<AudioService>();
            }

            _pickupCollider =
                GetComponent<SphereCollider>();

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            _visualRenderers =
                visualRoot.GetComponentsInChildren<Renderer>(true);

            _visualMeshFilter =
                visualRoot.GetComponentInChildren<MeshFilter>(true);

            _propertyBlock =
                new MaterialPropertyBlock();

            ConfigurePickupCollider();
            ApplyVisual();
        }

        /// <summary>
        /// Поддерживает Trigger-настройку и ссылку на визуальный корень при изменении префаба в Inspector.
        /// </summary>
        private void OnValidate()
        {
            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            if (_pickupCollider == null)
            {
                _pickupCollider =
                    GetComponent<SphereCollider>();
            }

            ConfigurePickupCollider();

            attractionSpeed =
                Mathf.Max(0.01f, attractionSpeed);
            collectionDistance =
                Mathf.Max(0.01f, collectionDistance);
        }

        /// <summary>
        /// Инициализирует стадию и цвет клочка перед его использованием спавнером.
        /// </summary>
        public void Initialize(
            WoolGrowthStage stage,
            Color color)
        {
            sourceStage = stage;
            woolColor = color;
            ApplyVisual();
        }

        /// <summary>
        /// Начинает притягивание клочка к игроку, если в его иерархии найден ItemInventory и задан вид шерсти.
        /// </summary>
        private void OnTriggerEnter(
            Collider other)
        {
            if (_isCollecting || other == null)
            {
                return;
            }

            ItemInventory inventory =
                other.GetComponentInParent<ItemInventory>();

            if (inventory == null || woolItemDefinition == null)
            {
                return;
            }

            _isCollecting = true;

            if (_pickupCollider != null)
            {
                _pickupCollider.enabled = false;
            }

            StartCoroutine(
                CollectToInventory(
                    inventory
                )
            );
        }

        /// <summary>
        /// Перемещает клочок к игроку, добавляет цветовой вариант шерсти и удаляет объект после успешного сбора.
        /// </summary>
        private IEnumerator CollectToInventory(
            ItemInventory inventory)
        {
            if (inventory == null)
            {
                ResetCollectionState();
                yield break;
            }

            Transform target =
                inventory.transform;

            while (target != null)
            {
                Vector3 targetPosition =
                    target.position;

                transform.position =
                    Vector3.MoveTowards(
                        transform.position,
                        targetPosition,
                        attractionSpeed * Time.deltaTime
                    );

                float distance =
                    Vector3.Distance(
                        transform.position,
                        targetPosition
                    );

                if (distance <= collectionDistance)
                {
                    bool added =
                        inventory.TryAddItem(
                            woolItemDefinition,
                            1,
                            out int addedAmount,
                            (Color32)woolColor,
                            notifyAsPickup: true
                        ) &&
                        addedAmount == 1;

                    if (added)
                    {
                        audioService?.TryPlay(pickupCue, transform.position);

                        if (logSuccessfulPickup)
                        {
                            Debug.Log(
                                $"[WoolClumpPickup] Собрана шерсть цвета {(Color32)woolColor}; всего: " +
                                inventory.GetAmount(
                                    woolItemDefinition,
                                    (Color32)woolColor
                                ),
                                this
                            );
                        }

                        Destroy(gameObject);
                        yield break;
                    }

                    ResetCollectionState();
                    yield break;
                }

                yield return null;
            }

            ResetCollectionState();
        }

        /// <summary>
        /// Возвращает клочок в состояние доступного подбора, если цель исчезла или сбор не завершился.
        /// </summary>
        private void ResetCollectionState()
        {
            _isCollecting = false;

            if (_pickupCollider != null)
            {
                _pickupCollider.enabled = true;
            }
        }

        /// <summary>
        /// Включает режим Trigger у зоны подбора, не меняя заданный дизайнером радиус.
        /// </summary>
        private void ConfigurePickupCollider()
        {
            if (_pickupCollider == null)
            {
                return;
            }

            _pickupCollider.isTrigger = true;
        }

        /// <summary>
        /// Назначает Mesh и Material выбранного варианта или использует цветовой fallback.
        /// </summary>
        private void ApplyVisual()
        {
            if (_visualRenderers == null)
            {
                return;
            }

            Mesh mesh = null;
            Material material = null;

            bool hasVisualVariant =
                visualPalette != null &&
                visualPalette.TryGetVisualVariant(
                    woolColor,
                    out mesh,
                    out material
                );

            if (hasVisualVariant &&
                _visualMeshFilter != null)
            {
                _visualMeshFilter.sharedMesh = mesh;
            }

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                Renderer visualRenderer =
                    _visualRenderers[i];

                if (visualRenderer == null)
                {
                    continue;
                }

                visualRenderer.GetPropertyBlock(_propertyBlock);

                if (hasVisualVariant)
                {
                    visualRenderer.sharedMaterial = material;
                }

                _propertyBlock.SetColor(
                    BaseColorId,
                    hasVisualVariant
                        ? Color.white
                        : woolColor
                );

                _propertyBlock.SetColor(
                    ColorId,
                    hasVisualVariant
                        ? Color.white
                        : woolColor
                );

                visualRenderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
