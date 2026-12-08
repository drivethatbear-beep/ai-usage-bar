using System.Drawing;
using AIUsageBar.Core;
using AIUsageBar.UI;
using Xunit;

namespace AIUsageBar.Tests
{
    public class SeedStyleTests
    {
        private static int Rgb(Color c) => c.ToArgb() & 0xFFFFFF;

        [Fact]
        public void Light_And_Dark_Tokens_Match_Seed()
        {
            var l = SeedStyle.For(true);
            var d = SeedStyle.For(false);
            Assert.Equal(0x1A1C20, Rgb(l.Label));      // fg-neutral
            Assert.Equal(0xF3F4F5, Rgb(d.Label));
            Assert.Equal(0x555D6D, Rgb(l.Secondary));  // fg-neutral-muted
            Assert.Equal(0xDCDEE3, Rgb(d.Secondary));
            Assert.Equal(0x9B7821, Rgb(l.Warning));    // fg-warning
            Assert.Equal(0xCA901C, Rgb(d.Warning));
            Assert.Equal(0xFA342C, Rgb(l.Critical));   // fg-critical
            Assert.Equal(0xFF6E60, Rgb(d.Critical));
            Assert.Equal(0x217CF9, Rgb(l.PcAccent));   // fg-informative
            Assert.Equal(0x217CF9, Rgb(d.PcAccent));
            Assert.Equal(0xFFFFFF, Rgb(l.ModuleFill)); // white layer on the grey basement
            Assert.Equal(0xF3F4F5, Rgb(l.AcrylicTint));
            Assert.Equal(0xFF6600, Rgb(SeedStyle.Brand));
        }

        [Theory]
        [InlineData(-5, 0)]
        [InlineData(50, 180)]
        [InlineData(100, 360)]
        [InlineData(130, 360)]
        public void Sweep_Is_Clamped(double remaining, float degrees)
        {
            Assert.Equal(degrees, SeedStyle.Sweep(remaining), 3);
        }

        [Fact]
        public void StateColor_Only_Changes_When_Low()
        {
            var s = SeedStyle.For(true);
            var normal = Color.FromArgb(0x12, 0x34, 0x56);
            Assert.Equal(normal, s.StateColor(Severity.Normal, normal));
            Assert.Equal(s.Warning, s.StateColor(Severity.Low, normal));
            Assert.Equal(s.Critical, s.StateColor(Severity.Critical, normal));
        }

        [Fact]
        public void Font_Is_Pretendard_Or_Malgun_Gothic()
        {
            using (var bold = SeedStyle.Font(26, 700))
            using (var text = SeedStyle.Font(13))
            {
                var want = SeedStyle.HasPretendard ? "Pretendard" : "Malgun Gothic";
                Assert.Equal(want, bold.Name);
                Assert.True(bold.Bold);
                Assert.StartsWith(want, text.Name);
                Assert.False(text.Bold);
                Assert.Equal(26f, bold.Size, 3);
                Assert.Equal(GraphicsUnit.Pixel, bold.Unit);
            }
        }
    }
}
