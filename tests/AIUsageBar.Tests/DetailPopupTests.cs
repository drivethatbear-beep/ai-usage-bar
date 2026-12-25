using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using AIUsageBar.UI;
using Xunit;

namespace AIUsageBar.Tests
{
    public class DetailPopupTests
    {
        private static List<CardSection> Sections(params int[] rows)
        {
            var list = new List<CardSection>();
            foreach (var n in rows)
            {
                var s = new CardSection { Tag = "CL", Name = "Claude", Plan = "Max" };
                for (var i = 0; i < n; i++)
                    s.Rows.Add(new CardRow { Percent = "66%", Window = "5시간", ResetText = "오늘 20:09 초기화", InText = "2시간 41분 후", Remaining = 66 });
                list.Add(s);
            }
            return list;
        }

        [Theory]
        [InlineData(3270, 2084, 2f)]
        [InlineData(1920, 1032, 1f)]
        [InlineData(3840, 2088, 1.5f)]
        [InlineData(1366, 720, 1f)]
        public void Full_Card_Fits_The_Screen(int w, int h, float scale)
        {
            foreach (var backdrop in new[] { true, false })
                using (var r = CardRenderer.Fit(Sections(1, 1, 4, 3, 2), scale, true, backdrop, new Size(w, h)))
                {
                    var size = r.Measure(Sections(1, 1, 4, 3, 2));
                    Assert.Equal(2, r.Columns);
                    Assert.InRange(size.Height, 1, h * 0.95);
                    Assert.InRange(size.Width, 1, w * 0.7);
                }
        }

        [Theory]
        [InlineData(3270, 2084, 2f)]
        [InlineData(1366, 720, 1f)]
        public void Zoom_Is_Relative_To_The_Fitted_Size_And_Stays_On_Screen(int w, int h, float scale)
        {
            var list = Sections(1, 1, 4, 3, 2);
            var area = new Size(w, h);
            using (var fit = CardRenderer.Fit(list, scale, true, true, area))
            using (var big = CardRenderer.Fit(list, scale, true, true, area, 1.5f))
            using (var small = CardRenderer.Fit(list, scale, true, true, area, 0.7f))
            {
                Assert.True(big.Measure(list).Height > fit.Measure(list).Height);
                Assert.InRange(big.Measure(list).Height, 1, h);
                Assert.InRange(big.Measure(list).Width, 1, w);
                Assert.True(small.Measure(list).Height < fit.Measure(list).Height);
                Assert.Equal(fit.Columns, big.Columns);
            }
        }

        [Fact]
        public void Short_Card_Keeps_One_Column_At_Full_Scale()
        {
            using (var r = CardRenderer.Fit(Sections(1), 2f, true, true, new Size(3270, 2084)))
            {
                Assert.Equal(1, r.Columns);
                Assert.Equal(760, r.Measure(Sections(1)).Width);
            }
        }

        [Fact]
        public void Desktop_Card_Stays_In_Its_Corner_When_Its_Size_Changes()
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                try
                {
                    using (var c = new DesktopCard())
                    {
                        var wa = Screen.PrimaryScreen.WorkingArea;
                        c.Render(Sections(1), "", 1f, 1.5f, true, null);
                        c.Render(Sections(1), "", 1f, 0.7f, true, null);
                        Assert.True(Native.GetWindowRect(c.Handle, out var r));
                        Assert.Equal(new Point(wa.Right - 24, wa.Bottom - 24), new Point(r.Right, r.Bottom));
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw error;
        }

        [Fact]
        public void Reopening_Restores_Lost_Topmost()
        {
            Exception error = null;
            var t = new Thread(() =>
            {
                try
                {
                    using (var p = new DetailPopup())
                    {
                        var anchor = new Rectangle(0, Screen.PrimaryScreen.WorkingArea.Bottom, 200, 40);
                        p.Show(Sections(1), "", 1f, true, anchor, false);
                        p.Hide();
                        Native.SetWindowPos(p.Handle, new IntPtr(-2), 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                        Assert.Equal(0u, Native.GetWindowLong(p.Handle, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST);
                        p.Show(Sections(1), "", 1f, true, anchor, false);
                        Assert.NotEqual(0u, Native.GetWindowLong(p.Handle, Native.GWL_EXSTYLE) & Native.WS_EX_TOPMOST);
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw error;
        }
    }
}
