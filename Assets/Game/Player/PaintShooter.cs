using System;

using UnityEngine;
using UnityEngine.InputSystem;

using Game.Audio;
using Game.Items;
using Game.Player;

namespace Game.Paint
{
    /// <summary>
    /// Управляет логическим прицеливанием, отменой и выстрелом выбранной ягодой.
    /// </summary>
    public sealed class PaintShooter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PaintProjectile projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;
        [SerializeField] private PlayerEquipment equipment;
        [SerializeField] private BerryInventory berryInventory;

        [Header("Audio")]
        [Tooltip("Необязательный звук, который проигрывается при попытке выстрелить без ягод.")]
        [SerializeField] private AudioCue emptyShotCue;
        [Tooltip("Общий сервис воспроизведения звуков. Если не задан, ищется один раз при пустом выстреле.")]
        [SerializeField] private AudioService audioService;

        [Header("Berry Colors")]
        [SerializeField] private Color paintColor = new Color(0.9843137f, 0.454902f, 0.43137255f, 1f);
        [SerializeField] private Color blueBerryColor = new Color(0.44313726f, 0.5921569f, 0.9764706f, 1f);
        [SerializeField] private Color yellowBerryColor = new Color(0.99215686f, 0.8235294f, 0.3137255f, 1f);
        [SerializeField] private Color greenBerryColor = new Color(0.69803923f, 0.88235295f, 0.4f, 1f);
        [SerializeField] private Color cyanBerryColor = new Color(0.627451f, 0.84313726f, 0.98039216f, 1f);
        [SerializeField] private Color pinkBerryColor = new Color(0.9882353f, 0.64705884f, 0.78039217f, 1f);
        [SerializeField] private Color purpleBerryColor = new Color(0.7921569f, 0.5764706f, 0.92156863f, 1f);

        [Header("Aim")]
        [SerializeField, Min(0.1f)] private float pullChargeSpeed = 2.5f;
        [SerializeField, Min(0f)] private float minShotSpeed = 12f;
        [SerializeField, Min(0f)] private float maxShotSpeed = 25f;

        private PlayerInputActions _inputActions;
        private bool _isAiming;

        public event Action UnarmedPrimaryAction;

        public bool IsAiming => _isAiming;

        public float PullStrength { get; private set; }

        public Vector3 AimDirection { get; private set; }

        /// <summary>
        /// Находит экипировку и инвентарь игрока.
        /// </summary>
        private void Awake()
        {
            if (equipment == null)
            {
                equipment =
                    GetComponent<PlayerEquipment>();
            }

            if (berryInventory == null)
            {
                berryInventory =
                    GetComponent<BerryInventory>();
            }
        }

        /// <summary>
        /// Подписывается на начало и завершение ЛКМ, отмену ПКМ и смену экипировки.
        /// </summary>
        private void OnEnable()
        {
            _inputActions ??= new PlayerInputActions();
            _inputActions.Player.Shoot.started +=
                OnShootStarted;

            _inputActions.Player.Shoot.performed +=
                OnShootPerformed;

            _inputActions.Player.Shoot.canceled +=
                OnShootCanceled;

            _inputActions.Player.CancelAim.performed +=
                OnCancelAim;

            _inputActions.Player.Shoot.Enable();
            _inputActions.Player.CancelAim.Enable();

            if (equipment != null)
            {
                equipment.ToolChanged += OnToolChanged;
            }
        }

        /// <summary>
        /// Плавно увеличивает силу натяжения, пока игрок удерживает ЛКМ и прицеливается.
        /// </summary>
        private void Update()
        {
            if (!_isAiming)
            {
                return;
            }

            PullStrength =
                Mathf.MoveTowards(
                    PullStrength,
                    1f,
                    pullChargeSpeed * Time.deltaTime
                );

            if (playerCamera != null)
            {
                AimDirection =
                    playerCamera.transform.forward.normalized;
            }
        }

        /// <summary>
        /// Отписывается от ввода и событий экипировки при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            if (_inputActions != null)
            {
                _inputActions.Player.Shoot.started -=
                    OnShootStarted;

                _inputActions.Player.Shoot.performed -=
                    OnShootPerformed;

                _inputActions.Player.Shoot.canceled -=
                    OnShootCanceled;

                _inputActions.Player.CancelAim.performed -=
                    OnCancelAim;

                _inputActions.Player.Disable();
            }

            if (equipment != null)
            {
                equipment.ToolChanged -= OnToolChanged;
            }

