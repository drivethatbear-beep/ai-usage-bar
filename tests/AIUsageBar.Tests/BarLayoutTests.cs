using AIUsageBar.UI;
using Xunit;

namespace AIUsageBar.Tests
{
    public class BarLayoutTests
    {
        // Width model: level * (base + reset? (below? 5 : 30) + names? 40 + all windows? 20), level 4 = 100 %.
        private static int Width(int level, bool reset, bool names, bool all, bool below) =>
            level * (100 + (reset ? (below ? 5 : 30) : 0) + (names ? 40 : 0) + (all ? 20 : 0));

        private static BarFit Fit(int width, bool wantReset = true) => BarLayout.Fit(6, wantReset, Width, width, minLevel: 4);

        [Fact]
        public void Full_Layout_When_Room()
        {
            Assert.Equal(new BarFit(6, true, true, true), Fit(5000));
        }

        [Fact]
        public void Keeps_The_Size_First_Hiding_Names_Then_Stacking_The_Reset_Then_Second_Numbers_Then_Reset()
        {
            Assert.Equal(new BarFit(6, true, false, true), Fit(6 * 150));
            Assert.Equal(new BarFit(6, true, false, true, resetBelow: true), Fit(6 * 125));
            Assert.Equal(new BarFit(6, true, false, false, resetBelow: true), Fit(6 * 105));
            Assert.Equal(new BarFit(6, false, false, false), Fit(6 * 100));
        }

        [Fact]
        public void Then_Shrinks_Down_To_100_Percent()
        {
            Assert.Equal(new BarFit(5, true, false, false, resetBelow: true), Fit(525));
            Assert.Equal(new BarFit(5, false, false, false), Fit(500));
            Assert.Equal(new BarFit(4, true, false, false, resetBelow: true), Fit(450));
            Assert.Equal(new BarFit(4, false, false, false), Fit(410));
        }

        [Fact]
        public void Finally_Goes_Below_100_Percent()
        {
            Assert.Equal(new BarFit(3, false, false, false), Fit(3 * 100));
            Assert.Equal(new BarFit(1, false, false, false), Fit(10));
        }

        [Fact]
        public void Respects_Reset_Turned_Off()
        {
            Assert.Equal(new BarFit(6, false, true, true), Fit(5000, wantReset: false));
            Assert.Equal(new BarFit(6, false, false, false), Fit(600, wantReset: false));
            Assert.Equal(new BarFit(5, false, false, false), Fit(500, wantReset: false));
        }

        [Fact]
        public void Reset_Below_Only_Comes_With_A_Reset()
        {
            Assert.False(new BarFit(6, false, false, true, resetBelow: true).ResetBelow);
        }
    }
}
