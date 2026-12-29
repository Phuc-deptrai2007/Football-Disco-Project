using System;

namespace DiscoFootball.Core.Domain
{
    public class PlayerDisc : IDiscStatProvider
    {
        private Vector2D _position;
        private Vector2D _spawnPosition;
        private Vector2D _velocity;
        private Vector2D _driveAcceleration;
        private float _baseMoveSpeed = 4.4f;

        public string DiscId { get; set; } = "Disc";
        public string RoleTag { get; set; } = "Normal";
        public int JerseyNumber { get; set; } = 7;
        public Team Team { get; set; }
        public DynamicTacticalRole AssignedDynamicRole { get; set; } = DynamicTacticalRole.None;
        public bool IsCallingMine => AssignedDynamicRole == DynamicTacticalRole.Chaser;

        /// <summary>Vị trí xuất phát/giao bóng riêng của từng đĩa theo sơ đồ 1v1 / 2v2 / 3v3 (tránh lặp hard-code).</summary>
        public Vector2D SpawnPosition
        {
            get => _spawnPosition;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("PlayerDisc.SpawnPosition nhận NaN/Infinity.");
                _spawnPosition = value;
            }
        }

        /// <summary>Gia tốc lực đẩy chủ động F/m trong bước tích phân hiện tại (tạo quán tính trượt nhẹ khi ngoặt gấp).</summary>
        public Vector2D DriveAcceleration
        {
            get => _driveAcceleration;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("PlayerDisc.DriveAcceleration nhận NaN/Infinity.");
                _driveAcceleration = value;
            }
        }

        /// <summary>
        /// Hệ số ma sát trượt Linear Damping theo đúng bảng thông số:
        /// - Player (#7) & Bot Chaser ("Mine!"): 4.4 (trong miền 4.0 - 5.0, có độ trượt quán tính nhẹ).
        /// - Bot Support: 5.5 & Bot Sweeper/Defense: 5.8 (trong miền 5.0 - 6.0, di chuyển êm, ít trượt lố vị trí).
        /// </summary>
        public float LinearDamping => AssignedDynamicRole switch
        {
            DynamicTacticalRole.Support => 5.5f,
            DynamicTacticalRole.Sweeper => 5.8f,
            _ => 4.4f
        };

        public Vector2D Position
        {
            get => _position;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("PlayerDisc.Position nhận NaN/Infinity.");
                _position = value;
            }
        }

        public Vector2D Velocity
        {
            get => _velocity;
            set
            {
                if (!value.IsFinite) throw new NumericalInstabilityException("PlayerDisc.Velocity nhận NaN/Infinity.");
                _velocity = value;
            }
        }

        public float Radius { get; protected set; } = 0.34f;
        public float BaseMass { get; protected set; } = 1.5f;

        public float BaseMoveSpeed
        {
            get => _baseMoveSpeed;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                    throw new OutOfDomainParameterException(nameof(BaseMoveSpeed), value, "> 0 m/s");
                _baseMoveSpeed = value;
            }
        }

        public float MaxStamina { get; }
        public float Stamina { get; private set; }
        public float StaminaRegenPerSecond { get; }
        public ISkillStrategy ActiveSkill { get; private set; }
        public SkillCooldown Cooldown { get; private set; }

        private IDiscStatProvider _statPipeline;

        public PlayerDisc(ISkillStrategy skill, float maxStamina = 100f, float regenPerSec = 15f, Team team = Team.Blue)
        {
            ActiveSkill = skill ?? throw new ArgumentNullException(nameof(skill));
            if (maxStamina <= 0f || float.IsNaN(maxStamina) || float.IsInfinity(maxStamina))
                throw new OutOfDomainParameterException(nameof(maxStamina), maxStamina, "> 0");
            if (regenPerSec < 0f || float.IsNaN(regenPerSec) || float.IsInfinity(regenPerSec))
                throw new OutOfDomainParameterException(nameof(regenPerSec), regenPerSec, ">= 0");

            MaxStamina = maxStamina;
            Stamina = MaxStamina;
            StaminaRegenPerSecond = regenPerSec;
            Cooldown = new SkillCooldown(skill.CooldownDuration);
            Team = team;
            _statPipeline = this;
        }

        public void SetInitialSpawn(Vector2D spawnPos)
        {
            SpawnPosition = spawnPos;
            Position = spawnPos;
        }

        public void ResetToKickoff()
        {
            Position = _spawnPosition;
            Velocity = Vector2D.Zero;
            DriveAcceleration = Vector2D.Zero;
        }

        // Các phương thức virtual để lớp con (BossCaptainDisc, SpeedsterDisc) override theo chuẩn LSP
        public virtual float GetMoveSpeed() => BaseMoveSpeed;
        public virtual float GetKickMultiplier() => 1.0f;
        public virtual float GetShieldRadiusBonus() => 0.0f;
        public virtual float GetMass() => BaseMass;
        public virtual float GetBonusSpinOnKick() => 0.0f;

        // Các giá trị thực tế sau khi đi qua chuỗi Decorator
        public float EffectiveMoveSpeed => _statPipeline.GetMoveSpeed();
        public float EffectiveKickMultiplier => _statPipeline.GetKickMultiplier();
        public float EffectiveRadius => MathF.Max(0.05f, Radius + _statPipeline.GetShieldRadiusBonus());
        public float EffectiveMass => MathF.Max(0.2f, _statPipeline.GetMass());

        public bool HasActiveBuff => _statPipeline is DiscBuffDecorator;

        public float KineticEnergy => 0.5f * EffectiveMass * _velocity.SqrMagnitude;
        public Vector2D LinearMomentum => _velocity * EffectiveMass;

        public void ApplyBuff(string name, float duration, float speedMult = 1f, float kickMult = 1f, float shieldBonus = 0f, float massBonus = 0f)
        {
            if (Radius + shieldBonus <= 0.05f)
                throw new OutOfDomainParameterException(nameof(shieldBonus), shieldBonus, $"> {0.05f - Radius:F2} m");
            if (BaseMass + massBonus <= 0.1f)
                throw new OutOfDomainParameterException(nameof(massBonus), massBonus, $"> {0.1f - BaseMass:F2} kg");

            _statPipeline = new DiscBuffDecorator(_statPipeline, name, duration, speedMult, kickMult, shieldBonus, massBonus);
        }

        /// <summary>
        /// Phóng đĩa theo cơ chế Kéo-thả (Drag & Flick Slingshot) kiểu Disco Soccer / Soccer Stars.
        /// </summary>
        public Vector2D ApplyFlickImpulse(Vector2D dragVector, float maxDragDistance = 2.1f, float maxImpulse = 8.6f)
        {
            if (float.IsNaN(maxDragDistance) || maxDragDistance <= 0.05f)
                throw new OutOfDomainParameterException(nameof(maxDragDistance), maxDragDistance, "> 0.05");
            if (float.IsNaN(maxImpulse) || maxImpulse < 0f)
                throw new OutOfDomainParameterException(nameof(maxImpulse), maxImpulse, ">= 0");

            Vector2D launchDir = (-dragVector).Normalized;
            float pullRatio = Math.Clamp(dragVector.Magnitude / maxDragDistance, 0f, 1f);
            float impulseMag = pullRatio * maxImpulse * EffectiveKickMultiplier;
            Vector2D deltaV = launchDir * (impulseMag / EffectiveMass);
            Velocity += deltaV;
            ConsumeStamina(pullRatio * 12f);
            return deltaV;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Stamina = Math.Min(MaxStamina, Stamina + StaminaRegenPerSecond * deltaTime);
            Cooldown.Tick(deltaTime);
            _statPipeline = PruneExpiredBuffs(_statPipeline, deltaTime);
        }

        private static IDiscStatProvider PruneExpiredBuffs(IDiscStatProvider node, float dt)
        {
            if (node is DiscBuffDecorator buff)
            {
                IDiscStatProvider cleanInner = PruneExpiredBuffs(buff.Unwrap(), dt);
                buff.Tick(dt);
                if (buff.IsExpired) return cleanInner;
                buff.RelinkInner(cleanInner);
                return buff;
            }
            return node;
        }

        public void ConsumeStamina(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount))
                throw new NumericalInstabilityException("PlayerDisc.ConsumeStamina nhận NaN/Infinity.");
            if (amount <= 0f) return;
            Stamina = Math.Max(0f, Stamina - amount);
        }

        /// <summary>
        /// [Chuẩn Live OCP] Ủy quyền hoàn toàn hiệu ứng kích hoạt sang ActiveSkill.OnActivated(this) — 0 so sánh chuỗi tên Skill.
        /// </summary>
        public virtual bool TryUseSkill(float baseKickForce, out float finalKickForce)
        {
            if (float.IsNaN(baseKickForce) || float.IsInfinity(baseKickForce) || baseKickForce < 0f)
                throw new OutOfDomainParameterException(nameof(baseKickForce), baseKickForce, ">= 0");

            if (!Cooldown.IsReady || Stamina < ActiveSkill.StaminaCost)
            {
                finalKickForce = baseKickForce * EffectiveKickMultiplier;
                return false;
            }

            ConsumeStamina(ActiveSkill.StaminaCost);
            Cooldown.Trigger();
            ActiveSkill.OnActivated(this);

            finalKickForce = ActiveSkill.CalculateKickForce(baseKickForce) * EffectiveKickMultiplier;
            return true;
        }

        public void ResetState()
        {
            Stamina = MaxStamina;
            Cooldown.Reset();
            Velocity = Vector2D.Zero;
            DriveAcceleration = Vector2D.Zero;
            _statPipeline = this;
        }

        public void RestoreState(float stamina, float cooldownRemaining)
        {
            ResetState();
            Stamina = Math.Clamp(stamina, 0f, MaxStamina);
            Cooldown.SetRemaining(cooldownRemaining);
        }

        /// <summary>
        /// Đồng bộ trạng thái đĩa từ gói Snapshot của LAN Host (có kiểm tra NaN/Infinity nghiêm ngặt).
        /// </summary>
        public void ApplyNetworkState(Vector2D position, Vector2D velocity, float stamina, float cooldownRemaining, DynamicTacticalRole role)
        {
            if (float.IsNaN(stamina) || float.IsInfinity(stamina) || float.IsNaN(cooldownRemaining) || float.IsInfinity(cooldownRemaining))
                throw new NumericalInstabilityException("PlayerDisc.ApplyNetworkState nhận stamina/cooldown NaN hoặc Infinity.");

            Position = position;
            Velocity = velocity;
            DriveAcceleration = Vector2D.Zero;
            Stamina = Math.Clamp(stamina, 0f, MaxStamina);
            Cooldown.SetRemaining(Math.Max(0f, cooldownRemaining));
            AssignedDynamicRole = role;
        }

        public void SetSkill(ISkillStrategy newSkill)
        {
            ActiveSkill = newSkill ?? throw new ArgumentNullException(nameof(newSkill));
            Cooldown = new SkillCooldown(newSkill.CooldownDuration);
        }
    }
}
