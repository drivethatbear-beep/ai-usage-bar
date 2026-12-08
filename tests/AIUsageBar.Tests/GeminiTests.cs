using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Threading;
using System.Threading.Tasks;
using AIUsageBar.Core;
using AIUsageBar.Providers;
using AIUsageBar.UI;
using Xunit;

namespace AIUsageBar.Tests
{
    public class GeminiTests
    {
        private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-12T01:00:00Z");

        [Fact]
        public void Parse_Groups_Gemini_Models_And_Other_Models()
        {
            var u = GeminiParser.Parse(Samples.Read("gemini_status.json"), Now);
            Assert.Equal("GM", u.Tag);
            Assert.Equal(ServiceStatus.Ok, u.Status);
            Assert.Equal("Google AI Pro", u.Plan);
            Assert.Equal(2, u.Windows.Count);

            // The user status only has 5-hour quotas.
            var gem = u.Windows[0];
            Assert.Equal("GEM5", gem.Label);
            Assert.Equal(58, gem.UsedPercent, 1); // the tightest Gemini model: 42 % left
            Assert.Equal(DateTimeOffset.Parse("2026-10-12T05:29:18Z"), gem.ResetsAt);

            var other = u.Windows[1];
            Assert.Equal("3P5", other.Label);
            Assert.Equal(25, other.UsedPercent, 1);
            Assert.Equal(DateTimeOffset.Parse("2026-10-12T05:40:27Z"), other.ResetsAt);
        }

        [Fact]
        public void Summary_Gives_Weekly_And_Five_Hour_Limits_Per_Pool()
        {
            var w = GeminiParser.ParseSummary(Samples.Read("gemini_quota_summary.json"));
            Assert.Equal(new[] { "GEM", "GEM5", "3P", "3P5" }, w.Select(x => x.Label));
            Assert.Equal(30, w[0].UsedPercent, 1);
            Assert.Equal(DateTimeOffset.Parse("2026-10-18T02:23:49Z"), w[0].ResetsAt);
            Assert.Equal(58, w[1].UsedPercent, 1);
            Assert.Equal(100, w[2].UsedPercent, 1); // no fraction: used up
            Assert.Equal(0, w[3].UsedPercent, 1);

            Assert.Empty(GeminiParser.ParseSummary("{}"));
            Assert.Empty(GeminiParser.ParseSummary("{\"response\":{\"groups\":[{\"buckets\":[{\"bucketId\":\"x\",\"window\":\"daily\"}]}]}}"));
        }

        [Fact]
        public void Bar_Shows_The_Gemini_Weekly_Limit()
        {
            var u = new ServiceUsage { Tag = "GM", Windows = GeminiParser.ParseSummary(Samples.Read("gemini_quota_summary.json")) };
            var bar = BarRenderer.BarWindows(u);
            Assert.Single(bar);
            Assert.Equal("GEM", bar[0].Label);
            Assert.Equal(new[] { "Gemini 주간", "Gemini 5시간", "Claude·GPT 주간", "Claude·GPT 5시간" },
                CardContent.Build(new[] { u }, Now)[0].Rows.Select(r => r.Window));

            // No weekly figure (older Antigravity): the Gemini 5-hour quota.
            var status = GeminiParser.Parse(Samples.Read("gemini_status.json"), Now);
            Assert.Equal(new[] { "GEM5" }, BarRenderer.BarWindows(status).Select(x => x.Label));
            Assert.Equal(new[] { "Gemini 5시간", "Claude·GPT 5시간" }, CardContent.Build(new[] { status }, Now)[0].Rows.Select(r => r.Window));

            // Only the Claude·GPT pool reported: the bar still shows what there is.
            var thirdOnly = new ServiceUsage { Tag = "GM" };
            thirdOnly.Windows.Add(new UsageWindow { Label = "3P" });
            Assert.Equal(new[] { "3P" }, BarRenderer.BarWindows(thirdOnly).Select(w => w.Label));

            var claude = new ServiceUsage { Tag = "CL" };
            claude.Windows.Add(new UsageWindow { Label = "5H" });
            claude.Windows.Add(new UsageWindow { Label = "WK" });
            claude.Windows.Add(new UsageWindow { Label = "X" });
            Assert.Equal(new[] { "5H", "WK" }, BarRenderer.BarWindows(claude).Select(w => w.Label));
        }

