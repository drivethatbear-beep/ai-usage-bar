using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AIUsageBar.UI
{
    /// <summary>SEED light tokens for the settings window and menus (they follow SEED's light-only default).</summary>
    internal static class SeedUi
    {
        public static readonly Color Layer = Color.White;                          // bg-layer-default
        public static readonly Color Basement = Color.FromArgb(0xF3, 0xF4, 0xF5);  // bg-layer-basement
        public static readonly Color Pressed = Color.FromArgb(0xF7, 0xF8, 0xF9);   // bg-neutral-muted
        public static readonly Color Fg = Color.FromArgb(0x1A, 0x1C, 0x20);        // fg-neutral
        public static readonly Color FgMuted = Color.FromArgb(0x55, 0x5D, 0x6D);   // fg-neutral-muted
        public static readonly Color Stroke = Color.FromArgb(0xDC, 0xDE, 0xE3);    // stroke-neutral-weak
        public static readonly Color SwitchOff = Color.FromArgb(0xD1, 0xD3, 0xD8); // gray-500

        /// <summary>Pretendard (or Malgun Gothic) in points, so WinForms scales it with the display.</summary>
        public static Font Font(float pt, int weight = 400)
        {
            using (var px = SeedStyle.Font(pt * 96f / 72f, weight))
                return new Font(px.FontFamily, pt, px.Style, GraphicsUnit.Point);
        }

        public static GraphicsPath Pill(RectangleF r) => Paint.Rounded(r, r.Height / 2);

        /// <summary>Paint.Rounded, reachable from controls (where Paint is the Control event).</summary>
        public static GraphicsPath Rounded(RectangleF r, float radius) => Paint.Rounded(r, radius);
    }

    /// <summary>
    /// A SEED list row with a switch: optional colour dot (prefix), title and detail (content), switch (suffix).
    /// It is a CheckBox, so clicks anywhere on the row, Space and screen readers work as before.
    /// </summary>
    internal sealed class SeedSwitchRow : CheckBox
    {
        private readonly Font _detailFont = SeedUi.Font(9f);
        private bool _hover;

        public SeedSwitchRow(string title, string detail = null, Color? dot = null)
        {
            Text = title;
            Detail = detail;
            Dot = dot;
            Font = SeedUi.Font(10.5f, 500);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Margin = Padding.Empty;
            AutoSize = false;
        }

        public string Detail { get; }
        public Color? Dot { get; }

        private float K => DeviceDpi / 96f;

        /// <summary>Row width at 96 dpi; the settings window scales it with the display.</summary>
        public const int LogicalWidth = 320;

        /// <summary>Size at 96 dpi (the form's auto-scaling takes it to the display).</summary>
        public override Size GetPreferredSize(Size proposed) => new Size(LogicalWidth, Detail == null ? 48 : 60);

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var k = K;
            g.Clear(_hover ? SeedUi.Pressed : SeedUi.Layer);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var x = 16 * k;
            if (Dot.HasValue)
            {
                using (var b = new SolidBrush(Dot.Value)) g.FillEllipse(b, x, Height / 2f - 5 * k, 10 * k, 10 * k);
                x += 22 * k;
            }

            var sw = new RectangleF(Width - 16 * k - 44 * k, Height / 2f - 13 * k, 44 * k, 26 * k);
            var textW = sw.X - 12 * k - x;
            var title = g.MeasureString(Text, Font);
            var detail = Detail == null ? SizeF.Empty : g.MeasureString(Detail, _detailFont);
            var y = (Height - title.Height - detail.Height - (Detail == null ? 0 : 2 * k)) / 2;
            using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                using (var b = new SolidBrush(Enabled ? SeedUi.Fg : SeedUi.SwitchOff))
                    g.DrawString(Text, Font, b, new RectangleF(x, y, textW, title.Height), fmt);
                if (Detail != null)
                    using (var b = new SolidBrush(SeedUi.FgMuted))
                        g.DrawString(Detail, _detailFont, b, new RectangleF(x, y + title.Height + 2 * k, textW, detail.Height), fmt);
            }

            // Switch: carrot track when on (bg-brand-solid), grey when off, white thumb with SEED shadow s1.
            using (var track = SeedUi.Pill(sw))
            using (var b = new SolidBrush(Checked ? SeedStyle.Brand : SeedUi.SwitchOff))
                g.FillPath(b, track);
            var d = sw.Height - 6 * k;
            var thumb = new RectangleF(Checked ? sw.Right - 3 * k - d : sw.X + 3 * k, sw.Y + 3 * k, d, d);
            using (var shadow = new SolidBrush(Color.FromArgb(24, 0, 0, 0)))
                g.FillEllipse(shadow, thumb.X, thumb.Y + 1 * k, d, d);
            g.FillEllipse(Brushes.White, thumb);

            if (Focused && ShowFocusCues)
                using (var p = new Pen(SeedStyle.NeutralSolid, 2 * k))
                using (var path = SeedUi.Rounded(new RectangleF(2 * k, 2 * k, Width - 4 * k, Height - 4 * k), 8 * k))
                    g.DrawPath(p, path);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _detailFont.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>SEED ActionButton, medium: neutralSolid (primary) or neutralWeak (secondary).</summary>
    internal sealed class SeedButton : Button
    {
        private readonly bool _solid;
        private bool _hover, _down;

        public SeedButton(string text, bool solid)
        {
            Text = text;
            _solid = solid;
            Font = SeedUi.Font(10.5f, 700);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            AutoSize = false;
        }

        private float K => DeviceDpi / 96f;

        /// <summary>Size at 96 dpi (the form's auto-scaling takes it to the display).</summary>
        public override Size GetPreferredSize(Size proposed)
        {
            var w = TextRenderer.MeasureText(Text, Font).Width / K;
            return new Size(Math.Max(96, (int)w + 40), 44);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var k = K;
            g.Clear(Parent?.BackColor ?? SeedUi.Layer);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Color fill, fg;
            if (_solid)
            {
                fill = _down ? Color.FromArgb(0x1A, 0x1C, 0x20) : _hover ? Color.FromArgb(0x3D, 0x44, 0x4F) : SeedStyle.NeutralSolid;
                fg = Color.White;
            }
            else
            {
                fill = _down ? Color.FromArgb(0xDC, 0xDE, 0xE3) : _hover ? Color.FromArgb(0xEE, 0xEF, 0xF1) : SeedUi.Basement;
                fg = SeedUi.Fg;
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = SeedUi.Rounded(r, 10 * k))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), fg, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(_solid ? SeedStyle.Brand : SeedStyle.NeutralSolid, 2 * k))
                using (var path = SeedUi.Rounded(new RectangleF(1 * k, 1 * k, Width - 2 * k, Height - 2 * k), 10 * k))
                    g.DrawPath(p, path);
        }
    }

    /// <summary>SEED look for the right-click menus: white layer, grey pressed row, carrot check.</summary>
    internal sealed class SeedMenuRenderer : ToolStripProfessionalRenderer
    {
        public SeedMenuRenderer() : base(new Colors()) { RoundedEdges = false; }

        /// <summary>Applies the SEED font, row height and renderer to a menu and its submenus.</summary>
        public static void Apply(ToolStripDropDown menu)
        {
            menu.Renderer = new SeedMenuRenderer();
            menu.Font = SeedUi.Font(10f, 500);
            menu.Padding = new Padding(4, 6, 4, 6);
            menu.Opened += (s, e) => Native.RoundSmallCorners(menu.Handle);
            foreach (ToolStripItem i in menu.Items)
            {
                if (!(i is ToolStripMenuItem mi)) continue;
                mi.Padding = new Padding(2, 7, 2, 7);
                if (mi.HasDropDownItems) Apply(mi.DropDown);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? SeedUi.Fg : SeedUi.FgMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            var r = e.ImageRectangle;
            var s = Math.Min(r.Width, r.Height);
            var box = new RectangleF(r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f, s, s);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(SeedStyle.Brand))
            using (var path = SeedUi.Rounded(box, s * 0.3f))
                g.FillPath(b, path);
            using (var p = new Pen(Color.White, Math.Max(1.5f, s / 8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[]
                {
                    new PointF(box.X + s * 0.27f, box.Y + s * 0.52f),
                    new PointF(box.X + s * 0.44f, box.Y + s * 0.68f),
                    new PointF(box.X + s * 0.74f, box.Y + s * 0.34f),
                });
        }

        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => SeedUi.Layer;
            public override Color ImageMarginGradientBegin => SeedUi.Layer;
            public override Color ImageMarginGradientMiddle => SeedUi.Layer;
            public override Color ImageMarginGradientEnd => SeedUi.Layer;
            public override Color MenuBorder => SeedUi.Stroke;
            public override Color MenuItemBorder => SeedUi.Basement;
            public override Color MenuItemSelected => SeedUi.Basement;
            public override Color MenuItemSelectedGradientBegin => SeedUi.Basement;
            public override Color MenuItemSelectedGradientEnd => SeedUi.Basement;
            public override Color MenuItemPressedGradientBegin => SeedUi.Basement;
            public override Color MenuItemPressedGradientEnd => SeedUi.Basement;
            public override Color SeparatorDark => Color.FromArgb(0xEE, 0xEF, 0xF1);
            public override Color SeparatorLight => SeedUi.Layer;
            public override Color CheckBackground => SeedUi.Layer;
            public override Color CheckSelectedBackground => SeedUi.Basement;
            public override Color CheckPressedBackground => SeedUi.Basement;
        }
    }
}
