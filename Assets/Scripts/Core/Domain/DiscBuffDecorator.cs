using System;

namespace DiscoFootball.Core.Domain
{
    /// <summary>
    /// [GoF Decorator] Bọc chuỗi chỉ số động trên IDiscStatProvider, tự động hết hạn theo thời gian thực.
    /// Đặt tại Core.Domain để triệt tiêu hoàn toàn phụ thuộc vòng giữa Domain và Patterns.
    /// </summary>
    public class DiscBuffDecorator : IDiscStatProvider
    {
        private IDiscStatProvider _inner;
        public string BuffName { get; }
        public float RemainingDuration { get; private set; }
        public bool IsExpired => RemainingDuration <= 0f;

        private readonly float _speedMultiplier;
        private readonly float _kickMultiplier;
        private readonly float _shieldBonus;
        private readonly float _massBonus;

        public DiscBuffDecorator(
            IDiscStatProvider inner,
            string buffName,
            float duration,
            float speedMultiplier = 1f,
            float kickMultiplier = 1f,
            float shieldBonus = 0f,
            float massBonus = 0f)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration <= 0f)
                throw new OutOfDomainParameterException(nameof(duration), duration, "> 0 s");
            if (float.IsNaN(speedMultiplier) || float.IsInfinity(speedMultiplier) || speedMultiplier <= 0f)
                throw new OutOfDomainParameterException(nameof(speedMultiplier), speedMultiplier, "> 0");
            if (float.IsNaN(kickMultiplier) || float.IsInfinity(kickMultiplier) || kickMultiplier <= 0f)
                throw new OutOfDomainParameterException(nameof(kickMultiplier), kickMultiplier, "> 0");
            if (float.IsNaN(shieldBonus) || float.IsInfinity(shieldBonus))
                throw new NumericalInstabilityException("DiscBuffDecorator.shieldBonus nhận NaN/Infinity.");
            if (float.IsNaN(massBonus) || float.IsInfinity(massBonus))
                throw new NumericalInstabilityException("DiscBuffDecorator.massBonus nhận NaN/Infinity.");

            BuffName = string.IsNullOrWhiteSpace(buffName) ? "Buff" : buffName;
            RemainingDuration = duration;
            _speedMultiplier = speedMultiplier;
            _kickMultiplier = kickMultiplier;
            _shieldBonus = shieldBonus;
            _massBonus = massBonus;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f && RemainingDuration > 0f)
                RemainingDuration = Math.Max(0f, RemainingDuration - deltaTime);
        }

        public IDiscStatProvider Unwrap() => _inner;
        public void RelinkInner(IDiscStatProvider newInner) => _inner = newInner ?? throw new ArgumentNullException(nameof(newInner));

        public float GetMoveSpeed() => _inner.GetMoveSpeed() * _speedMultiplier;
        public float GetKickMultiplier() => _inner.GetKickMultiplier() * _kickMultiplier;
        public float GetShieldRadiusBonus() => _inner.GetShieldRadiusBonus() + _shieldBonus;
        public float GetMass() => _inner.GetMass() + _massBonus;
    }
}