        [Fact]
        public void Missing_Remaining_Fraction_Means_Used_Up()
        {
            // Protobuf JSON drops zero values: a quota with only a reset time has nothing left.
            var json = "{\"userStatus\":{\"cascadeModelConfigData\":{\"clientModelConfigs\":[" +
                       "{\"modelId\":\"gemini-3.8-flash-high\",\"quotaInfo\":{\"resetTime\":\"2026-10-12T05:29:18Z\"}}]}}}";
            var u = GeminiParser.Parse(json, Now);
            Assert.Single(u.Windows);
            Assert.Equal(100, u.Windows[0].UsedPercent, 1);
        }

        [Fact]
        public void Models_Without_Quota_Are_Ignored()
        {
            var json = "{\"userStatus\":{\"cascadeModelConfigData\":{\"clientModelConfigs\":[{\"modelId\":\"gemini-x\"}]}}}";
            Assert.Empty(GeminiParser.Parse(json, Now).Windows);
        }

        [Fact]
        public void Command_Line_Gives_Csrf_Token_Only_For_Antigravity()
        {
            const string exe = @"C:\Users\u\AppData\Local\Programs\antigravity\resources\bin\language_server.exe";
            var cmd = exe + " --standalone --override_ide_name antigravity --https_server_port 0 --csrf_token 1234-abcd --app_data_dir antigravity";
            Assert.Equal("1234-abcd", AntigravityServer.CsrfFrom(exe, cmd));
            Assert.Null(AntigravityServer.CsrfFrom(@"C:\Other\language_server.exe", cmd.Replace(exe, @"C:\Other\language_server.exe")));
            Assert.Null(AntigravityServer.CsrfFrom(exe, exe + " --override_ide_name windsurf --csrf_token x"));
            Assert.Null(AntigravityServer.CsrfFrom(exe, exe + " --override_ide_name antigravity"));
        }

        [Fact]
        public void Daemon_Hub_File_Gives_Endpoint_Only_For_Matching_Pid_And_Listening_Port()
        {
            const string exe = @"C:\Users\u\AppData\Local\Programs\antigravity\resources\bin\language_server.exe";
            var hubCmd = exe + " --standalone --override_ide_name antigravity --subclient_type hub --override_ide_version 2.38.0 --https_server_port 0 --app_data_dir antigravity --read_host_bridge_token_from_stdin";
            Assert.True(AntigravityServer.IsAntigravityProcess(exe, hubCmd));
            Assert.False(AntigravityServer.IsAntigravityProcess(@"C:\Other\language_server.exe", hubCmd));
            Assert.False(AntigravityServer.IsAntigravityProcess(exe, exe + " --override_ide_name windsurf"));
            Assert.Equal("antigravity", AntigravityServer.AppDataNameFrom(hubCmd));

            using (var d = new TempDir())
            {
                d.Write("hub_51111.json", "{\"pid\":999,\"httpsPort\":51110,\"httpPort\":51111,\"csrfToken\":\"stale-tok\"}");
                d.Write("hub_58734.json", "{\"pid\":4242,\"httpsPort\":58733,\"httpPort\":58734,\"csrfToken\":\"live-tok\"}");

                var ep = AntigravityServer.EndpointFromDaemon(4242, new[] { 58733, 58734, 63612 }, d.Path);
                Assert.NotNull(ep);
                Assert.Equal("live-tok", ep.Csrf);
                Assert.Equal(new[] { 58733, 63612 }, ep.Ports);

                // Wrong PID or unverified listening ports never receive the token.
                Assert.Null(AntigravityServer.EndpointFromDaemon(1234, new[] { 58733, 58734 }, d.Path));
                Assert.Null(AntigravityServer.EndpointFromDaemon(4242, new[] { 58734 }, d.Path));
            }
        }

