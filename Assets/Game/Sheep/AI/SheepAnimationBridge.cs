using UnityEngine;
using UnityEngine.AI;

using Game.Animals.Core;

namespace Game.Sheep.AI
{
    /// <summary>
    /// Переводит состояния и реакции овцы в универсальные команды визуального представления животного.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Paint Savior/Sheep/Sheep Animation Bridge")]
    public sealed class SheepAnimationBridge : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Компонент логики овцы, который сообщает о состояниях и реакциях.")]
        [SerializeField] private SheepBrain sheepBrain;

        [Tooltip("Универсальный компонент, передающий логические команды Animator.")]
        [SerializeField] private AnimalAnimationPresenter animationPresenter;

        [Tooltip("NavMeshAgent, фактическая скорость которого управляет анимацией движения.")]
        [SerializeField] private NavMeshAgent agent;

        private SheepWoolGrowth _woolGrowth;

        [Header("Movement Animation")]
        [Tooltip("Множитель параметра движения Animator для обычного перемещения.")]
        [SerializeField, Range(0f, 1f)] private float walkAnimationSpeed = 0.5f;

        [Tooltip("Множитель параметра движения Animator для испуганного бегства.")]
        [SerializeField, Range(0f, 1f)] private float runAnimationSpeed = 1f;

        [Header("Animation Playback")]
        [Tooltip("Дополнительный множитель воспроизведения текущей анимации во время испуганного бегства.")]
        [SerializeField, Min(0.1f)] private float scaredPlaybackSpeedMultiplier = 1.25f;

        private Animator _playbackSpeedAnimator;
        private float _normalAnimatorSpeed = 1f;

        /// <summary>
        /// Находит компоненты овцы, если они не назначены вручную в Inspector.
        /// </summary>
        private void Awake()
        {
            if (sheepBrain == null)
            {
                sheepBrain =
                    GetComponent<SheepBrain>();
            }

            if (animationPresenter == null)
            {
                animationPresenter =
                    GetComponent<AnimalAnimationPresenter>();
            }

            if (agent == null)
            {
                agent =
                    GetComponent<NavMeshAgent>();
            }

            _woolGrowth =
                GetComponent<SheepWoolGrowth>();
        }

        /// <summary>
        /// Подписывается на смену состояния, дружелюбия и успешное кормление овцы.
        /// </summary>
        private void OnEnable()
        {
            if (sheepBrain != null)
            {
                sheepBrain.StateChanged +=
                    OnStateChanged;
                sheepBrain.FriendlyChanged +=
                    OnFriendlyChanged;
                sheepBrain.FeedSucceeded +=
                    OnFeedSucceeded;
            }

            if (_woolGrowth != null)
            {
                _woolGrowth.StageChanged +=
                    OnWoolStageChanged;
            }
        }

        /// <summary>
        /// Синхронизирует визуальное состояние после запуска всех компонентов овцы.
        /// </summary>
        private void Start()
        {
            if (animationPresenter != null)
            {
                animationPresenter.RefreshAnimator();
            }

            ApplyAnimatorPlaybackSpeed();
            RefreshFromBrain();
        }

        /// <summary>
        /// Передаёт Animator фактическую скорость NavMeshAgent, чтобы ходьба включалась при любом перемещении овцы.
        /// </summary>
        private void Update()
        {
            ApplyAnimatorPlaybackSpeed();
            if (sheepBrain != null)
            {
                ApplyState(sheepBrain.CurrentStateId);
            }

            ApplyMovementAnimation();
        }

        /// <summary>
        /// Отписывается от событий овцы при отключении компонента.
        /// </summary>
        private void OnDisable()
        {
            RestoreAnimatorPlaybackSpeed();

            if (sheepBrain != null)
            {
                sheepBrain.StateChanged -=
                    OnStateChanged;
                sheepBrain.FriendlyChanged -=
                    OnFriendlyChanged;
                sheepBrain.FeedSucceeded -=
                    OnFeedSucceeded;
            }

            if (_woolGrowth != null)
            {
                _woolGrowth.StageChanged -=
                    OnWoolStageChanged;
            }
        }

        /// <summary>
        /// Переводит новое состояние FSM в действие и скорость визуального представления.
        /// </summary>
        private void OnStateChanged(
            SheepStateId previousState,
            SheepStateId nextState)
        {
            ApplyState(nextState);
            ApplyMood();
            ApplyAnimatorPlaybackSpeed();
        }

        /// <summary>
        /// Ускоряет воспроизведение текущего клипа только во время испуга и сохраняет базовую скорость Animator.
        /// </summary>
        private void ApplyAnimatorPlaybackSpeed()
        {
            if (animationPresenter == null)
            {
                return;
            }

            Animator activeAnimator = animationPresenter.Animator;
            if (activeAnimator == null)
            {
                return;
            }

            if (_playbackSpeedAnimator != activeAnimator)
            {
                _playbackSpeedAnimator = activeAnimator;
                _normalAnimatorSpeed = activeAnimator.speed;
            }

            float multiplier = sheepBrain != null && sheepBrain.IsScared
                ? Mathf.Max(0.1f, scaredPlaybackSpeedMultiplier)
                : 1f;

            activeAnimator.speed = _normalAnimatorSpeed * multiplier;
        }

