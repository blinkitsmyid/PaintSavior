using System;

using UnityEngine;
using UnityEngine.AI;

using Game.Audio;
using Game.Animals.Core;
using Game.Items;
using Game.Paint;
using Game.Player;

namespace Game.Sheep.AI
{
    [DisallowMultipleComponent]
    public sealed class SheepBrain : MonoBehaviour, IAnimalInteractable
    {
        [Header("References")]
        [SerializeField] private AnimalDefinition definition;
        [SerializeField] private AnimalLocomotion locomotion;
        [SerializeField] private AnimalPerception perception;
        [SerializeField] private SheepWanderArea wanderArea;
        [SerializeField] private SheepNeedsEnvironment needsEnvironment;
        [SerializeField] private SheepWaterEnvironment waterEnvironment;
        [SerializeField] private SheepWoolGrowth woolGrowth;
        [SerializeField] private SheepPaintController paintController;
        [SerializeField] private SheepPaintCoverage paintCoverage;
        [SerializeField] private SheepWoolDropSpawner woolDropSpawner;
        [SerializeField] private AnimalAudioPresenter audioPresenter;
        [SerializeField] private Transform playerTarget;

        [Header("Idle")]
        [Tooltip("Максимальное время до первого выбора занятия в секундах. Каждая овца получает свою задержку от нуля до этого значения.")]
        [SerializeField, Min(0f)] private float initialIdleMaxDelay = 4f;
        [SerializeField, Min(0f)] private float minimumIdleDuration = 4.125f;
        [SerializeField, Min(0f)] private float maximumIdleDuration = 4.125f;

        [Header("Wandering")]
        [SerializeField, Min(0f)] private float minimumWanderDuration = 2f;
        [SerializeField, Min(0f)] private float maximumWanderDuration = 5f;
        [SerializeField, Min(0f)] private float minimumWanderDistance = 1f;
        [SerializeField, Min(1)] private int maximumWanderPointAttempts = 8;

        [Header("Needs")]
        [SerializeField, Range(0f, 1f)] private float needChoiceChance = 0.65f;
        [SerializeField, Min(0f)] private float eatingDuration = 3f;
        [SerializeField, Min(0f)] private float drinkingDuration = 3f;
        [SerializeField, Min(0f)] private float restingDuration = 4f;

        [Header("Player Reaction")]
        [SerializeField, Min(0.1f)] private float friendlyDistance = 3f;
        [SerializeField, Min(0.1f)] private float petDistance = 2.5f;
        [SerializeField, Range(0f, 180f)] private float feedingFrontHalfAngle = 45f;
        [SerializeField, Min(0f)] private float calmAfterFeedingDuration = 10f;
        [SerializeField, Min(0.1f)] private float scaredDuration = 5f;
        [SerializeField, Min(0.1f)] private float minimumFleeDistance = 3f;
        [SerializeField, Min(1f)] private float scaredRunSpeedMultiplier = 1.75f;

        [Header("Paint Hit Hop")]
        [SerializeField] private Transform hitHopVisualRoot;
        [SerializeField, Min(0f)] private float hitHopDistance = 0.4f;
        [SerializeField, Min(0f)] private float hitHopHeight = 0.2f;
        [SerializeField, Min(0.01f)] private float hitHopDuration = 0.25f;

        [Header("Player Blocks Path")]
        [SerializeField, Min(0f)] private float playerBlockWaitDuration = 3f;
        [SerializeField, Min(0.1f)] private float playerBlockDetectDistance = 2.5f;
        [SerializeField, Min(0.1f)] private float playerBlockCorridorHalfWidth = 1f;
        [SerializeField, Min(0f)] private float playerBlockConfirmDuration = 0.25f;
        [SerializeField, Min(0.2f)] private float playerBlockDetourDistance = 1.5f;
        [SerializeField, Min(0.1f)] private float playerBlockNavMeshSampleRadius = 1f;
        [SerializeField, Min(0.1f)] private float playerBlockDetourTimeout = 4f;

        [Header("Contamination")]
        [SerializeField, Min(1)] private int hitsBeforeWash = 3;
        [SerializeField, Min(0f)] private float washBlobDuration = 1f;

        [Header("Shearing")]
        [SerializeField, Min(0f)] private float shearingDuration = 2f;
        [SerializeField, Min(1f)] private float readyToShearAudioInterval = 30f;

        [Header("Debug")]
        [SerializeField] private bool logStateTransitions = true;
        [SerializeField] private bool logPlayerReactions = true;

        [Header("Testing")]
        [SerializeField] private bool allowShearingAfterAnyPaintHitForTesting;

