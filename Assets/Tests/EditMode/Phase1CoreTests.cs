using NUnit.Framework;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;
using DiscoFootball.Core.Solvers;

namespace DiscoFootball.Tests
{
    public class Phase1CoreTests
    {
        [Test]
        public void Decorator_ShouldBoostSpeedAndExpireAfterDuration()
        {
            var disc = new PlayerDisc(new AccelerationBurstSkill());
            float baseSpeed = disc.EffectiveMoveSpeed;

            disc.ApplyBuff("SpeedPad", duration: 2f, speedMult: 1.5f);
            Assert.AreEqual(baseSpeed * 1.5f, disc.EffectiveMoveSpeed, 0.001f);

            disc.Tick(2.1f);
            Assert.AreEqual(baseSpeed, disc.EffectiveMoveSpeed, 0.001f);
        }

        [Test]
        public void BallTrajectorySolver_MagnusSpin_ShouldCurveBallVelocity()
        {
            var ball = new BallEntity(Vector2D.Zero) { Velocity = new Vector2D(10f, 0f), Spin = 4f };
            var solver = new BallTrajectorySolver();

            solver.Step(ball, surfaceFriction: 0.5f, deltaTime: 0.1f);
            Assert.Greater(ball.Velocity.Y, 0f); // Bóng bị bẻ cong lên theo lực Magnus
        }

        [Test]
        public void LSP_BossCaptainDisc_WorksPolymorphicallyInCollisionAndSkill()
        {
            PlayerDisc boss = new BossCaptainDisc(new ScreamerSkill(2.0f)); // Khai báo bằng kiểu cha PlayerDisc
            boss.Position = Vector2D.Zero;
            boss.Velocity = new Vector2D(8f, 0f);

            var ball = new BallEntity(new Vector2D(0.48f, 0f));
            var resolver = new CollisionResolver();

            bool hit = resolver.ResolveDiscBallCollision(boss, ball);
            bool usedSkill = boss.TryUseSkill(10f, out float finalForce);

            Assert.IsTrue(hit);
            Assert.Greater(ball.Spin, 0f);       // Boss tự tạo xoáy qua virtual method, không cần ép kiểu
            Assert.IsTrue(usedSkill);
            Assert.Greater(finalForce, 20f);     // 10 * 2.0 (Screamer) * 1.25 (Boss Aura) = 25
        }
    }
}