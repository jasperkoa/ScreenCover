using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class CoverForm : Form
{
    private const int WsExToolWindow = 0x00000080;
    private const int WmClose = 0x0010;
    private const int WmSysCommand = 0x0112;
    private const int ScMinimize = 0xF020;
    private readonly ScreenAppearance appearance;
    public CodexUsagePanel UsagePanel { get; private set; }
    private DateTime clock = DateTime.Now;

    public CoverForm(ScreenAppearance appearance, Rectangle bounds)
    {
        this.appearance = appearance;
        Text = "Screen Cover";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = appearance.Background;
        Bounds = bounds;

        if (appearance.ShowsCodexUsage)
        {
            UsagePanel = new CodexUsagePanel(appearance.CodexShowDetails, appearance.Mode == "codex-dual") { Dock = DockStyle.Fill };
            Controls.Add(UsagePanel);
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExToolWindow;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmClose ||
            (message.Msg == WmSysCommand && (message.WParam.ToInt32() & 0xFFF0) == ScMinimize))
            return;

        base.WndProc(ref message);
    }

    public void UpdateClock()
    {
        var now = DateTime.Now;
        if (now.Date == clock.Date && now.Hour == clock.Hour && now.Minute == clock.Minute)
            return;

        clock = now;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        appearance.Draw(args.Graphics, ClientRectangle, clock);
    }
}
