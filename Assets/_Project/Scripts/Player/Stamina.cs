namespace Vchod.Player
{
    /// <summary>
    /// T-053 tempo: a tired player after a night shift cannot sprint through the whole house.
    /// Sprinting drains breath; after a short pause it comes back. Run dry and you must recover
    /// to a share of it before sprinting again. Pure, so it can be tested.
    /// </summary>
    public sealed class Stamina
    {
        private readonly float _drainSeconds;
        private readonly float _recoverSeconds;
        private readonly float _recoverDelay;
        private readonly float _resumeAt;
        private float _sinceSprint;

        public Stamina(float drainSeconds, float recoverSeconds, float recoverDelay, float resumeAt)
        {
            _drainSeconds = System.Math.Max(0.1f, drainSeconds);
            _recoverSeconds = System.Math.Max(0.1f, recoverSeconds);
            _recoverDelay = recoverDelay;
            _resumeAt = resumeAt;
        }

        /// <summary>0 = out of breath, 1 = rested.</summary>
        public float Value { get; private set; } = 1f;
        public bool Exhausted { get; private set; }
        public bool CanSprint => !Exhausted && Value > 0f;

        public void Tick(float dt, bool sprinting)
        {
            if (sprinting && CanSprint)
            {
                _sinceSprint = 0f;
                Value = System.Math.Max(0f, Value - dt / _drainSeconds);
                if (Value <= 0f) Exhausted = true;
                return;
            }
            _sinceSprint += dt;
            if (_sinceSprint < _recoverDelay) return;
            Value = System.Math.Min(1f, Value + dt / _recoverSeconds);
            if (Exhausted && Value >= _resumeAt) Exhausted = false;
        }
    }
}