        private SheepStateMachine _stateMachine;
        private SheepIdleState _idleState;
        private bool _isInitialIdle;
        private SheepWanderingState _wanderingState;
        private SheepNeedState _eatingState;
        private SheepNeedState _drinkingState;
        private SheepNeedState _restingState;
        private SheepScaredState _scaredState;
        private SheepSeekingWaterState _seekingWaterState;
        private SheepWashingState _washingState;
        private SheepShearingAction _shearingAction;
        private SheepScaredBehaviorSource _scaredBehaviorSource;
        private SheepSeekingWaterBehaviorSource _seekingWaterBehaviorSource;
        private SheepWanderingBehaviorSource _wanderingBehaviorSource;
        private SheepNeedBehaviorSource _needBehaviorSource;
        private SheepIdleBehaviorSource _idleBehaviorSource;
        private SheepPetBehaviorSource _petBehaviorSource;
        private SheepFriendlyReaction _friendlyReaction;
        private SheepContaminationState _contaminationState;
        private SheepPathBlockReaction _pathBlockReaction;
        private SheepHitHopReaction _hitHopReaction;
        private AnimalBehaviorCoordinator _behaviorCoordinator;
        private Vector3 _lastThreatPosition;
        private bool _requiresFeedingAfterScare;
        private float _calmAfterFeedingUntilTime;
        private float _readyToShearAudioTimer;

        public bool IsFriendly { get; private set; }
        public bool IsScared => CurrentStateId == SheepStateId.ScaredRun;

        /// <summary>
        /// Показывает, выполняется ли независимое действие стрижки поверх текущего состояния овцы.
        /// </summary>
        public bool IsShearing =>
            _shearingAction != null && _shearingAction.IsActive;

        /// <summary>
        /// Показывает, выполнены ли условия для начала стрижки овцы.
        /// </summary>
        public bool CanBeSheared =>
            !IsShearing &&
            woolGrowth != null &&
            woolGrowth.IsFullyGrown &&
            HasRequiredPaintForShearing();

        public SheepStateId CurrentStateId =>
            _stateMachine?.CurrentStateId ?? SheepStateId.None;

        public bool IsPerformingNeedAction => CurrentStateId switch
        {
            SheepStateId.Eating => _eatingState?.IsPerformingAction == true,
            SheepStateId.Drinking => _drinkingState?.IsPerformingAction == true,
            SheepStateId.Resting => _restingState?.IsPerformingAction == true,
            _ => false
        };

        /// <summary>
        /// Проверяет, достигнут ли порог покрытия, необходимый для стрижки.
        /// </summary>
        private bool HasRequiredPaintForShearing()
        {
            if (paintController == null ||
                paintController.BlobsInOrder.Count == 0)
            {
                return false;
            }

            if (paintCoverage != null &&
                paintCoverage.IsThresholdReached)
            {
                return true;
            }

            return allowShearingAfterAnyPaintHitForTesting;
        }

        public event Action<SheepStateId, SheepStateId> StateChanged;
        public event Action<bool> FriendlyChanged;
        public event Action FeedSucceeded;
        public event Action WashingCompleted;
        public event Action ShearingCompleted;