        [Fact]
        public void ParseCli_Maps_Agy_Usage_Json_And_Ignores_Unix_Epoch_Reset()
        {
            var cliJson = "{\"status\":\"SUCCESS\",\"command\":{\"name\":\"usage\",\"data\":{\"groups\":[" +
                "{\"name\":\"Gemini Models\",\"buckets\":[" +
                "{\"id\":\"gemini-weekly\",\"window\":\"weekly\",\"remaining_fraction\":0.95,\"reset_time\":\"2026-10-18T01:24:33Z\"}," +
                "{\"id\":\"gemini-5h\",\"window\":\"5h\",\"remaining_fraction\":0.80,\"reset_time\":\"2026-10-12T04:38:27Z\"}]}," +
                "{\"name\":\"Claude and GPT models\",\"buckets\":[" +
                "{\"id\":\"3p-weekly\",\"window\":\"weekly\",\"remaining_fraction\":0.90,\"reset_time\":\"2026-10-19T01:29:48Z\"}," +
                "{\"id\":\"3p-5h\",\"window\":\"5h\",\"remaining_fraction\":0.40,\"reset_time\":\"1970-01-01T00:00:00Z\"}]}]}}}";

            var u = GeminiParser.ParseCli(cliJson, Now);
            Assert.NotNull(u);
            Assert.Equal("GM", u.Tag);
            Assert.Equal(ServiceStatus.Ok, u.Status);
            Assert.Equal(new[] { "GEM", "GEM5", "3P", "3P5" }, u.Windows.Select(w => w.Label));
            Assert.Equal(5, u.Windows[0].UsedPercent, 1);
            Assert.Equal(20, u.Windows[1].UsedPercent, 1);
            Assert.Equal(10, u.Windows[2].UsedPercent, 1);
            Assert.Equal(60, u.Windows[3].UsedPercent, 1);
            Assert.Null(u.Windows[3].ResetsAt);
            Assert.Equal(40, u.Windows[3].RemainingAt(Now), 1);

            Assert.Null(GeminiParser.ParseCli("{\"status\":\"ERROR\"}", Now));
            Assert.Null(GeminiParser.ParseCli("not json", Now));
        }

        [Fact]
        public async Task Fetch_Falls_Back_To_Agy_Cli_When_Desktop_Server_Not_Running_And_Keeps_Plan()
        {
            var calls = 0;
            var cliJson = "{\"status\":\"SUCCESS\",\"command\":{\"name\":\"usage\",\"data\":{\"groups\":[" +
                "{\"name\":\"Gemini Models\",\"buckets\":[{\"id\":\"gemini-weekly\",\"window\":\"weekly\",\"remaining_fraction\":0.74,\"reset_time\":\"2026-10-18T05:00:00Z\"}]}]}}}";
            var serverUp = true;
            var h = new FakeHandler(req => req.RequestUri.AbsolutePath.EndsWith("/GetUserStatus")
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Samples.Read("gemini_status.json")) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
            var p = new GeminiProvider(
                () => serverUp ? new AntigravityServer.Endpoint("tok", new[] { 2222 }) : null,
                () => true,
                h,
                _ => { calls++; return Task.FromResult(cliJson); });

            var fromDesktop = await p.FetchAsync(CancellationToken.None);
            Assert.Equal("Google AI Pro", fromDesktop.Plan);
            Assert.Equal(0, calls);

            serverUp = false;
            var firstCli = await p.FetchAsync(CancellationToken.None);
            var secondCli = await p.FetchAsync(CancellationToken.None);

            Assert.Equal(ServiceStatus.Ok, firstCli.Status);
            Assert.Equal("Google AI Pro", firstCli.Plan);
            Assert.Equal("GEM", firstCli.Windows.Single().Label);
            Assert.Equal(26, firstCli.Windows.Single().UsedPercent, 1);
            Assert.Equal(ServiceStatus.Ok, secondCli.Status);
            Assert.Equal(1, calls); // cached within CLI interval
        }

