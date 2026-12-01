using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class CodexUsagePanel : UserControl
{
    internal static readonly Color Surface = Color.FromArgb(23, 34, 48);
    internal static readonly Color Ink = Color.FromArgb(232, 239, 246);
    internal static readonly Color Muted = Color.FromArgb(167, 188, 209);
    private readonly Panel content = new Panel();
    private readonly Label title = new Label { Text = "Codex 用量", TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label status = new Label { AutoEllipsis = true, ForeColor = Muted };
    private readonly Button detailsButton = new Button();
    private readonly Button refreshButton = new Button { Text = "刷新" };
    private readonly CodexOverview overview = new CodexOverview();
    private readonly CodexOverview workspaceOverview;
    private readonly Label personalHeading;
    private readonly Label workspaceHeading;
    private readonly bool dual;
    private readonly ListView details = new ListView
    {
        AccessibleName = "Codex 用量详情",
        View = View.Details,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
        ShowGroups = false,
        FullRowSelect = true,
        MultiSelect = false,
        BackColor = Surface,
        ForeColor = Ink,
        BorderStyle = BorderStyle.FixedSingle
    };
    private CodexDisplayUsage snapshot;
    private bool showingDetails;

    public event EventHandler RefreshRequested;

    public CodexUsagePanel(bool showDetails, bool dual)
    {
        this.dual = dual;
        BackColor = Color.FromArgb(16, 22, 28);
        ForeColor = Ink;
        Font = new Font("Microsoft YaHei UI", 12F);
        title.Font = new Font("Microsoft YaHei UI", 27F, FontStyle.Bold);
        details.Columns.Add("用量项目");
        details.Columns.Add(dual ? "已用" : "已用 / 统计值");
        details.Columns.Add("剩余");
        details.Columns.Add("重置时间");
        foreach (var button in new[] { detailsButton, refreshButton })
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Color.FromArgb(32, 48, 66);
            button.FlatAppearance.BorderColor = Color.FromArgb(70, 95, 119);
        }

        detailsButton.Click += delegate { SetView(!showingDetails); };
        refreshButton.Click += delegate
        {
            var refresh = RefreshRequested;
            if (refresh != null)
                refresh(this, EventArgs.Empty);
        };
        content.Controls.AddRange(new Control[] { title, status, detailsButton, refreshButton, overview, details });
        if (dual)
        {
            title.Text = "Codex 双额度";
            personalHeading = new Label { Text = CodexAccounts.Label(CodexAccountScope.Personal), ForeColor = Ink };
            workspaceHeading = new Label { Text = CodexAccounts.Label(CodexAccountScope.Workspace), ForeColor = Ink };
            overview.AccessibleName = "个人账号额度";
            workspaceOverview = new CodexOverview { AccessibleName = "工作空间额度" };
            content.Controls.AddRange(new Control[] { personalHeading, workspaceHeading, workspaceOverview });
        }
        Controls.Add(content);
        Resize += delegate { Arrange(); };
        Arrange();
        SetView(showDetails);
        SetUsage(null, true, null);
    }

    private void Arrange()
    {
        int width = Math.Min(1120, Math.Max(0, Width - Math.Min(96, Width / 12)));
        int height = Math.Min(showingDetails ? 640 : dual ? 448 : 408, Math.Max(0, Height - Math.Min(72, Height / 12)));
        content.Bounds = new Rectangle((Width - width) / 2, (Height - height) / 2, width, height);
        int buttonWidth = Math.Min(128, width / 4);
        refreshButton.Bounds = new Rectangle(width - buttonWidth, 6, buttonWidth, 44);
        detailsButton.Bounds = new Rectangle(width - 2 * buttonWidth - 10, 6, buttonWidth, 44);
        title.Bounds = new Rectangle(0, 0, Math.Max(0, detailsButton.Left - 12), 52);
        status.Bounds = new Rectangle(1, 55, Math.Max(0, width - 2), 28);
        var body = new Rectangle(0, 99, width, Math.Max(0, height - 99));
        details.Bounds = body;
        overview.Bounds = body;
        if (dual)
        {
            int gap = Math.Min(36, width / 10);
            int leftWidth = (width - gap) / 2;
            int rightX = leftWidth + gap;
            int rightWidth = width - rightX;
            personalHeading.Bounds = new Rectangle(0, body.Y, leftWidth, 34);
            workspaceHeading.Bounds = new Rectangle(rightX, body.Y, rightWidth, 34);
            int cardsHeight = Math.Max(0, body.Height - 42);
            overview.Bounds = new Rectangle(0, body.Y + 42, leftWidth, cardsHeight);
            workspaceOverview.Bounds = new Rectangle(rightX, body.Y + 42, rightWidth, cardsHeight);
        }
        details.Columns[0].Width = width * 34 / 100;
        details.Columns[1].Width = width * 22 / 100;
        details.Columns[2].Width = width * 13 / 100;
        details.Columns[3].Width = Math.Max(0, width * 31 / 100 - 25);
    }

    private void SetView(bool showDetails)
    {
        showingDetails = showDetails;
        detailsButton.Text = showDetails ? "返回概览" : "查看详情";
        overview.Visible = !showDetails;
        details.Visible = showDetails;
        if (dual)
            personalHeading.Visible = workspaceHeading.Visible = workspaceOverview.Visible = !showDetails;
        Arrange();
    }

    public void SetUsage(CodexDisplayUsage data, bool refreshing, string error)
    {
        var main = data == null ? null : data.Main;
        refreshButton.Enabled = !refreshing;
        if (refreshing)
            status.Text = "正在读取 Codex 用量…";
        else if (error != null)
            status.Text = error;
        else if (!dual && main != null && main.Windows.Count == 0 && main.LimitsError != null)
            status.Text = main.LimitsError;
        else if (main != null)
            status.Text = "更新于 " + main.UpdatedAt.ToLocalTime().ToString("HH:mm:ss");

        overview.SetUsage(main, refreshing, error);
        if (dual)
            workspaceOverview.SetUsage(data == null ? null : data.Workspace, refreshing, error);
        if (data != snapshot || data == null)
        {
            snapshot = data;
            FillDetails(refreshing, error);
        }
    }

    private void FillDetails(bool refreshing, string error)
    {
        int top = details.Visible && details.TopItem != null ? details.TopItem.Index : 0;
        details.BeginUpdate();
        try
        {
            details.Items.Clear();
            if (snapshot == null)
            {
                AddRow(refreshing ? "正在读取用量…" : error ?? "暂无可显示的用量", "", "", "");
                return;
            }

            if (dual)
            {
                AddQuotas(CodexAccounts.Label(CodexAccountScope.Personal), snapshot.Main);
                AddQuotas(CodexAccounts.Label(CodexAccountScope.Workspace), snapshot.Workspace);
                return;
            }

            var main = snapshot.Main;
            AddQuotas("额度窗口", main);
            AddSection("Token 统计");
            if (main.TokensError != null)
                AddRow("Token 用量暂不可用", "", "", "");
            else
            {
                AddRow("累计 Token", NumberLabel(main.LifetimeTokens), "", "");
                AddRow("单日峰值", NumberLabel(main.PeakDailyTokens), "", "");
                if (main.DailyUsage.Count > 0)
                {
                    AddSection("每日 Token");
                    foreach (var day in main.DailyUsage.OrderByDescending(day => day.Date, StringComparer.Ordinal))
                        AddRow(day.Date, NumberLabel(day.Tokens), "", "");
                }
            }
        }
        finally
        {
            details.EndUpdate();
            if (top > 0 && top < details.Items.Count)
                details.TopItem = details.Items[top];
        }
    }

    private void AddQuotas(string label, CodexUsageSnapshot usage)
    {
        AddSection(label);
        if (usage.Windows.Count == 0)
            AddRow(usage.LimitsError ?? "暂无额度窗口", "", "", "");

        foreach (var window in usage.Windows)
        {
            int? used = Percent(window.UsedPercent);
            AddRow(WindowTitle(window), PercentLabel(used), PercentLabel(100 - used),
                window.ResetsAt.HasValue ? window.ResetsAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "—");
        }
    }

    private void AddSection(string name)
    {
        details.Items.Add(new ListViewItem(name) { BackColor = Color.FromArgb(39, 59, 81), ForeColor = Color.White });
    }

    private void AddRow(string label, string used, string remaining, string reset)
    {
        details.Items.Add(new ListViewItem(new[] { label, used, remaining, reset }));
    }

    internal static string WindowTitle(CodexQuotaWindow window)
    {
        string period = WindowPeriod(window);
        if (string.IsNullOrEmpty(window.LimitId) || window.LimitId == "codex")
            return period;

        return (string.IsNullOrWhiteSpace(window.LimitName) ? window.LimitId : window.LimitName) + " · " + period;
    }

    private static string WindowPeriod(CodexQuotaWindow window)
    {
        var minutes = window.WindowDurationMins;
        if (minutes == 10080)
            return "每周额度";
        if (!minutes.HasValue || minutes.Value <= 0)
            return window.IsSecondary ? "长期额度" : "短期额度";
        if (minutes.Value % 1440 == 0)
            return (minutes.Value / 1440) + " 天额度";
        if (minutes.Value % 60 == 0)
            return (minutes.Value / 60) + " 小时额度";

        return minutes.Value + " 分钟额度";
    }

    internal static int? Percent(int? used)
    {
        return used.HasValue ? (int?)Math.Max(0, Math.Min(100, used.Value)) : null;
    }

    internal static string PercentLabel(int? percent)
    {
        return percent.HasValue ? percent.Value + "%" : "—";
    }

    private static string NumberLabel(long? number)
    {
        return number.HasValue ? number.Value.ToString("N0") : "—";
    }
}