        /// <summary>
        /// Находит зависимости овцы и создаёт экземпляры её состояний.
        /// </summary>
        private void Awake()
        {
            if (locomotion == null)
            {
                locomotion = GetComponent<AnimalLocomotion>();
            }

            if (perception == null)
            {
                perception = GetComponent<AnimalPerception>();
            }

            if (playerTarget == null)
            {
                PlayerSheepInteractor playerInteractor =
                    FindFirstObjectByType<PlayerSheepInteractor>(FindObjectsInactive.Include);

                if (playerInteractor != null)
                {
                    playerTarget = playerInteractor.transform;
                }
                else if (logPlayerReactions)
                {
                    Debug.LogWarning(
                        $"{name}: player path reaction has no PlayerSheepInteractor target.",
                        this
                    );
                }
            }

            if (perception != null && playerTarget != null)
            {
                perception.SetTarget(playerTarget);
            }

            _pathBlockReaction = new SheepPathBlockReaction(
                transform,
                locomotion,
                playerBlockWaitDuration,
                playerBlockDetectDistance,
                playerBlockCorridorHalfWidth,
                playerBlockConfirmDuration,
                playerBlockDetourDistance,
                playerBlockNavMeshSampleRadius,
                playerBlockDetourTimeout,
                logPlayerReactions
            );

            if (woolGrowth == null)
            {
                woolGrowth = GetComponent<SheepWoolGrowth>();
            }

            if (waterEnvironment == null)
            {
                waterEnvironment = GetComponent<SheepWaterEnvironment>();
            }

            if (paintController == null)
            {
                paintController = GetComponent<SheepPaintController>();
            }

            if (paintCoverage == null)
            {
                paintCoverage = GetComponent<SheepPaintCoverage>();
            }

            if (woolDropSpawner == null)
            {
                woolDropSpawner = GetComponent<SheepWoolDropSpawner>();
            }

            if (hitHopVisualRoot == null)
            {
                hitHopVisualRoot = transform.Find("GroundAlignment/SheepVisual") ??
                    transform.Find("SheepVisual");
            }

            _hitHopReaction = new SheepHitHopReaction(
                GetComponent<NavMeshAgent>(),
                hitHopVisualRoot,
                hitHopDistance,
                hitHopHeight,
                hitHopDuration
            );

            if (audioPresenter == null)
            {
                audioPresenter = GetComponent<AnimalAudioPresenter>();
            }

            _stateMachine = new SheepStateMachine();
            _stateMachine.StateChanged += OnStateChanged;

            _idleState = new SheepIdleState(
                GetIdleDuration,
                TryStartCalmBehaviour
            );
            _wanderingState = new SheepWanderingState(
                locomotion,
                wanderArea,
                GetRandomWanderDuration,
                GetMinimumWanderDistance(),
                GetMaximumWanderPointAttempts(),
                ReturnToIdle
            );
            _eatingState = CreateNeedState(
                SheepStateId.Eating,
                SheepNeedType.Eating,
                GetEatingDuration
            );
            _drinkingState = CreateNeedState(
                SheepStateId.Drinking,
                SheepNeedType.Drinking,
                GetDrinkingDuration
            );
            _restingState = CreateNeedState(
                SheepStateId.Resting,
                SheepNeedType.Resting,
                GetRestingDuration
            );
            _scaredState = new SheepScaredState(
                locomotion,
                wanderArea,
                GetScaredDuration,
                GetMinimumFleeDistance(),
                scaredRunSpeedMultiplier,
                GetMaximumWanderPointAttempts(),
                ReturnToIdle
            );
            _seekingWaterState = new SheepSeekingWaterState(
                locomotion,
                waterEnvironment,
                OnWaterReached,
                ReturnToIdle
            );
            _washingState = new SheepWashingState(
                locomotion,
                paintController,
                GetWashBlobDuration,
                FinishWashing
            );
            _shearingAction = new SheepShearingAction(
                GetShearingDuration,
                FinishShearing
            );
            _contaminationState = new SheepContaminationState(
                GetHitsBeforeWash()
            );

            _scaredBehaviorSource = new SheepScaredBehaviorSource(
                GetScaredPriority()
            );
            _seekingWaterBehaviorSource = new SheepSeekingWaterBehaviorSource(
                _contaminationState,
                waterEnvironment,
                GetWashPriority()
            );
            _wanderingBehaviorSource = new SheepWanderingBehaviorSource(
                GetWanderingPriority()
            );
            _needBehaviorSource = new SheepNeedBehaviorSource(
                needsEnvironment,
                woolGrowth,
                GetNeedPriority()
            );
            _idleBehaviorSource = new SheepIdleBehaviorSource(
                GetIdlePriority()
            );
            _petBehaviorSource = new SheepPetBehaviorSource(
                GetInteractionPriority()
            );
            _friendlyReaction = new SheepFriendlyReaction(
                transform,
                perception,
                GetFriendlyDistance()
            );
            _behaviorCoordinator = new AnimalBehaviorCoordinator(
                new IAnimalBehaviorRequestSource[]
                {
                    _scaredBehaviorSource,
                    _seekingWaterBehaviorSource,
                    _needBehaviorSource,
                    _wanderingBehaviorSource,
                    _idleBehaviorSource,
                    _petBehaviorSource
                }
            );
        }

        /// <summary>
        /// Подписывается на попадания краской и запускает начальное состояние овцы.
        /// </summary>
        private void OnEnable()
        {
            if (paintController != null)
            {
                paintController.PaintHitReceived += OnPaintHitReceived;
                paintController.RefreshSurfaceCollider();
            }

            if (woolGrowth != null)
            {
                woolGrowth.StageChanged += OnWoolStageChanged;
            }

            _isInitialIdle = true;
            _stateMachine.Start(_idleState);
        }

        /// <summary>
        /// Обновляет FSM овцы и проверяет её спокойную реакцию на игрока.
        /// </summary>
        private void Update()
        {
            _shearingAction?.Tick(Time.deltaTime);

            if (_hitHopReaction != null &&
                _hitHopReaction.Tick(Time.deltaTime))
            {
                return;
            }

            TryProcessBehaviorRequests(out _);

            bool pauseStateMachine = _pathBlockReaction != null &&
                _pathBlockReaction.Tick(
                    Time.deltaTime,
                    playerTarget,
                    CurrentStateId,
                    !IsScared
                );

            if (!pauseStateMachine)
            {
                _stateMachine.Tick(Time.deltaTime);
            }

            UpdateFriendlyState();

            UpdateReadyToShearAudio(Time.deltaTime);
        }

