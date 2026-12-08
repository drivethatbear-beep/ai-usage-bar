using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using AIUsageBar.Core;

namespace AIUsageBar.UI
{
    /// <summary>
    /// Design tokens from Daangn's SEED Design (@seed-design/css 3.2.0 base.css, light and dark palettes) and the
    /// shared ring, bar and chip helpers. Layers follow SEED: a grey basement (the card body) with white layers on
    /// it (the modules); the carrot orange is kept for selection and brand moments, never for body text.
    /// Service colours are the services' own and stay as they are.
    /// </summary>
    internal sealed class SeedStyle
    {
        public static readonly Color Claude = Color.FromArgb(0xD9, 0x77, 0x57);
        public static readonly Color Codex = Color.FromArgb(0x10, 0xA3, 0x7F);
        public static readonly Color OpenCode = Color.FromArgb(0xF2, 0x8C, 0x28);
        public static readonly Color Gemini = Color.FromArgb(0x47, 0x96, 0xE3);
        public static readonly Color Kimi = Color.FromArgb(0xE0, 0x4F, 0x8C);
        /// <summary>fg-informative (blue-700): the PC block.</summary>
        public static readonly Color Accent = Color.FromArgb(0x21, 0x7C, 0xF9);
        /// <summary>bg-brand-solid (carrot-600): switches, checks, brand dots. Not for text on white (2.9:1).</summary>
        public static readonly Color Brand = Color.FromArgb(0xFF, 0x66, 0x00);
        /// <summary>bg-brand-weak (carrot-100).</summary>
        public static readonly Color BrandWeak = Color.FromArgb(0xFF, 0xF2, 0xEC);
        /// <summary>bg-neutral-solid (gray-900): the default solid button.</summary>
        public static readonly Color NeutralSolid = Color.FromArgb(0x2A, 0x30, 0x38);

        // After the colour constants: static fields initialise in declaration order.
        private static readonly SeedStyle LightStyle = new SeedStyle(true);
        private static readonly SeedStyle DarkStyle = new SeedStyle(false);

        public static SeedStyle For(bool light) => light ? LightStyle : DarkStyle;

        private SeedStyle(bool light)
        {
            Light = light;
            Label = light ? Rgb(0x1A1C20) : Rgb(0xF3F4F5);            // fg-neutral
            Secondary = light ? Rgb(0x555D6D) : Rgb(0xDCDEE3);        // fg-neutral-muted
            Subtle = light ? Rgb(0x868B94) : Rgb(0xB0B3BA);           // fg-neutral-subtle
            Separator = light ? Rgb(0xDCDEE3) : Rgb(0x393D46);        // stroke-neutral-weak
            Track = light ? Rgb(0xEEEFF1) : Rgb(0x2B2E35);            // gray-300
            ModuleFill = light ? Rgb(0xFFFFFF) : Rgb(0x16171B);       // bg-layer-default
            AcrylicTint = light ? Alpha(0.88, 0xF3F4F5) : Alpha(0.88, 0x000000); // bg-layer-basement
            Warning = light ? Rgb(0x9B7821) : Rgb(0xCA901C);          // fg-warning
            Critical = light ? Rgb(0xFA342C) : Rgb(0xFF6E60);         // fg-critical
            PcAccent = Accent;
        }

        public bool Light { get; }
        public Color Label { get; }
        public Color Secondary { get; }
        public Color Subtle { get; }
        public Color Separator { get; }
        public Color Track { get; }
        public Color ModuleFill { get; }
        public Color AcrylicTint { get; }
        public Color Warning { get; }
        public Color Critical { get; }
        public Color PcAccent { get; }

        public Color ServiceColor(string tag)
        {
            switch (tag)
            {
                case "CL": return Claude;
                case "CX": return Codex;
                case "GK": return Label;
                case "OC": return OpenCode;
                case "GM": return Gemini;
                case "KM": return Kimi;
                case "PC": return PcAccent;
                default: return Label;
            }
        }

        public Color StateColor(Severity s, Color normal) =>
            s == Severity.Critical ? Critical : s == Severity.Low ? Warning : normal;

        private static Color Rgb(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
        private static Color Alpha(double a, int rgb) => Color.FromArgb((int)(a * 255 + 0.5), Color.FromArgb(rgb));

        // ---- Fonts ----
        private static readonly HashSet<string> Families = LoadFamilies();

        private static HashSet<string> LoadFamilies()
        {
            using (var fc = new InstalledFontCollection())
            {
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in fc.Families) set.Add(f.Name);
                return set;
            }
        }

        /// <summary>True when Pretendard (SEED's Windows font) is installed; otherwise Malgun Gothic is used.</summary>
        public static bool HasPretendard => Families.Contains("Pretendard");

        /// <summary>
        /// SEED type: Pretendard at weight 400, 500 or 700 (Latin and Hangul in one family), falling back to Malgun
        /// Gothic. Size in px.
        /// </summary>
        public static Font Font(float px, int weight = 400)
        {
            if (HasPretendard)
            {
                if (weight >= 700) return new Font("Pretendard", px, FontStyle.Bold, GraphicsUnit.Pixel);
                if (weight >= 500 && Families.Contains("Pretendard Medium")) return new Font("Pretendard Medium", px, GraphicsUnit.Pixel);
                return new Font("Pretendard", px, GraphicsUnit.Pixel);
            }
            return new Font("Malgun Gothic", px, weight >= 600 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        // ---- Drawing helpers ----

        /// <summary>Arc length in degrees for a remaining percentage, clamped to 0–360.</summary>
        public static float Sweep(double remaining) => (float)(Math.Max(0, Math.Min(100, remaining)) * 3.6);

        /// <summary>Progress-circle ring: full track circle, then the remaining arc clockwise from 12 o'clock.</summary>
        public static void Ring(Graphics g, RectangleF r, float stroke, double remaining, Color arc, Color track)
        {
            var inset = stroke / 2;
            var c = new RectangleF(r.X + inset, r.Y + inset, r.Width - stroke, r.Height - stroke);
            using (var p = new Pen(track, stroke))
                g.DrawEllipse(p, c);
            var sweep = Sweep(remaining);
            if (sweep <= 0) return;
            using (var p = new Pen(arc, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (sweep >= 360) g.DrawEllipse(p, c);
                else g.DrawArc(p, c, -90, sweep);
            }
        }

        /// <summary>Pill progress bar; the fill is never thinner than a dot so tiny values stay visible.</summary>
        public static void Bar(Graphics g, RectangleF r, double fraction, Color fill, Color track)
        {
            Paint.FillRounded(g, track, r, r.Height / 2);
            var f = Math.Max(0, Math.Min(1, fraction));
            if (f <= 0) return;
            Paint.FillRounded(g, fill, new RectangleF(r.X, r.Y, Math.Max(r.Height, (float)(r.Width * f)), r.Height), r.Height / 2);
        }

        /// <summary>Service chip (SEED r2 corner, 8 px at 26 px) with a centred white letter.</summary>
        public static void Chip(Graphics g, RectangleF r, Color fill, string letter, Font f)
        {
            Paint.FillRounded(g, fill, r, r.Height * 0.31f);
            var fg = fill.GetBrightness() > 0.6f ? Color.FromArgb(0x1A, 0x1C, 0x20) : Color.White;
            var size = Paint.Measure(letter, f);
            using (var b = new SolidBrush(fg))
                g.DrawString(letter, f, b, r.X + (r.Width - size.Width) / 2, r.Y + (r.Height - size.Height) / 2, Paint.Tight);
        }
    }
}