            CancelAim();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                CancelAim();
            }
        }

        private void CancelAim()
        {
            _isAiming = false;
            PullStrength = 0f;
        }

        /// <summary>
        /// Освобождает созданный экземпляр Input System после уничтожения компонента.
        /// </summary>
        private void OnDestroy()
        {
            if (_inputActions == null)
            {
                return;
            }

            _inputActions.Dispose();
            _inputActions = null;
        }

        /// <summary>
        /// Начинает прицеливание, если рогатка экипирована и выбранная ягода доступна.
        /// </summary>
        private void OnShootStarted(
            InputAction.CallbackContext context)
        {
            if (!PlayerController.CanUseMouse ||
                equipment == null ||
                !equipment.IsSlingshotEquipped)
            {
                return;
            }

            if (berryInventory == null)
            {
                return;
            }

            if (!berryInventory.HasBerry(
                    berryInventory.SelectedBerryType))
            {
                berryInventory.TrySelectFirstAvailableBerry();
            }

            _isAiming = true;
            PullStrength = 0f;

            if (playerCamera != null)
            {
                AimDirection =
                    playerCamera.transform.forward.normalized;
            }
        }

        /// <summary>
        /// Выполняет действие без оружия при отпускании ЛКМ, сохраняя поглаживание овцы.
        /// </summary>
        private void OnShootPerformed(
            InputAction.CallbackContext context)
        {
            if (!PlayerController.CanUseMouse)
            {
                return;
            }

            if (equipment == null ||
                !equipment.IsSlingshotEquipped)
            {
                UnarmedPrimaryAction?.Invoke();
            }
        }

        /// <summary>
        /// Завершает прицеливание и пытается создать снаряд при отпускании ЛКМ.
        /// </summary>
        private void OnShootCanceled(
            InputAction.CallbackContext context)
        {
            if (!_isAiming)
            {
                return;
            }

            float shotPullStrength =
                PullStrength;

            CancelAim();
            if (PlayerController.CanUseMouse)
            {
                TryShootSelectedBerry(shotPullStrength);
            }
        }

        /// <summary>
        /// Отменяет текущее прицеливание по нажатию ПКМ без расхода ягоды.
        /// </summary>
        private void OnCancelAim(
            InputAction.CallbackContext context)
        {
            CancelAim();
        }

        /// <summary>
        /// Прерывает прицеливание, если игрок убрал рогатку из рук.
        /// </summary>
        private void OnToolChanged(
            EquippedTool tool)
        {
            if (tool != EquippedTool.Slingshot)
            {
                CancelAim();
            }
        }

        /// <summary>
        /// Проверяет боезапас, расходует одну ягоду и создаёт снаряд со скоростью от степени натяжения.
        /// </summary>
        private bool TryShootSelectedBerry(
            float pullStrength)
        {
            if (playerCamera == null ||
                projectilePrefab == null ||
                projectileSpawnPoint == null ||
                berryInventory == null)
            {
                return false;
            }

            BerryType berryType =
                berryInventory.SelectedBerryType;

            if (!berryInventory.TryConsumeBerry(berryType))
            {
                PlayEmptyShotAudio();
                return false;
            }

            float shotSpeed =
                GetShotSpeed(pullStrength);

            PaintProjectile projectile =
                Instantiate(
                    projectilePrefab,
                    projectileSpawnPoint.position,
                    Quaternion.identity
                );

            projectile.Launch(
                playerCamera.transform.forward,
                GetBerryColor(berryType),
                transform.position,
                shotSpeed,
                pullStrength
            );

            return true;
        }

        /// <summary>
        /// Проигрывает необязательный звук пустого выстрела, не создавая снаряд.
        /// </summary>
        private void PlayEmptyShotAudio()
        {
            if (emptyShotCue == null)
            {
                return;
            }

            ResolveAudioService();

            if (audioService == null)
            {
                return;
            }

            audioService.TryPlay(
                emptyShotCue,
                transform.position,
                transform);
        }

        /// <summary>
        /// Находит AudioService в родителях или сцене, если он не назначен вручную.
        /// </summary>
        private void ResolveAudioService()
        {
            if (audioService != null)
            {
                return;
            }

            audioService =
                GetComponentInParent<AudioService>();

            if (audioService == null)
            {
                audioService =
                    FindFirstObjectByType<AudioService>();
            }
        }

        /// <summary>
        /// Преобразует нормализованную силу натяжения в скорость полёта снаряда.
        /// </summary>
        private float GetShotSpeed(
            float pullStrength)
        {
            float safeMaxSpeed =
                Mathf.Max(
                    minShotSpeed,
                    maxShotSpeed
                );

            return Mathf.Lerp(
                minShotSpeed,
                safeMaxSpeed,
                Mathf.Clamp01(pullStrength)
            );
        }

        /// <summary>
        /// Возвращает временный цвет снаряда для выбранного типа ягоды.
        /// </summary>
        private Color GetBerryColor(
            BerryType berryType)
        {
            return berryType switch
            {
                BerryType.Blue => blueBerryColor,
                BerryType.Yellow => yellowBerryColor,
                BerryType.Green => greenBerryColor,
                BerryType.Cyan => cyanBerryColor,
                BerryType.Pink => pinkBerryColor,
                BerryType.Purple => purpleBerryColor,
                _ => paintColor
            };
        }
    }
}