        /// <summary>
        /// Повторяет короткое напоминание каждые 30 секунд, пока овцу можно стричь.
        /// </summary>
        private void UpdateReadyToShearAudio(float deltaTime)
        {
            if (!CanBeSheared)
            {
                _readyToShearAudioTimer = 0f;
                return;
            }

            _readyToShearAudioTimer += deltaTime;
            float interval = Mathf.Max(1f, readyToShearAudioInterval);
            if (_readyToShearAudioTimer < interval)
            {
                return;
            }

            _readyToShearAudioTimer %= interval;
            audioPresenter?.TryPlay(AnimalAudioAction.ReadyToShear);
        }

        /// <summary>
        /// Отписывается от событий и останавливает FSM при отключении объекта.
        /// </summary>
        private void OnDisable()
        {
            _hitHopReaction?.Cancel();
            _shearingAction?.Cancel();

            if (paintController != null)
            {
                paintController.PaintHitReceived -= OnPaintHitReceived;
            }

            if (woolGrowth != null)
            {
                woolGrowth.StageChanged -= OnWoolStageChanged;
            }

            _stateMachine.Stop();
        }

        /// <summary>
        /// Освобождает подписку на события FSM перед уничтожением объекта.
        /// </summary>
        private void OnDestroy()
        {
            _stateMachine.StateChanged -= OnStateChanged;
        }

        /// <summary>
        /// Возвращает овцу в состояние спокойного ожидания.
        /// </summary>
        public void ReturnToIdle()
        {
            _stateMachine.TransitionTo(_idleState);
        }

        /// <summary>
        /// Принимает универсальную команду взаимодействия и направляет её к логике овцы.
        /// </summary>
        public bool TryInteract(
            AnimalInteractionType interactionType,
            Transform actor)
        {
            if (interactionType == AnimalInteractionType.Pet)
            {
                return TryFeed(actor);
            }

            if (interactionType == AnimalInteractionType.Feed)
            {
                return TryFeed(actor);
            }

            if (interactionType == AnimalInteractionType.Shear)
            {
                return TryRequestShearing();
            }

            return false;
        }

        /// <summary>
        /// Проверяет допуск к стрижке и сообщает результат без запуска самой стрижки.
        /// </summary>
        private bool TryRequestShearing()
        {
            if (!CanBeSheared)
            {
                Debug.Log(
                    $"{name}: shearing denied.",
                    this
                );
                return false;
            }

            Debug.Log(
                $"{name}: shearing allowed.",
                this
            );

            return _shearingAction != null &&
                _shearingAction.TryStart();
        }

        /// <summary>
        /// Проверяет дистанцию и положение игрока в переднем секторе овцы перед кормлением.
        /// </summary>
        public bool CanBeFedBy(Transform player)
        {
            if (player == null)
            {
                return false;
            }

            Vector3 offset = player.position - transform.position;
            offset.y = 0f;

            float configuredPetDistance = GetPetDistance();
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared >
                    configuredPetDistance * configuredPetDistance ||
                distanceSquared <= 0.0001f)
            {
                return false;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            forward.Normalize();
            offset /= Mathf.Sqrt(distanceSquared);

            float minimumForwardDot = Mathf.Cos(
                feedingFrontHalfAngle * Mathf.Deg2Rad
            );

            return Vector3.Dot(forward, offset) >= minimumForwardDot;
        }

        /// <summary>
        /// Проверяет дистанцию и передний сектор, затем принимает кормление и запускает дружелюбную реакцию.
        /// </summary>
        private bool TryFeed(Transform player)
        {
            if (!CanBeFedBy(player))
            {
                return false;
            }

            playerTarget = player;

            if (perception != null)
            {
                perception.SetTarget(player);
            }

            _petBehaviorSource.Request(player);

            if (!TryProcessBehaviorRequests(
                    out AnimalBehaviorRequest request))
            {
                return false;
            }

            bool feedingSucceeded =
                request.BehaviorId == SheepPetBehaviorSource.BehaviorId;
            if (feedingSucceeded)
            {
                audioPresenter?.TryPlay(AnimalAudioAction.Eat);
            }

            return feedingSucceeded;
        }

        /// <summary>
        /// Пытается запустить случайное блуждание по доступной области.
        /// </summary>
        private bool TryStartWandering()
        {
            if (locomotion == null || wanderArea == null ||
                !locomotion.IsReady)
            {
                return false;
            }

            _wanderingBehaviorSource.Request();
            return TryProcessBehaviorRequests(out _);
        }

