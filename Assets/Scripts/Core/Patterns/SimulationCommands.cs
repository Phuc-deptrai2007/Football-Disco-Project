using System;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Patterns
{
    /// <summary>
    /// [GoF Command 1] Lệnh kéo-thả bắn đĩa (Slingshot Flick) tách biệt Input UI với Domain.
    /// </summary>
    public sealed class FlickDiscCommand : ISimulationCommand
    {
        private readonly PlayerDisc _disc;
        private readonly Vector2D _dragVector;
        private readonly float _maxDrag;
        private readonly float _maxImpulse;

        public string CommandName => "FlickDisc";

        public FlickDiscCommand(PlayerDisc disc, Vector2D dragVector, float maxDrag = 2.5f, float maxImpulse = 26f)
        {
            _disc = disc ?? throw new ArgumentNullException(nameof(disc));
            _dragVector = dragVector;
            _maxDrag = maxDrag;
            _maxImpulse = maxImpulse;
        }

        public void Execute()
        {
            _disc.ApplyFlickImpulse(_dragVector, _maxDrag, _maxImpulse);
        }
    }

    /// <summary>
    /// [GoF Command 2 - Chuẩn Live OCP] Lệnh kích hoạt kỹ năng chiến thuật trên đĩa cầu thủ.
    /// Không chứa bất kỳ câu lệnh so sánh chuỗi tên Skill nào: mọi cơ chế ủy quyền đa hình qua ISkillStrategy.
    /// </summary>
    public sealed class ActivateSkillCommand : ISimulationCommand
    {
        private readonly PlayerDisc _disc;
        private readonly BallEntity _ball;
        private readonly float _baseKickForce;
        private readonly float _kickRange;
        private readonly Vector2D? _explicitDirection;
        private readonly IMatchEventPublisher _eventBus;

        public bool WasTriggered { get; private set; }
        public string CommandName => "ActivateSkill";

        public ActivateSkillCommand(
            PlayerDisc disc,
            BallEntity ball,
            float baseKickForce = 8.4f,
            float kickRange = 1.35f,
            Vector2D? explicitDirection = null,
            IMatchEventPublisher eventBus = null)
        {
            _disc = disc ?? throw new ArgumentNullException(nameof(disc));
            _ball = ball;
            _baseKickForce = baseKickForce;
            _kickRange = kickRange;
            _explicitDirection = explicitDirection;
            _eventBus = eventBus;
        }

        public void Execute()
        {
            WasTriggered = _disc.TryUseSkill(_baseKickForce, out float finalForce);
            if (!WasTriggered) return;

            _eventBus?.PublishSkillActivated(_disc, _disc.ActiveSkill.Name);
            if (_ball == null) return;

            float dist = Vector2D.Distance(_disc.Position, _ball.Position);
            if (dist <= _kickRange)
            {
                Vector2D dir = (_explicitDirection.HasValue && _explicitDirection.Value.SqrMagnitude > 1e-4f)
                    ? _explicitDirection.Value.Normalized
                    : (_ball.Position - _disc.Position).Normalized;

                if (dir.SqrMagnitude < 1e-4f)
                    dir = _disc.Team == Team.Blue ? Vector2D.Right : -Vector2D.Right;

                _disc.ActiveSkill.ApplyBallSkillEffect(_disc, _ball, dir, finalForce);
            }
        }
    }

    /// <summary>
    /// [GoF Command 3] Lệnh sút/chuyền bóng cơ bản của người chơi — chuyển toàn bộ luật sút bóng từ Presentation về Core.
    /// </summary>
    public sealed class KickBallCommand : ISimulationCommand
    {
        private readonly PlayerDisc _disc;
        private readonly BallEntity _ball;
        private readonly float _kickSpeed;
        private readonly float _reachBuffer;
        private readonly float _maxBallSpeed;
        private readonly IMatchEventPublisher _eventBus;

        public bool DidKickBall { get; private set; }
        public string CommandName => "KickBall";

        public KickBallCommand(
            PlayerDisc disc,
            BallEntity ball,
            float kickSpeed,
            float reachBuffer = 0.34f,
            float maxBallSpeed = 10.5f,
            IMatchEventPublisher eventBus = null)
        {
            _disc = disc ?? throw new ArgumentNullException(nameof(disc));
            _ball = ball ?? throw new ArgumentNullException(nameof(ball));
            if (float.IsNaN(kickSpeed) || kickSpeed <= 0f)
                throw new OutOfDomainParameterException(nameof(kickSpeed), kickSpeed, "> 0 m/s");

            _kickSpeed = kickSpeed;
            _reachBuffer = MathF.Max(0.05f, reachBuffer);
            _maxBallSpeed = MathF.Max(2.0f, maxBallSpeed);
            _eventBus = eventBus;
        }

        public void Execute()
        {
            float dist = Vector2D.Distance(_disc.Position, _ball.Position);
            if (dist > _disc.EffectiveRadius + _ball.Radius + _reachBuffer)
            {
                DidKickBall = false;
                return;
            }

            Vector2D dir = (_ball.Position - _disc.Position).Normalized;
            if (dir.SqrMagnitude < 1e-4f)
                dir = _disc.Team == Team.Blue ? Vector2D.Right : -Vector2D.Right;

            float effectiveSpeed = _kickSpeed * _disc.EffectiveKickMultiplier;
            _ball.Velocity = (dir * effectiveSpeed).ClampMagnitude(_maxBallSpeed);
            _ball.Spin = Math.Clamp(_ball.Spin + _disc.GetBonusSpinOnKick() * 0.20f, -4.0f, 4.0f);
            DidKickBall = true;
            _eventBus?.PublishCollision("DiscBall", _ball.Position);
        }
    }

    /// <summary>
    /// [GoF Command 4] Lệnh chuyền bóng thông minh cho đồng đội gần nhất/thoáng nhất (Phím R / I).
    /// Tách 100% luật chuyền bóng vào tầng Core để Unit Test độc lập.
    /// </summary>
    public sealed class PassBallCommand : ISimulationCommand
    {
        private readonly PlayerDisc _passer;
        private readonly BallEntity _ball;
        private readonly System.Collections.Generic.IReadOnlyList<PlayerDisc> _allDiscs;
        private readonly float _passSpeed;
        private readonly float _reachBuffer;
        private readonly IMatchEventPublisher _eventBus;

        public bool DidPassBall { get; private set; }
        public PlayerDisc TargetTeammate { get; private set; }
        public string CommandName => "PassBall";

        public PassBallCommand(
            PlayerDisc passer,
            BallEntity ball,
            System.Collections.Generic.IReadOnlyList<PlayerDisc> allDiscs,
            float passSpeed = 7.6f,
            float reachBuffer = 0.42f,
            IMatchEventPublisher eventBus = null)
        {
            _passer = passer ?? throw new ArgumentNullException(nameof(passer));
            _ball = ball ?? throw new ArgumentNullException(nameof(ball));
            _allDiscs = allDiscs;
            if (float.IsNaN(passSpeed) || passSpeed <= 0f)
                throw new OutOfDomainParameterException(nameof(passSpeed), passSpeed, "> 0 m/s");

            _passSpeed = passSpeed;
            _reachBuffer = MathF.Max(0.10f, reachBuffer);
            _eventBus = eventBus;
        }

        public void Execute()
        {
            float distToBall = Vector2D.Distance(_passer.Position, _ball.Position);
            if (distToBall > _passer.EffectiveRadius + _ball.Radius + _reachBuffer)
            {
                DidPassBall = false;
                return;
            }

            PlayerDisc bestMate = FindBestPassTarget();
            TargetTeammate = bestMate;

            Vector2D passDir;
            if (bestMate != null)
            {
                Vector2D leadTarget = bestMate.Position + bestMate.Velocity * 0.22f;
                passDir = (leadTarget - _ball.Position).Normalized;
            }
            else
            {
                passDir = (_ball.Position - _passer.Position).Normalized;
            }

            if (passDir.SqrMagnitude < 1e-4f)
                passDir = _passer.Team == Team.Blue ? Vector2D.Right : -Vector2D.Right;

            _ball.Velocity = (passDir * _passSpeed).ClampMagnitude(9.4f);
            _ball.Spin *= 0.35f;
            DidPassBall = true;
            _eventBus?.PublishCollision("Pass", _ball.Position);
        }

        private PlayerDisc FindBestPassTarget()
        {
            if (_allDiscs == null) return null;
            PlayerDisc best = null;
            float bestScore = float.MinValue;
            float attackSign = _passer.Team == Team.Blue ? 1f : -1f;

            for (int i = 0; i < _allDiscs.Count; i++)
            {
                PlayerDisc candidate = _allDiscs[i];
                if (candidate == null || ReferenceEquals(candidate, _passer) || candidate.Team != _passer.Team)
                    continue;

                float dist = Vector2D.Distance(_passer.Position, candidate.Position);
                if (dist < 0.45f) continue;

                float forwardGain = (candidate.Position.X - _passer.Position.X) * attackSign;
                float score = forwardGain * 1.35f - dist * 0.45f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// [GoF Command 5] Lệnh hoán đổi Bộ giải vật lý (Euler / Verlet / RK4) ngay tại Runtime.
    /// </summary>
    public sealed class SwapSolverCommand : ISimulationCommand
    {
        private readonly MatchSimulationRunner _runner;
        private readonly IPhysicsSolver _newSolver;

        public string CommandName => $"SwapSolver({_newSolver.SolverName})";

        public SwapSolverCommand(MatchSimulationRunner runner, IPhysicsSolver newSolver)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
            _newSolver = newSolver ?? throw new ArgumentNullException(nameof(newSolver));
        }

        public void Execute() => _runner.SetPhysicsSolver(_newSolver);
    }
}
