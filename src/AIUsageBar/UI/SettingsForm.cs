using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;
using AIUsageBar.Providers;

namespace AIUsageBar.UI
{
    /// <summary>
    /// Settings in SEED Design style: white sections on the grey basement, list rows with switches, the services
    /// to show on the left (each with its colour) and the bar, desktop-card and general options on the right.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly NumericUpDown _refresh = new NumericUpDown { Minimum = Settings.MinRefreshSeconds, Maximum = 3600, Increment = 30 };
        private readonly NumericUpDown _budget = new NumericUpDown { Minimum = 0, Maximum = 100000, DecimalPlaces = 2, Increment = 5 };
        private readonly NumericUpDown _cardScale = new NumericUpDown { Minimum = 50, Maximum = 150, Increment = 10 };
        private readonly SeedSwitchRow _claude = new SeedSwitchRow("Claude", "5시간 · 주간 한도", SeedStyle.Claude);
        private readonly SeedSwitchRow _codex = new SeedSwitchRow("Codex", "주간 한도 · 크레딧", SeedStyle.Codex);
        private readonly SeedSwitchRow _grok = new SeedSwitchRow("Grok · Cursor", "통합 요금제는 한도 공유", SeedUi.Fg);
        private readonly SeedSwitchRow _gemini = new SeedSwitchRow("Gemini", "Antigravity 데스크톱 · agy CLI", SeedStyle.Gemini);
        private readonly SeedSwitchRow _kimi = new SeedSwitchRow("Kimi", "5시간 · 월간 한도", SeedStyle.Kimi);
        private readonly SeedSwitchRow _opencode = new SeedSwitchRow("OpenCode Go", "5시간 · 주간 · 월간 한도", SeedStyle.OpenCode);
        private readonly SeedSwitchRow _system = new SeedSwitchRow("PC 상태", "CPU · 메모리 · 그래픽카드 · 온도", SeedStyle.Accent);
        private readonly SeedSwitchRow _reset = new SeedSwitchRow("작업표시줄에 리셋 시각 표시", "공간이 모자라면 자동으로 숨김");
        private readonly SeedSwitchRow _pin = new SeedSwitchRow("상세 카드를 바탕화면에 띄워두기");
        private readonly SeedSwitchRow _pinTop = new SeedSwitchRow("바탕화면 카드를 항상 위에 표시");
        private readonly SeedSwitchRow _startup = new SeedSwitchRow("Windows 시작 시 실행");
        private readonly Label _kimiStatus = new Label { AutoSize = true, Font = SeedUi.Font(9f), ForeColor = SeedUi.FgMuted, Margin = new Padding(0, 2, 0, 0) };
        private readonly SeedButton _kimiButton = new SeedButton("로그인…", solid: false) { Margin = new Padding(8, 0, 16, 0) };
        private readonly Settings _orig;
        private readonly KimiAuth _kimiAuth;
        private CancellationTokenSource _kimiLogin;

        public Settings Result { get; private set; }

        /// <summary>The bar's own Kimi login was added or removed while the dialog was open.</summary>
        public bool KimiLoginChanged { get; private set; }