        /// <summary>
        /// Пытается запустить движение овцы к ближайшему доступному водоёму.
        /// </summary>
        private bool TryStartSeekingWater()
        {
            if (_contaminationState == null ||
                !_contaminationState.WantsToWash ||
                locomotion == null || !locomotion.IsReady ||
                waterEnvironment == null)
            {
                return false;
            }

            _seekingWaterBehaviorSource.Request();
            return TryProcessBehaviorRequests(out _);
        }

        /// <summary>
        /// Передаёт достигнутый водоём состоянию мытья и переводит овцу к воде.
        /// </summary>
        private void OnWaterReached(
            SheepWaterPoint waterPoint)
        {
            _washingState.SetWaterPoint(waterPoint);
            _stateMachine.TransitionTo(_washingState);
        }

        /// <summary>
        /// Возвращает овцу к обычным занятиям и засчитывает мытьё только после удаления всех пятен.
        /// </summary>
        private void FinishWashing(bool completed)
        {
            if (!completed)
            {
                ReturnToIdle();
                return;
            }

            _contaminationState.CancelWashIntent();
            ReturnToIdle();
            WashingCompleted?.Invoke();
        }

        /// <summary>
        /// Завершает независимое действие стрижки, сохраняя текущее состояние поведения овцы.
        /// </summary>
        private void FinishShearing()
        {
            woolDropSpawner?.SpawnCurrentWool();
            woolGrowth?.ResetToShaved();
            paintController?.ClearAllBlobs();
            ShearingCompleted?.Invoke();
        }

        /// <summary>
        /// Проверяет необходимость мытья, затем по вероятности выбирает потребность или прогулку.
        /// </summary>
        private bool TryStartCalmBehaviour()
        {
            if (TryStartSeekingWater())
            {
                return true;
            }

            bool shouldTryNeed = woolGrowth != null &&
                needsEnvironment != null &&
                UnityEngine.Random.value <= GetNeedChoiceChance();

            if (shouldTryNeed && TryStartAvailableNeed())
            {
                return true;
            }

            if (TryStartWandering())
            {
                return true;
            }

            if (!shouldTryNeed && TryStartAvailableNeed())
            {
                return true;
            }

            _idleBehaviorSource.Request();
            TryProcessBehaviorRequests(out _);
            return false;
        }

        /// <summary>
        /// Ищет ещё не выполненную потребность с доступной точкой назначения.
        /// </summary>
        private bool TryStartAvailableNeed()
        {
            if (locomotion == null || needsEnvironment == null ||
                woolGrowth == null || !locomotion.IsReady)
            {
                return false;
            }

            _needBehaviorSource.Request();
            return TryProcessBehaviorRequests(out _);
        }

        /// <summary>
        /// Создаёт состояние выполнения указанной потребности овцы.
        /// </summary>
        private SheepNeedState CreateNeedState(
            SheepStateId stateId,
            SheepNeedType needType,
            Func<float> actionDurationProvider)
        {
            return new SheepNeedState(
                stateId,
                needType,
                locomotion,
                needsEnvironment,
                woolGrowth,
                actionDurationProvider,
                ReturnToIdle
            );
        }

        /// <summary>
        /// Возвращает заранее созданное состояние для типа потребности.
        /// </summary>
        private SheepNeedState GetStateForNeed(SheepNeedType need)
        {
            return need switch
            {
                SheepNeedType.Eating => _eatingState,
                SheepNeedType.Drinking => _drinkingState,
                SheepNeedType.Resting => _restingState,
                _ => throw new ArgumentOutOfRangeException(nameof(need), need, null)
            };
        }

        /// <summary>
        /// Разносит первые решения овец по времени, затем использует длительность Idle-клипа.
        /// </summary>
        private float GetIdleDuration()
        {
            if (_isInitialIdle)
            {
                _isInitialIdle = false;
                return UnityEngine.Random.Range(0f, initialIdleMaxDelay);
            }

            AnimalAnimationPresenter presenter =
                GetComponent<AnimalAnimationPresenter>();
            Animator animator = presenter != null
                ? presenter.Animator
                : null;

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                AnimationClip[] clips =
                    animator.runtimeAnimatorController.animationClips;
                float longestIdleClip = 0f;

                for (int index = 0; index < clips.Length; index++)
                {
                    AnimationClip clip = clips[index];
                    if (clip != null &&
                        clip.name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        longestIdleClip = Mathf.Max(longestIdleClip, clip.length);
                    }
                }

                if (longestIdleClip > 0f)
                {
                    return longestIdleClip;
                }
            }

            return definition != null
                ? definition.MinimumIdleDuration
                : Mathf.Max(minimumIdleDuration, 100f / 24f);
        }

        /// <summary>
        /// Возвращает случайную длительность состояния Wandering.
        /// </summary>
        private float GetRandomWanderDuration()
        {
            return UnityEngine.Random.Range(
                GetMinimumWanderDuration(),
                GetMaximumWanderDuration()
            );
        }

