using System;

namespace AIUsageBar.UI
{
    internal struct BarFit : IEquatable<BarFit>
    {
        public readonly int Level;
        public readonly bool Reset;
        public readonly bool Names;
        /// <summary>Every window's number; false shows only the tightest one per service.</summary>
        public readonly bool AllWindows;
        /// <summary>With <see cref="Reset"/>: the reset time under the numbers (two rows) instead of after them.</summary>
        public readonly bool ResetBelow;

        public BarFit(int level, bool reset, bool names, bool allWindows = true, bool resetBelow = false)
        {
            Level = level;
            Reset = reset;
            Names = names;
            AllWindows = allWindows;
            ResetBelow = reset && resetBelow;
        }

        public bool Equals(BarFit o) => Level == o.Level && Reset == o.Reset && Names == o.Names && AllWindows == o.AllWindows && ResetBelow == o.ResetBelow;
        public override bool Equals(object obj) => obj is BarFit f && Equals(f);
        public override int GetHashCode() => (Level * 16) + (ResetBelow ? 8 : 0) + (AllWindows ? 4 : 0) + (Reset ? 2 : 0) + (Names ? 1 : 0);
        public override string ToString() => $"L{Level} reset={Reset} below={ResetBelow} names={Names} all={AllWindows}";
    }

    internal static class BarLayout
    {
        /// <summary>
        /// Picks the layout that fits <paramref name="maxWidth"/> at the largest size: at each size level from
        /// <paramref name="baseLevel"/> down to <paramref name="minLevel"/> (100 %) it tries everything, then without
        /// service names, then with the reset time under the numbers (two rows, no extra column), then that with one
        /// number per service (the tightest window, as the ring shows), then without the reset; only when nothing fits
        /// at 100 % does it go smaller. Readable text wins over extras (the card shows names, resets and every window
        /// anyway).
        /// </summary>
        public static BarFit Fit(int baseLevel, bool wantReset, Func<int, bool, bool, bool, bool, int> widthOf, int maxWidth, int minLevel)
        {
            var floor = Math.Min(baseLevel, minLevel);
            var options = wantReset
                ? new[]
                {
                    (true, true, true, false), (true, false, true, false), (true, false, true, true), (true, false, false, true),
                    (false, false, true, false), (false, false, false, false),
                }
                : new[] { (false, true, true, false), (false, false, true, false), (false, false, false, false) };
            for (var level = baseLevel; level >= floor; level--)
                foreach (var (reset, names, all, below) in options)
                    if (widthOf(level, reset, names, all, below) <= maxWidth) return new BarFit(level, reset, names, all, below);
            for (var level = floor - 1; level >= 1; level--)
                if (widthOf(level, false, false, false, false) <= maxWidth) return new BarFit(level, false, false, false);
            return new BarFit(1, false, false, false);
        }
    }
}
