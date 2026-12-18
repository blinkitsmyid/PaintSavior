using System;

namespace Game.Sheep.AI
{
    internal sealed class SheepIdleState : ISheepState
    {
        private readonly Func<float> _durationProvider;
        private readonly Func<bool> _tryStartWandering;

        private float _remainingTime;

        public SheepStateId Id => SheepStateId.Idle;

        public SheepIdleState(
            Func<float> durationProvider,
            Func<bool> tryStartWandering)
        {
            _durationProvider = durationProvider ??
                throw new ArgumentNullException(nameof(durationProvider));
            _tryStartWandering = tryStartWandering ??
                throw new ArgumentNullException(nameof(tryStartWandering));
        }

        public void Enter()
        {
            _remainingTime = _durationProvider();
        }

        public void Tick(float deltaTime)
        {
            _remainingTime -= deltaTime;

            if (_remainingTime > 0f)
            {
                return;
            }

            if (_tryStartWandering())
            {
                return;
            }

            // Keep trying once the idle animation has finished. As soon as
            // wandering becomes available, the sheep can leave Idle without
            // waiting through another animation-length interval.
        }

        public void Exit()
        {
        }
    }
}