        /// <summary>
        /// Возвращает минимальную длительность Idle из конфигурации или резервного поля.
        /// </summary>
        private float GetMinimumIdleDuration()
        {
            return definition != null
                ? definition.MinimumIdleDuration
                : minimumIdleDuration;
        }

        /// <summary>
        /// Возвращает максимальную длительность Idle из конфигурации или резервного поля.
        /// </summary>
        private float GetMaximumIdleDuration()
        {
            return definition != null
                ? definition.MaximumIdleDuration
                : maximumIdleDuration;
        }

        /// <summary>
        /// Возвращает минимальную длительность блуждания из конфигурации или резервного поля.
        /// </summary>
        private float GetMinimumWanderDuration()
        {
            return definition != null
                ? definition.MinimumWanderDuration
                : minimumWanderDuration;
        }

        /// <summary>
        /// Возвращает максимальную длительность блуждания из конфигурации или резервного поля.
        /// </summary>
        private float GetMaximumWanderDuration()
        {
            return definition != null
                ? definition.MaximumWanderDuration
                : maximumWanderDuration;
        }

        /// <summary>
        /// Возвращает минимальную дистанцию блуждания из конфигурации или резервного поля.
        /// </summary>
        private float GetMinimumWanderDistance()
        {
            return definition != null
                ? definition.MinimumWanderDistance
                : minimumWanderDistance;
        }

        /// <summary>
        /// Возвращает лимит попыток поиска точки из конфигурации или резервного поля.
        /// </summary>
        private int GetMaximumWanderPointAttempts()
        {
            return definition != null
                ? definition.MaximumWanderPointAttempts
                : maximumWanderPointAttempts;
        }

        /// <summary>
        /// Возвращает настроенную длительность поедания травы.
        /// </summary>
        private float GetEatingDuration()
        {
            return definition != null
                ? definition.EatingDuration
                : eatingDuration;
        }

        /// <summary>
        /// Возвращает настроенную длительность питья воды.
        /// </summary>
        private float GetDrinkingDuration()
        {
            return definition != null
                ? definition.DrinkingDuration
                : drinkingDuration;
        }

        /// <summary>
        /// Возвращает настроенную длительность отдыха у цветов.
        /// </summary>
        private float GetRestingDuration()
        {
            return definition != null
                ? definition.RestingDuration
                : restingDuration;
        }

        /// <summary>
        /// Возвращает вероятность выбора потребности из конфигурации или резервного поля.
        /// </summary>
        private float GetNeedChoiceChance()
        {
            return definition != null
                ? definition.NeedChoiceChance
                : needChoiceChance;
        }

        /// <summary>
        /// Возвращает настроенную длительность испуга.
        /// </summary>
        private float GetScaredDuration()
        {
            return definition != null
                ? definition.ScaredDuration
                : scaredDuration;
        }

        /// <summary>
        /// Возвращает приоритет испуганного поведения из конфигурации или резервное значение.
        /// </summary>
        private int GetScaredPriority()
        {
            return definition != null
                ? definition.ScaredPriority
                : 80;
        }

        /// <summary>
        /// Возвращает приоритет блуждания из конфигурации или резервное значение.
        /// </summary>
        private int GetWanderingPriority()
        {
            return definition != null
                ? definition.WanderingPriority
                : 20;
        }

        /// <summary>
        /// Возвращает приоритет потребностей из конфигурации или резервное значение.
        /// </summary>
        private int GetNeedPriority()
        {
            return definition != null
                ? definition.NeedPriority
                : 40;
        }

        /// <summary>
        /// Возвращает приоритет мытья из конфигурации или резервное значение.
        /// </summary>
        private int GetWashPriority()
        {
            return definition != null
                ? definition.WashPriority
                : 90;
        }

        /// <summary>
        /// Возвращает приоритет спокойного ожидания из конфигурации или резервное значение.
        /// </summary>
        private int GetIdlePriority()
        {
            return definition != null
                ? definition.IdlePriority
                : 10;
        }

        /// <summary>
        /// Возвращает дистанцию дружелюбной реакции из конфигурации или резервного поля.
        /// </summary>
        private float GetFriendlyDistance()
        {
            return definition != null
                ? definition.FriendlyDistance
                : friendlyDistance;
        }

        /// <summary>
        /// Возвращает дистанцию поглаживания из конфигурации или резервного поля.
        /// </summary>
        private float GetPetDistance()
        {
            return definition != null
                ? definition.PetDistance
                : petDistance;
        }

        /// <summary>
        /// Возвращает минимальную дистанцию бегства из конфигурации или резервного поля.
        /// </summary>
        private float GetMinimumFleeDistance()
        {
            return definition != null
                ? definition.MinimumFleeDistance
                : minimumFleeDistance;
        }