        public SettingsForm(Settings s, KimiAuth kimiAuth = null)
        {
            _orig = s;
            _kimiAuth = kimiAuth;
            Text = "AI Usage Bar 설정";
            Font = SeedUi.Font(10f);
            BackColor = SeedUi.Basement;
            // Sizes below are at 96 dpi; WinForms scales them (and the switch rows) to the display on load.
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            _refresh.Value = Math.Max(_refresh.Minimum, Math.Min(_refresh.Maximum, s.RefreshSeconds));
            _budget.Value = (decimal)Math.Min((double)_budget.Maximum, s.GrokWeeklyBudgetUsd);
            _cardScale.Value = (decimal)Math.Round(Math.Max(0.5, Math.Min(1.5, s.DesktopCardScale)) * 100);
            _claude.Checked = s.ShowClaude;
            _codex.Checked = s.ShowCodex;
            _grok.Checked = s.ShowGrok;
            _opencode.Checked = s.ShowOpenCode;
            _gemini.Checked = s.ShowGemini;
            _kimi.Checked = s.ShowKimi;
            _system.Checked = s.ShowSystem;
            _pin.Checked = s.PinCardOnDesktop;
            _pinTop.Checked = s.DesktopCardTopMost;
            _reset.Checked = s.ShowResetOnBar;
            _startup.Checked = Startup.IsEnabled();

            var services = Section("표시할 AI 서비스", "끈 서비스는 작업표시줄·카드에서 빠지고 조회도 멈춥니다",
                _claude, _codex, _grok, _gemini, _kimi, _opencode, _system);
            var bar = Section("작업표시줄", null, _reset, NumberRow("갱신 주기", "초 · 60~3600", _refresh));
            var card = Section("바탕화면 카드", null, _pin, _pinTop, NumberRow("크기", "% · 카드 위에서 Ctrl + 휠", _cardScale));
            var generalRows = _kimiAuth == null
                ? new Control[] { _startup, NumberRow("Grok 주간 예산", "$ · 구독 한도를 못 읽을 때만", _budget) }
                : new Control[] { _startup, NumberRow("Grok 주간 예산", "$ · 구독 한도를 못 읽을 때만", _budget), KimiLoginRow() };
            var general = Section("일반", null, generalRows);

            var left = Column(services);
            var right = Column(bar, card, general);
            var columns = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty, BackColor = SeedUi.Basement };
            columns.Controls.Add(left);
            columns.Controls.Add(right);

