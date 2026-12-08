using System;
using System.Collections.Generic;
using System.Globalization;

namespace AIUsageBar.Core
{
    /// <summary>
    /// Maps Antigravity's quota to a ServiceUsage. Models share two pools, the Gemini models and the other providers'
    /// models offered in Antigravity (Claude, GPT-OSS), and each pool has a weekly limit and a 5-hour limit.
    /// RetrieveUserQuotaSummary gives both limits per pool: "GEM"/"3P" weekly, "GEM5"/"3P5" 5-hour. GetUserStatus
    /// only gives each model's 5-hour quota, so on its own it yields "GEM5"/"3P5" (the tightest model per pool).
    /// The bar shows the Gemini weekly limit (the 5-hour one when that is all there is), the card every window.
    /// </summary>
    internal static class GeminiParser
    {
        public static ServiceUsage Parse(string json, DateTimeOffset now)
        {
            var root = Json.Parse(json);
            var u = new ServiceUsage
            {
                Service = "Gemini",
                Tag = "GM",
                Status = ServiceStatus.Ok,
                Plan = Json.Str(Json.Get(root, "userStatus.userTier.name")) ?? Json.Str(Json.Get(root, "userStatus.planStatus.planInfo.planName")),
                LastSuccess = now,
            };

            UsageWindow gemini = null, other = null;
            if (Json.Get(root, "userStatus.cascadeModelConfigData.clientModelConfigs") is List<object> models)
                foreach (var m in models)
                {
                    if (!(Json.Get(m, "quotaInfo") is Dictionary<string, object> quota)) continue;
                    // Protobuf JSON omits zero values: no fraction next to a quota means none is left.
                    var remaining = Math.Max(0, Math.Min(1, Json.Num(Json.Get(quota, "remainingFraction")) ?? 0));
                    var w = new UsageWindow { UsedPercent = (1 - remaining) * 100, ResetsAt = Time(Json.Str(Json.Get(quota, "resetTime"))) };
                    if (IsGemini(m)) gemini = Tighter(gemini, w, "GEM5");
                    else other = Tighter(other, w, "3P5");
                }
            if (gemini != null) u.Windows.Add(gemini);
            if (other != null) u.Windows.Add(other);
            return u;
        }

        /// <summary>
        /// The windows in RetrieveUserQuotaSummary, ordered Gemini weekly, Gemini 5-hour, Claude·GPT weekly, Claude·GPT
        /// 5-hour. Empty when the response has no bucket this app knows (an older Antigravity, a changed format).
        /// </summary>
        public static List<UsageWindow> ParseSummary(string json)
        {
            Dictionary<string, object> root;
            try { root = Json.Parse(json) as Dictionary<string, object>; }
            catch (FormatException) { return new List<UsageWindow>(); }
            return Json.Get(root, "response.groups") is List<object> groups
                ? ParseGroupWindows(groups, camelCase: true)
                : new List<UsageWindow>();
        }

        /// <summary>
        /// Maps <c>agy usage --json</c> (or <c>agy -p "/usage" --output-format json</c>) output to a ServiceUsage when
        /// the Antigravity desktop app is closed.
        /// </summary>
        public static ServiceUsage ParseCli(string json, DateTimeOffset now)
        {
            Dictionary<string, object> root;
            try { root = Json.Parse(json) as Dictionary<string, object>; }
            catch (FormatException) { return null; }
            if (root == null || Json.Str(Json.Get(root, "status")) != "SUCCESS") return null;
            if (!(Json.Get(root, "command.data.groups") is List<object> groups)) return null;
            var windows = ParseGroupWindows(groups, camelCase: false);
            if (windows.Count == 0) return null;
            return new ServiceUsage
            {
                Service = "Gemini",
                Tag = "GM",
                Status = ServiceStatus.Ok,
                Windows = windows,
                LastSuccess = now,
            };
        }

        private static List<UsageWindow> ParseGroupWindows(List<object> groups, bool camelCase)
        {
            var nameKey = camelCase ? "displayName" : "name";
            var idKey = camelCase ? "bucketId" : "id";
            var fracKey = camelCase ? "remainingFraction" : "remaining_fraction";
            var resetKey = camelCase ? "resetTime" : "reset_time";

            var found = new List<UsageWindow>();
            foreach (var g in groups)
            {
                if (!(Json.Get(g, "buckets") is List<object> buckets)) continue;
                var groupName = Json.Str(Json.Get(g, nameKey)) ?? "";
                foreach (var b in buckets)
                {
                    var id = Json.Str(Json.Get(b, idKey)) ?? "";
                    var gemini = id.StartsWith("gemini", StringComparison.OrdinalIgnoreCase) ||
                                 groupName.StartsWith("Gemini", StringComparison.OrdinalIgnoreCase);
                    string label;
                    switch (Json.Str(Json.Get(b, "window")))
                    {
                        case "weekly": label = gemini ? "GEM" : "3P"; break;
                        case "5h": label = gemini ? "GEM5" : "3P5"; break;
                        default: continue;
                    }
                    if (found.Exists(w => w.Label == label)) continue;
                    // Protobuf JSON omits zero values: no fraction means none is left.
                    var remaining = Math.Max(0, Math.Min(1, Json.Num(Json.Get(b, fracKey)) ?? 0));
                    found.Add(new UsageWindow { Label = label, UsedPercent = (1 - remaining) * 100, ResetsAt = Time(Json.Str(Json.Get(b, resetKey))) });
                }
            }
            found.Sort((a, b) => Order(a.Label).CompareTo(Order(b.Label)));
            return found;
        }

        private static int Order(string label) => Array.IndexOf(new[] { "GEM", "GEM5", "3P", "3P5" }, label);

        private static DateTimeOffset? Time(string text) =>
            text != null && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var r) && r > DateTimeOffset.FromUnixTimeSeconds(0)
                ? r
                : (DateTimeOffset?)null;

        private static bool IsGemini(object model)
        {
            var id = Json.Str(Json.Get(model, "modelId")) ?? "";
            var label = Json.Str(Json.Get(model, "label")) ?? "";
            return id.StartsWith("gemini", StringComparison.OrdinalIgnoreCase) || label.StartsWith("Gemini", StringComparison.OrdinalIgnoreCase);
        }

        private static UsageWindow Tighter(UsageWindow current, UsageWindow candidate, string label)
        {
            candidate.Label = label;
            return current == null || candidate.UsedPercent > current.UsedPercent ? candidate : current;
        }
    }
}