        /// <summary>
        /// Возвращает порог попаданий до мытья из конфигурации или резервного поля.
        /// </summary>
        private int GetHitsBeforeWash()
        {
            return definition != null
                ? definition.HitsBeforeWash
                : hitsBeforeWash;
        }

        /// <summary>
        /// Возвращает длительность удаления пятна из конфигурации или резервного поля.
        /// </summary>
        private float GetWashBlobDuration()
        {
            return definition != null
                ? definition.WashBlobDuration
                : washBlobDuration;
        }

        /// <summary>
        /// Возвращает длительность стрижки из конфигурации или резервного поля.
        /// </summary>
        private float GetShearingDuration()
        {
            return definition != null
                ? definition.ShearingDuration
                : shearingDuration;
        }

        /// <summary>
        /// Возвращает приоритет интерактивной команды из конфигурации или резервное значение.
        /// </summary>
        private int GetInteractionPriority()
        {
            return definition != null
                ? definition.InteractionPriority
                : 70;
        }

        /// <summary>
        /// Учитывает попадание краской и запускает испуг только после окончания спокойствия от кормления.
        /// </summary>
        private void OnPaintHitReceived(PaintHit hit, Color color)
        {
            _contaminationState.RegisterHit();
            if (Time.time < _calmAfterFeedingUntilTime)
            {
                return;
            }

            _requiresFeedingAfterScare = true;
            _lastThreatPosition = hit.SourcePosition;
            SetFriendly(false, "paint hit");
            if (!IsScared &&
                _hitHopReaction != null &&
                !_hitHopReaction.IsActive)
            {
                _hitHopReaction.Start(hit.SourcePosition, hit.WorldPosition);
            }
            _scaredBehaviorSource.Request();
        }

        /// <summary>
        /// Обновляет меш поверхности покраски после смены визуальной стадии шерсти.
        /// </summary>
        private void OnWoolStageChanged(
            WoolGrowthStage previousStage,
            WoolGrowthStage nextStage)
        {
            paintController?.RefreshSurfaceCollider();
        }

        /// <summary>
        /// Передаёт победившие заявки поведения в соответствующие состояния овцы.
        /// </summary>
        private bool TryProcessBehaviorRequests(
            out AnimalBehaviorRequest processedRequest)
        {
            processedRequest = default;

            if (_behaviorCoordinator == null ||
                !_behaviorCoordinator.TryEvaluate(
                    Time.time,
                    out AnimalBehaviorRequest request))
            {
                return false;
            }

            processedRequest = request;

            if (request.BehaviorId == SheepScaredBehaviorSource.BehaviorId)
            {
                _scaredBehaviorSource.Consume();
                _scaredState.ReactToThreat(_lastThreatPosition);
                _stateMachine.TransitionTo(_scaredState);
                return true;
            }

            if (request.BehaviorId == SheepWanderingBehaviorSource.BehaviorId)
            {
                return _stateMachine.TransitionTo(_wanderingState);
            }

            if (request.BehaviorId == SheepSeekingWaterBehaviorSource.BehaviorId)
            {
                return _seekingWaterState.TryReserveDestination() &&
                    _stateMachine.TransitionTo(_seekingWaterState);
            }

            if (request.BehaviorId == SheepNeedBehaviorSource.EatingBehaviorId)
            {
                return _stateMachine.TransitionTo(_eatingState);
            }

            if (request.BehaviorId == SheepNeedBehaviorSource.DrinkingBehaviorId)
            {
                return _stateMachine.TransitionTo(_drinkingState);
            }

            if (request.BehaviorId == SheepNeedBehaviorSource.RestingBehaviorId)
            {
                return _stateMachine.TransitionTo(_restingState);
            }

            if (request.BehaviorId == SheepIdleBehaviorSource.BehaviorId)
            {
                if (CurrentStateId == SheepStateId.Idle)
                {
                    return false;
                }

                return _stateMachine.TransitionTo(_idleState);
            }

            if (request.BehaviorId == SheepPetBehaviorSource.BehaviorId)
            {
                if (request.Target != null)
                {
                    playerTarget = request.Target;

                    if (perception != null)
                    {
                        perception.SetTarget(request.Target);
                    }
                }

                _contaminationState.CancelWashIntent();
                _requiresFeedingAfterScare = false;
                _calmAfterFeedingUntilTime = Time.time +
                    calmAfterFeedingDuration;
                SetFriendly(true, "feeding");
                ReturnToIdle();

                if (logPlayerReactions)
                {
                    Debug.Log(
                        $"{name}: feeding succeeded; friendly = {IsFriendly}.",
                        this
                    );
                }

                FeedSucceeded?.Invoke();

                return true;
            }

            return false;
        }