        /// <summary>
        /// Возвращает Animator исходную скорость при отключении компонента.
        /// </summary>
        private void RestoreAnimatorPlaybackSpeed()
        {
            if (_playbackSpeedAnimator != null)
            {
                _playbackSpeedAnimator.speed = _normalAnimatorSpeed;
                _playbackSpeedAnimator = null;
            }
        }

        /// <summary>
        /// Обновляет настроение представления после изменения дружелюбия овцы.
        /// </summary>
        private void OnFriendlyChanged(
            bool isFriendly)
        {
            ApplyMood();
        }

        /// <summary>
        /// Запускает короткую визуальную реакцию на успешное кормление.
        /// </summary>
        private void OnFeedSucceeded()
        {
            if (animationPresenter == null)
            {
                return;
            }

            animationPresenter.SetMood(
                AnimalAnimationMood.Friendly
            );
        }

        /// <summary>
        /// Переподключает Animator к активной модели после смены стадии шерсти.
        /// </summary>
        private void OnWoolStageChanged(
            WoolGrowthStage previousStage,
            WoolGrowthStage nextStage)
        {
            if (animationPresenter == null)
            {
                return;
            }

            animationPresenter.RefreshAnimator();
            RefreshFromBrain();
        }

        /// <summary>
        /// Синхронизирует действие и настроение с текущими данными SheepBrain.
        /// </summary>
        private void RefreshFromBrain()
        {
            if (sheepBrain == null)
            {
                return;
            }

            ApplyState(
                sheepBrain.CurrentStateId
            );
            ApplyMood();
        }

        /// <summary>
        /// Применяет к presenter визуальное действие и нормализованную скорость для состояния овцы.
        /// </summary>
        private void ApplyState(
            SheepStateId state)
        {
            if (animationPresenter == null)
            {
                return;
            }

            AnimalAnimationAction action =
                AnimalAnimationAction.None;

            switch (state)
            {
                case SheepStateId.Eating:
                case SheepStateId.Drinking:
                case SheepStateId.Resting:
                    if (sheepBrain != null && sheepBrain.IsPerformingNeedAction)
                    {
                        action = AnimalAnimationAction.Drink;
                    }
                    break;
                case SheepStateId.Washing:
                    action = AnimalAnimationAction.Wash;
                    break;
                case SheepStateId.Shearing:
                    action = AnimalAnimationAction.Shear;
                    break;
            }

            if (animationPresenter.CurrentAction != action)
            {
                animationPresenter.SetAction(action);
            }
        }

        /// <summary>
        /// Преобразует текущую скорость NavMeshAgent в параметр движения Animator с учётом режима ходьбы или испуга.
        /// </summary>
        private void ApplyMovementAnimation()
        {
            if (animationPresenter == null)
            {
                return;
            }

            if (agent == null ||
                !agent.enabled ||
                !agent.isOnNavMesh)
            {
                animationPresenter.SetMoveSpeed(0f);
                return;
            }

            float agentSpeed =
                Mathf.Max(agent.speed, 0.01f);

            float normalizedVelocity =
                Mathf.Clamp01(
                    agent.velocity.magnitude /
                    agentSpeed
                );

            float animationSpeed =
                sheepBrain != null && sheepBrain.IsScared
                    ? runAnimationSpeed
                    : walkAnimationSpeed;

            animationPresenter.SetMoveSpeed(
                normalizedVelocity * animationSpeed
            );
        }

        /// <summary>
        /// Применяет настроение овцы с приоритетом испуга над дружелюбием.
        /// </summary>
        private void ApplyMood()
        {
            if (animationPresenter == null || sheepBrain == null)
            {
                return;
            }

            if (sheepBrain.IsScared)
            {
                animationPresenter.SetMood(
                    AnimalAnimationMood.Scared
                );
                return;
            }

            animationPresenter.SetMood(
                sheepBrain.IsFriendly
                    ? AnimalAnimationMood.Friendly
                    : AnimalAnimationMood.Calm
            );
        }

        /// <summary>
        /// Не допускает нулевого или отрицательного множителя проигрывания клипа в Inspector.
        /// </summary>
        private void OnValidate()
        {
            walkAnimationSpeed = Mathf.Clamp01(walkAnimationSpeed);
            runAnimationSpeed = Mathf.Clamp01(runAnimationSpeed);
            scaredPlaybackSpeedMultiplier = Mathf.Max(
                0.1f,
                scaredPlaybackSpeedMultiplier
            );
        }
    }
}
