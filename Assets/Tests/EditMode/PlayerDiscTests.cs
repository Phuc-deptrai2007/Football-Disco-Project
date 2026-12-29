using NUnit.Framework;
using DiscoFootball.Core.Domain;
using DiscoFootball.Core.Patterns;

namespace DiscoFootball.Tests
{
    public class PlayerDiscTests
    {
        [Test]
        public void Stamina_ShouldClampBetweenZeroAndMax()
        {
            var disc = new PlayerDisc(new ScreamerSkill(), maxStamina: 100f, regenPerSec: 20f);

            disc.ConsumeStamina(150f);
            Assert.AreEqual(0f, disc.Stamina, 0.001f);

            disc.Tick(10f); // Hồi 200 stamina -> phải kẹt ở 100
            Assert.AreEqual(100f, disc.Stamina, 0.001f);
        }

        [Test]
        public void ScreamerSkill_ShouldConsumeStaminaAndBoostForce_WhenReady()
        {
            var disc = new PlayerDisc(new ScreamerSkill(powerMultiplier: 2f), maxStamina: 100f);

            bool used = disc.TryUseSkill(10f, out float finalForce);

            Assert.IsTrue(used);
            Assert.AreEqual(20f, finalForce, 0.001f);
            Assert.AreEqual(60f, disc.Stamina, 0.001f);
            Assert.IsFalse(disc.Cooldown.IsReady);
        }

        [Test]
        public void SkillCooldown_ShouldBlockReuseUntilDurationPasses()
        {
            var disc = new PlayerDisc(new ScreamerSkill(), maxStamina: 100f, regenPerSec: 0f);

            Assert.IsTrue(disc.TryUseSkill(10f, out _));
            Assert.IsFalse(disc.TryUseSkill(10f, out _)); // Đang hồi chiêu -> phải trả về false

            disc.Tick(5f); // Hết 5 giây hồi chiêu
            Assert.IsTrue(disc.Cooldown.IsReady);
            Assert.IsTrue(disc.TryUseSkill(10f, out _));
        }
    }
}
