using System;

namespace DiscoFootball.Core.Domain
{
    public class SkillCooldown
    {
        public float Duration { get; }
        public float Remaining { get; private set; }
        public bool IsReady => Remaining <= 0f;
        public float NormalizedProgress => Duration <= 1e-4f ? 1f : Math.Clamp(1f - (Remaining / Duration), 0f, 1f);

        public SkillCooldown(float duration)
        {
            if (float.IsNaN(duration) || duration < 0f)
                throw new OutOfDomainParameterException(nameof(duration), duration, ">= 0");
            Duration = duration;
            Remaining = 0f;
        }

        public void SetRemaining(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new NumericalInstabilityException("SkillCooldown.SetRemaining nhận NaN/Infinity.");
            Remaining = Math.Clamp(value, 0f, Duration);
        }

        public void Trigger() => Remaining = Duration;

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || Remaining <= 0f) return;
            Remaining = Math.Max(0f, Remaining - deltaTime);
        }

        public void Reset() => Remaining = 0f;
    }
}
