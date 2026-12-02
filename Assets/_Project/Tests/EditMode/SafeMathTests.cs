using DestroyAMountain.Core;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class SafeMathTests
    {
        [Test]
        public void AddSaturatesInsteadOfOverflowing()
        {
            Assert.AreEqual(long.MaxValue, SafeMath.SaturatingAdd(long.MaxValue - 5, 100));
            Assert.AreEqual(long.MinValue, SafeMath.SaturatingAdd(long.MinValue + 5, -100));
            Assert.AreEqual(7, SafeMath.SaturatingAdd(3, 4));
        }

        [Test]
        public void SubAndMulSaturate()
        {
            Assert.AreEqual(long.MinValue, SafeMath.SaturatingSub(long.MinValue + 1, 10));
            Assert.AreEqual(long.MaxValue, SafeMath.SaturatingMul(long.MaxValue / 2, 3));
            Assert.AreEqual(long.MinValue, SafeMath.SaturatingMul(long.MaxValue / 2, -3));
            Assert.AreEqual(0, SafeMath.MulFactor(1000, double.NaN));
            Assert.AreEqual(250, SafeMath.MulFactor(1000, 0.25));
        }

        [Test]
        public void DeterministicRandomIsReproducible()
        {
            var a = new DeterministicRandom(99);
            var b = new DeterministicRandom(99);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
            var r = new DeterministicRandom(1);
            for (int i = 0; i < 1000; i++)
            {
                int v = r.Range(-3, 7);
                Assert.That(v, Is.InRange(-3, 6));
            }
        }
    }
}
