using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Gacha.Tests
{
    public class GachaRollerTests
    {
        private static readonly List<GachaDrop> Pool = new List<GachaDrop>
        {
            new GachaDrop { Id = "silver", Tier = GachaTier.Silver, Weight = 78f },
            new GachaDrop { Id = "blue", Tier = GachaTier.Blue, Weight = 20f },
            new GachaDrop { Id = "gold", Tier = GachaTier.Gold, Weight = 2f }
        };

        [Test]
        public void Roll_ReturnsRequestedCount()
        {
            int pity = 0;
            Assert.AreEqual(10, GachaRoller.Roll(Pool, 10, 40, ref pity, () => 0f).Count);
            Assert.AreEqual(10, pity);
        }

        [Test]
        public void Roll_GuaranteesGoldExactlyAtLimit()
        {
            int pity = 0;
            List<GachaDrop> results = GachaRoller.Roll(Pool, 80, 40, ref pity, () => 0f);

            var goldIndexes = results.Select((drop, index) => (drop, index)).Where(x => x.drop.Tier == GachaTier.Gold).Select(x => x.index);
            CollectionAssert.AreEqual(new[] { 39, 79 }, goldIndexes);
            Assert.AreEqual(0, pity);
        }

        [Test]
        public void Roll_LuckyGoldResetsPity()
        {
            int pity = 12;
            List<GachaDrop> results = GachaRoller.Roll(Pool, 1, 40, ref pity, () => 0.999f);
            Assert.AreEqual("gold", results[0].Id);
            Assert.AreEqual(0, pity);
        }

        [Test]
        public void Roll_FollowsWeights()
        {
            var random = new Random(7);
            int pity = 0;
            // Giới hạn rất lớn để bảo hiểm không làm lệch tỉ lệ gốc.
            List<GachaDrop> results = GachaRoller.Roll(Pool, 50000, int.MaxValue, ref pity, () => (float)random.NextDouble());
            Assert.AreEqual(0.02, results.Count(drop => drop.Id == "gold") / 50000.0, 0.004);
            Assert.AreEqual(0.20, results.Count(drop => drop.Id == "blue") / 50000.0, 0.01);
        }

        [Test]
        public void Roll_IgnoresZeroWeight()
        {
            var pool = new List<GachaDrop> { new GachaDrop { Id = "off", Weight = 0f }, new GachaDrop { Id = "on", Weight = 1f } };
            int pity = 0;
            Assert.IsTrue(GachaRoller.Roll(pool, 20, 40, ref pity, () => 0f).All(drop => drop.Id == "on"));
        }

        [Test]
        public void Roll_ThrowsWhenPityHasNoGold()
        {
            var pool = new List<GachaDrop> { new GachaDrop { Id = "silver" } };
            int pity = 39;
            Assert.Throws<InvalidOperationException>(() => GachaRoller.Roll(pool, 1, 40, ref pity, () => 0f));
        }

        [Test]
        public void GetPercent_UsesTotalWeight() => Assert.AreEqual(20f, GachaRoller.GetPercent(Pool, Pool[1]), 0.001f);
    }
}
