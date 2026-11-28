using NUnit.Framework;

namespace ArenaSurvival.Lab6.Tests
{
    public sealed class SettingsMathTests
    {
        [TestCase(0f, -80f)]
        [TestCase(0.5f, -6.0206f)]
        [TestCase(1f, 0f)]
        [TestCase(-1f, -80f)]
        [TestCase(2f, 0f)]
        [TestCase(float.NaN, -80f)]
        [TestCase(float.PositiveInfinity, -80f)]
        public void VolumeUsesDecibels(float linear, float expected)
        {
            Assert.That(AppSettings.VolumeToDecibels(linear), Is.EqualTo(expected).Within(0.001f));
        }
    }
}