        [Fact]
        public void Self_Signed_Certificate_Accepted_Only_On_Loopback()
        {
            Assert.True(GeminiProvider.CertificateOk(new Uri("https://127.0.0.1:56730/x"), SslPolicyErrors.RemoteCertificateChainErrors));
            Assert.False(GeminiProvider.CertificateOk(new Uri("https://example.com/x"), SslPolicyErrors.RemoteCertificateChainErrors));
            Assert.True(GeminiProvider.CertificateOk(new Uri("https://example.com/x"), SslPolicyErrors.None));
            using (var h = GeminiProvider.CreateHandler()) Assert.False(h.AllowAutoRedirect);
        }

        [Fact]
        public async Task Fetch_Asks_The_Local_Server_With_Its_Csrf_Token()
        {
            var h = new FakeHandler(req => req.RequestUri.Port != 2222
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Samples.Read(req.RequestUri.AbsolutePath.EndsWith("/GetUserStatus") ? "gemini_status.json" : "gemini_quota_summary.json")),
                });
            var p = new GeminiProvider(() => new AntigravityServer.Endpoint("tok-1", new[] { 1111, 2222 }), () => true, h);
            var u = await p.FetchAsync(CancellationToken.None);

            Assert.Equal(ServiceStatus.Ok, u.Status);
            Assert.Equal("Google AI Pro", u.Plan);
            Assert.Equal(new[] { "GEM", "GEM5", "3P", "3P5" }, u.Windows.Select(w => w.Label));
            Assert.Equal(new[]
            {
                "https://127.0.0.1:1111/exa.language_server_pb.LanguageServerService/GetUserStatus",
                "https://127.0.0.1:2222/exa.language_server_pb.LanguageServerService/GetUserStatus",
                "https://127.0.0.1:2222/exa.language_server_pb.LanguageServerService/RetrieveUserQuotaSummary",
            }, h.Requests.Select(r => r.RequestUri.ToString()));
            Assert.All(h.Requests, r =>
            {
                Assert.Equal(HttpMethod.Post, r.Method);
                Assert.Equal("tok-1", r.Headers.GetValues("X-Codeium-Csrf-Token").Single());
            });
        }

        [Fact]
        public async Task Without_A_Quota_Summary_The_Five_Hour_Quota_Stays()
        {
            var h = new FakeHandler(req => req.RequestUri.AbsolutePath.EndsWith("/GetUserStatus")
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Samples.Read("gemini_status.json")) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
            var u = await new GeminiProvider(() => new AntigravityServer.Endpoint("t", new[] { 2222 }), () => true, h).FetchAsync(CancellationToken.None);
            Assert.Equal(ServiceStatus.Ok, u.Status);
            Assert.Equal(new[] { "GEM5", "3P5" }, u.Windows.Select(w => w.Label));
        }

        [Fact]
        public async Task Closed_App_Is_Not_Running_And_Missing_App_Is_Not_Installed()
        {
            var h = FakeHandler.Status(HttpStatusCode.OK);
            var closed = await new GeminiProvider(() => null, () => true, h).FetchAsync(CancellationToken.None);
            Assert.Equal(ServiceStatus.Error, closed.Status);
            Assert.Equal("NOT RUNNING", closed.Error);
            var missing = await new GeminiProvider(() => null, () => false, h).FetchAsync(CancellationToken.None);
            Assert.Equal(ServiceStatus.NotInstalled, missing.Status);
            Assert.Empty(h.Requests);
        }

        [Fact]
        public void Card_Names_The_Windows_And_Explains_A_Closed_App()
        {
            Assert.Equal("Gemini", CardContent.NameFor("GM"));
            Assert.Equal("Gemini 주간", CardContent.WindowName("GEM"));
            Assert.Equal("Gemini 5시간", CardContent.WindowName("GEM5"));
            Assert.Equal("Claude·GPT 주간", CardContent.WindowName("3P"));
            Assert.Equal("Claude·GPT 5시간", CardContent.WindowName("3P5"));
            var s = CardContent.Build(new[] { new ServiceUsage { Tag = "GM", Status = ServiceStatus.Error, Error = "NOT RUNNING" } }, Now)[0];
            Assert.Equal("Antigravity를 켜면 갱신돼요", s.Notice);
        }
    }
}