            var save = new SeedButton("저장", solid: true) { DialogResult = DialogResult.OK, Margin = new Padding(8, 0, 0, 0) };
            var cancel = new SeedButton("취소", solid: false) { DialogResult = DialogResult.Cancel, Margin = Padding.Empty };
            save.Size = save.GetPreferredSize(Size.Empty);
            cancel.Size = cancel.GetPreferredSize(Size.Empty);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, BackColor = SeedUi.Layer, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 8, 0, 0) };
            buttons.Controls.Add(save);
            buttons.Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;

            var root = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Margin = Padding.Empty, Padding = new Padding(0, 8, 0, 0), BackColor = SeedUi.Basement };
            root.Controls.Add(columns);
            root.Controls.Add(buttons);
            Controls.Add(root);

            save.Click += (o, e) => Result = BuildResult();
        }

        private Control KimiLoginRow()
        {
            _kimiButton.Click += OnKimiButton;
            FormClosed += (o, e) => _kimiLogin?.Cancel();
            ShowKimiState();
            _kimiButton.Size = _kimiButton.GetPreferredSize(Size.Empty);
            _kimiButton.Anchor = AnchorStyles.Right;

            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, BackColor = SeedUi.Layer, Margin = Padding.Empty, Padding = new Padding(0, 8, 0, 8) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(16, 0, 0, 0), BackColor = SeedUi.Layer };
            text.Controls.Add(new Label { Text = "Kimi 로그인", AutoSize = true, Font = SeedUi.Font(10.5f, 500), ForeColor = SeedUi.Fg, Margin = Padding.Empty });
            text.Controls.Add(_kimiStatus);
            row.Controls.Add(text, 0, 0);
            row.Controls.Add(_kimiButton, 1, 0);
            row.MinimumSize = new Size(SeedSwitchRow.LogicalWidth, 0);
            return row;
        }

        private void ShowKimiState()
        {
            if (_kimiAuth.HasLogin)
            {
                _kimiButton.Text = "로그아웃";
                _kimiStatus.Text = "바 전용 로그인됨 · Kimi Code를 꺼도 계속 갱신";
            }
            else
            {
                _kimiButton.Text = "로그인…";
                _kimiStatus.Text = "로그인하면 Kimi Code를 꺼도 계속 갱신";
            }
            _kimiButton.Invalidate();
        }

        private async void OnKimiButton(object sender, EventArgs e)
        {
            if (_kimiLogin != null)
            {
                _kimiLogin.Cancel();
                return;
            }
            if (_kimiAuth.HasLogin)
            {
                _kimiAuth.Clear();
                KimiLoginChanged = true;
                ShowKimiState();
                return;
            }

            var cts = _kimiLogin = new CancellationTokenSource();
            _kimiButton.Text = "취소";
            _kimiButton.Invalidate();
            _kimiStatus.Text = "Kimi에 연결하는 중…";
            try
            {
                var dc = await _kimiAuth.StartLoginAsync(cts.Token);
                _kimiStatus.Text = "브라우저에서 승인 · 코드 " + dc.UserCode;
                try { Process.Start(new ProcessStartInfo(dc.VerificationUri) { UseShellExecute = true }); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { }
                var done = await _kimiAuth.CompleteLoginAsync(dc, cts.Token);
                _kimiLogin = null;
                if (done) KimiLoginChanged = true;
                if (IsDisposed) return;
                ShowKimiState();
                if (!done) _kimiStatus.Text = "로그인하지 못했어요 · 다시 시도해 주세요";
            }
            catch (OperationCanceledException)
            {
                _kimiLogin = null;
                if (!IsDisposed) ShowKimiState();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is FormatException)
            {
                _kimiLogin = null;
                Program.Log(ex);
                if (IsDisposed) return;
                ShowKimiState();
                _kimiStatus.Text = "Kimi 연결 실패 · 인터넷을 확인해 주세요";
            }
        }

        /// <summary>A white SEED layer: bold header, optional muted note, then the rows.</summary>
        private static Control Section(string title, string note, params Control[] rows)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = SeedUi.Layer, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(0, 16, 0, 8) };
            p.Controls.Add(new Label { Text = title, AutoSize = true, Font = SeedUi.Font(12.5f, 700), ForeColor = SeedUi.Fg, Margin = new Padding(16, 0, 16, note == null ? 6 : 2) });
            if (note != null)
                p.Controls.Add(new Label { Text = note, AutoSize = true, Font = SeedUi.Font(9f), ForeColor = SeedUi.FgMuted, Margin = new Padding(16, 0, 16, 6) });
            foreach (var r in rows)
            {
                if (r is SeedSwitchRow sw) sw.Size = sw.GetPreferredSize(Size.Empty);
                p.Controls.Add(r);
            }
            return p;
        }

        private static Control Column(params Control[] sections)
        {
            var c = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = SeedUi.Basement, Margin = new Padding(0, 0, 8, 0) };
            c.Controls.AddRange(sections);
            return c;
        }

        /// <summary>A list row with a number box as its suffix.</summary>
        private static Control NumberRow(string title, string detail, NumericUpDown n)
        {
            n.Font = SeedUi.Font(10.5f, 500);
            n.BorderStyle = BorderStyle.FixedSingle;
            n.TextAlign = HorizontalAlignment.Right;
            n.Width = 96;
            n.Anchor = AnchorStyles.Right;
            n.Margin = new Padding(8, 0, 16, 0);
            var row = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, BackColor = SeedUi.Layer, Margin = Padding.Empty, Padding = new Padding(0, 8, 0, 8) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(16, 0, 0, 0), BackColor = SeedUi.Layer };
            text.Controls.Add(new Label { Text = title, AutoSize = true, Font = SeedUi.Font(10.5f, 500), ForeColor = SeedUi.Fg, Margin = Padding.Empty });
            text.Controls.Add(new Label { Text = detail, AutoSize = true, Font = SeedUi.Font(9f), ForeColor = SeedUi.FgMuted, Margin = new Padding(0, 2, 0, 0) });
            row.Controls.Add(text, 0, 0);
            row.Controls.Add(n, 1, 0);
            row.MinimumSize = new Size(SeedSwitchRow.LogicalWidth, 0);
            return row;
        }

        internal Settings BuildResult() => new Settings
        {
            RefreshSeconds = (int)_refresh.Value,
            GrokWeeklyBudgetUsd = (double)_budget.Value,
            ShowClaude = _claude.Checked,
            ShowCodex = _codex.Checked,
            ShowGrok = _grok.Checked,
            ShowOpenCode = _opencode.Checked,
            ShowGemini = _gemini.Checked,
            ShowKimi = _kimi.Checked,
            ShowSystem = _system.Checked,
            PinCardOnDesktop = _pin.Checked,
            DesktopCardTopMost = _pinTop.Checked,
            DesktopCardX = _orig.DesktopCardX, // position is set by dragging the card, not here
            DesktopCardY = _orig.DesktopCardY,
            DesktopCardScale = (double)_cardScale.Value / 100,
            RunAtStartup = _startup.Checked,
            ShowResetOnBar = _reset.Checked,
        };
    }
}