        /// <summary>
        /// Проверяет приближение игрока и включает дружелюбную реакцию овцы.
        /// </summary>
        private void UpdateFriendlyState()
        {
            if (!_friendlyReaction.TryGetNearbyTarget(
                    playerTarget,
                    IsScared,
                    IsFriendly,
                    _requiresFeedingAfterScare,
                    out Transform target))
            {
                return;
            }

            playerTarget = target;
            SetFriendly(true, "игрок рядом");
        }

        /// <summary>
        /// Изменяет дружелюбный статус и при необходимости записывает причину изменения.
        /// </summary>
        private void SetFriendly(bool friendly, string reason)
        {
            if (IsFriendly == friendly)
            {
                return;
            }

            IsFriendly = friendly;
            FriendlyChanged?.Invoke(IsFriendly);

            if (logPlayerReactions)
            {
                Debug.Log(
                    $"{name}: friendly = {IsFriendly} ({reason}).",
                    this
                );
            }
        }

        /// <summary>
        /// Ограничивает настройки поведения овцы допустимыми значениями в Inspector.
        /// </summary>
        private void OnValidate()
        {
            initialIdleMaxDelay = Mathf.Max(0f, initialIdleMaxDelay);
            minimumIdleDuration = Mathf.Max(0f, minimumIdleDuration);
            maximumIdleDuration = Mathf.Max(
                minimumIdleDuration,
                maximumIdleDuration
            );
            minimumWanderDuration = Mathf.Max(0f, minimumWanderDuration);
            maximumWanderDuration = Mathf.Max(
                minimumWanderDuration,
                maximumWanderDuration
            );
            minimumWanderDistance = Mathf.Max(0f, minimumWanderDistance);
            maximumWanderPointAttempts = Mathf.Max(
                1,
                maximumWanderPointAttempts
            );
            needChoiceChance = Mathf.Clamp01(needChoiceChance);
            eatingDuration = Mathf.Max(0f, eatingDuration);
            drinkingDuration = Mathf.Max(0f, drinkingDuration);
            restingDuration = Mathf.Max(0f, restingDuration);
            friendlyDistance = Mathf.Max(0.1f, friendlyDistance);
            petDistance = Mathf.Max(0.1f, petDistance);
            feedingFrontHalfAngle = Mathf.Clamp(
                feedingFrontHalfAngle,
                0f,
                180f
            );
            calmAfterFeedingDuration = Mathf.Max(
                0f,
                calmAfterFeedingDuration
            );
            scaredDuration = Mathf.Max(0.1f, scaredDuration);
            minimumFleeDistance = Mathf.Max(0.1f, minimumFleeDistance);
            scaredRunSpeedMultiplier = Mathf.Max(1f, scaredRunSpeedMultiplier);
            hitHopDistance = Mathf.Max(0f, hitHopDistance);
            hitHopHeight = Mathf.Max(0f, hitHopHeight);
            hitHopDuration = Mathf.Max(0.01f, hitHopDuration);
            playerBlockWaitDuration = Mathf.Max(0f, playerBlockWaitDuration);
            playerBlockDetectDistance = Mathf.Max(0.1f, playerBlockDetectDistance);
            playerBlockCorridorHalfWidth = Mathf.Max(0.1f, playerBlockCorridorHalfWidth);
            playerBlockConfirmDuration = Mathf.Max(0f, playerBlockConfirmDuration);
            playerBlockDetourDistance = Mathf.Max(0.2f, playerBlockDetourDistance);
            playerBlockNavMeshSampleRadius = Mathf.Max(0.1f, playerBlockNavMeshSampleRadius);
            playerBlockDetourTimeout = Mathf.Max(0.1f, playerBlockDetourTimeout);
            hitsBeforeWash = Mathf.Max(1, hitsBeforeWash);
            washBlobDuration = Mathf.Max(0f, washBlobDuration);
            shearingDuration = Mathf.Max(0f, shearingDuration);
        }

        /// <summary>
        /// Передаёт изменение состояния внешним подписчикам и выводит отладочный лог.
        /// </summary>
        private void OnStateChanged(
            SheepStateId previousState,
            SheepStateId nextState)
        {
            if (nextState == SheepStateId.Washing)
            {
                audioPresenter?.TryPlay(AnimalAudioAction.Wash);
            }
            else if (nextState == SheepStateId.Shearing)
            {
                _readyToShearAudioTimer = 0f;
                audioPresenter?.TryPlay(AnimalAudioAction.Shear);
            }

            if (logStateTransitions)
            {
                Debug.Log(
                    $"{name}: {previousState} -> {nextState}",
                    this
                );
            }

            StateChanged?.Invoke(previousState, nextState);
        }
    }
}