internal sealed class CodexOverview : Control
{
    private static readonly Color Accent = Color.FromArgb(108, 220, 190);
    private CodexQuotaWindow[] windows = new CodexQuotaWindow[0];
    private string message = string.Empty;

    public CodexOverview()
    {
        AccessibleName = "Codex 用量概览";
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    public void SetUsage(CodexUsageSnapshot data, bool refreshing, string error)
    {
        windows = data == null ? new CodexQuotaWindow[0] : data.Windows
            .OrderBy(window => window.LimitId == "codex" ? 0 : 1)
            .ThenBy(window => window.IsSecondary)
            .Take(2).ToArray();
        message = refreshing ? "正在读取用量…" : error ?? (data == null ? null : data.LimitsError) ?? "暂无可显示的额度窗口";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        if (windows.Length == 0)
        {
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(args.Graphics, message, Font, ClientRectangle, CodexUsagePanel.Muted, center);
            return;
        }

        int gap = windows.Length == 1 ? 0 : 20;
        int width = Math.Max(0, (Width - gap) / windows.Length);
        int height = Math.Min(274, Height);
        for (int index = 0; index < windows.Length; index++)
            DrawCard(args.Graphics, new Rectangle(index * (width + gap), 0, width, height), windows[index]);
    }

    private void DrawCard(Graphics graphics, Rectangle card, CodexQuotaWindow window)
    {
        using (var background = new SolidBrush(CodexUsagePanel.Surface))
            graphics.FillRectangle(background, card);

        int padding = Math.Min(32, card.Width / 8);
        int x = card.X + padding;
        int width = card.Width - 2 * padding;
        var labels = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        int? remaining = 100 - CodexUsagePanel.Percent(window.UsedPercent);
        TextRenderer.DrawText(graphics, CodexUsagePanel.WindowTitle(window), Font, new Rectangle(x, 20, width, 30), CodexUsagePanel.Ink, labels);
        using (var percentage = new Font(Font.FontFamily, 38F, FontStyle.Bold))
            TextRenderer.DrawText(graphics, CodexUsagePanel.PercentLabel(remaining), percentage,
                new Rectangle(x, 54, width, 80), Accent, labels);

        TextRenderer.DrawText(graphics, "剩余额度", Font, new Rectangle(x, 136, width, 28), CodexUsagePanel.Muted, labels);
        using (var track = new SolidBrush(Color.FromArgb(62, 82, 103)))
        using (var fill = new SolidBrush(Accent))
        {
            graphics.FillRectangle(track, x, 178, width, 9);
            if (remaining.HasValue)
                graphics.FillRectangle(fill, x, 178, width * remaining.Value / 100, 9);
        }

        string reset = window.ResetsAt.HasValue
            ? "重置于 " + window.ResetsAt.Value.ToLocalTime().ToString("MM-dd HH:mm")
            : "重置时间未提供";
        TextRenderer.DrawText(graphics, reset, Font, new Rectangle(x, 205, width, 34), CodexUsagePanel.Muted, labels);
    }
}
