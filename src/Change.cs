using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class ChangeProgram
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        try
        {
            Application.Run(new ChangeForm(AppDomain.CurrentDomain.BaseDirectory));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, ChangeForm.WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed class ChangeForm : Form
{
    public const string WindowTitle = "屏保画面设置";
    private const string SavedNotice = "保存后，下次开启屏保时生效。";
    private readonly string directory;
    private readonly RadioButton clock = new RadioButton { Text = "时钟", Tag = "clock" };
    private readonly RadioButton black = new RadioButton { Text = "纯黑", Tag = "black" };
    private readonly RadioButton image = new RadioButton { Text = "图片", Tag = "image" };
    private readonly RadioButton codex = new RadioButton { Text = "Codex 用量", Tag = "codex" };
    private readonly RadioButton codexDual = new RadioButton { Text = "Codex 双额度", Tag = "codex-dual" };
    private readonly CheckBox codexDetails = new CheckBox { Text = "启动时展开详情" };
    private readonly Button connectPersonal = new Button { Text = "连接个人账号…" };
    private readonly Button connectWorkspace = new Button { Text = "连接工作空间…" };
    private readonly TextBox imagePath = new TextBox { ReadOnly = true, AccessibleName = "图片路径" };
    private readonly Button browse = new Button { Text = "选择图片…" };
    private readonly Button save = new Button { Text = "保存" };
    private readonly Label note = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly AppearancePreview preview = new AppearancePreview { AccessibleName = "画面预览" };

    public ChangeForm(string directory)
    {
        this.directory = directory;
        Text = WindowTitle;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(752, 430);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        ForeColor = Color.FromArgb(34, 47, 64);
        Font = new Font("Microsoft YaHei UI", 10F);

        var settingsLabel = new Label { Text = "显示内容", AutoSize = true, Location = new Point(24, 24) };
        var previewLabel = new Label { Text = "画面预览", AutoSize = true, Location = new Point(250, 24) };
        var cancel = new Button { Text = "取消", Bounds = new Rectangle(640, 374, 88, 34) };

        clock.Bounds = new Rectangle(24, 60, 190, 30);
        black.Bounds = new Rectangle(24, 94, 190, 30);
        image.Bounds = new Rectangle(24, 128, 190, 30);
        codex.Bounds = new Rectangle(24, 162, 200, 30);
        codexDual.Bounds = new Rectangle(24, 196, 200, 30);
        codexDetails.Bounds = new Rectangle(24, 234, 200, 32);
        connectPersonal.Bounds = new Rectangle(24, 274, 200, 34);
        connectWorkspace.Bounds = new Rectangle(24, 316, 200, 34);
        browse.Bounds = new Rectangle(24, 234, 200, 34);
        imagePath.Bounds = new Rectangle(24, 277, 200, 28);
        preview.Bounds = new Rectangle(250, 53, 478, 297);
        note.Bounds = new Rectangle(24, 374, 506, 34);
        save.Bounds = new Rectangle(542, 374, 88, 34);
        Controls.AddRange(new Control[]
        {
            settingsLabel, clock, black, image, codex, codexDual, codexDetails, connectPersonal, connectWorkspace, browse, imagePath,
            previewLabel, preview, note, save, cancel
        });

        browse.Click += BrowseForImage;
        connectPersonal.Click += delegate { ConnectCodex(CodexAccountScope.Personal); };
        connectWorkspace.Click += delegate { ConnectCodex(CodexAccountScope.Workspace); };
        save.Click += SaveSettings;
        cancel.Click += delegate { Close(); };
        AcceptButton = save;
        CancelButton = cancel;

        var saved = ReadSettings();
        var configuration = saved ?? new ScreenConfiguration { Mode = "clock" };
        imagePath.Text = configuration.ImagePath ?? string.Empty;
        codexDetails.Checked = configuration.CodexShowDetails;
        black.Checked = configuration.Mode == "black";
        image.Checked = configuration.Mode == "image";
        codex.Checked = configuration.Mode == "codex";
        codexDual.Checked = configuration.Mode == "codex-dual";
        clock.Checked = !black.Checked && !image.Checked && !codex.Checked && !codexDual.Checked;
        RefreshPreview();
        if (saved == null)
            note.Text = "当前配置无效。保存后将使用所选画面。";

        clock.CheckedChanged += ModeChanged;
        black.CheckedChanged += ModeChanged;
        image.CheckedChanged += ModeChanged;
        codex.CheckedChanged += ModeChanged;
        codexDual.CheckedChanged += ModeChanged;
        codexDetails.CheckedChanged += delegate { RefreshPreview(); };
    }

    private ScreenConfiguration ReadSettings()
    {
        try
        {
            var configuration = ScreenConfiguration.Load(directory);
            return configuration.Mode == "clock" || configuration.Mode == "black" ||
                configuration.Mode == "image" || configuration.Mode == "codex" || configuration.Mode == "codex-dual"
                ? configuration : null;
        }
        catch (SerializationException)
        {
            return null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private ScreenConfiguration SelectedSettings()
    {
        var selected = clock.Checked ? clock : black.Checked ? black : image.Checked ? image : codex.Checked ? codex : codexDual;
        return new ScreenConfiguration
        {
            Mode = (string)selected.Tag,
            ImagePath = imagePath.Text,
            CodexShowDetails = codexDetails.Checked
        };
    }

    private void ModeChanged(object sender, EventArgs args)
    {
        if (((RadioButton)sender).Checked)
            RefreshPreview();
    }

    private void BrowseForImage(object sender, EventArgs args)
    {
        using (var dialog = new OpenFileDialog())
        {
            dialog.Title = "选择屏保图片";
            dialog.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            imagePath.Text = dialog.FileName;
            RefreshPreview();
        }
    }

    private void RefreshPreview()
    {
        bool usesCodex = codex.Checked || codexDual.Checked;
        browse.Enabled = image.Checked;
        imagePath.Enabled = image.Checked;
        browse.Visible = !usesCodex;
        imagePath.Visible = !usesCodex;
        codexDetails.Visible = usesCodex;
        connectPersonal.Visible = connectWorkspace.Visible = codexDual.Checked;
        note.Text = codexDual.Checked ? "自动识别当前登录。需要另一栏时，连接对应账号。" : SavedNotice;
        save.Enabled = false;

        if (image.Checked && string.IsNullOrWhiteSpace(imagePath.Text))
        {
            preview.UpdateAppearance(null, "选择一张图片以预览");
            return;
        }

        try
        {
            preview.UpdateAppearance(ScreenAppearance.Load(SelectedSettings(), directory), string.Empty);
            save.Enabled = true;
        }
        catch (Exception error)
        {
            preview.UpdateAppearance(null, "无法预览这张图片");
            note.Text = "无法读取图片。请选择其他文件。";
            if (Visible)
                MessageBox.Show(this, error.Message, WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async void ConnectCodex(CodexAccountScope scope)
    {
        connectPersonal.Enabled = connectWorkspace.Enabled = false;
        string label = CodexAccounts.Label(scope);
        try
        {
            note.Text = "请在 Codex 打开的浏览器中选择并登录" + label + "。";
            using (var login = CodexAccounts.Connect(scope))
            {
                int exit = await Task.Run(() => { login.WaitForExit(); return login.ExitCode; });
                if (IsDisposed)
                    return;
                if (exit != 0)
                {
                    if (codexDual.Checked)
                        note.Text = label + "登录未完成。";
                    return;
                }
            }

            var usage = await Task.Run(() => CodexAccounts.CheckConnection(scope, CancellationToken.None));
            if (!IsDisposed && codexDual.Checked)
                note.Text = usage.LimitsError ?? (label + "已连接。保存后将在屏保中显示。");
        }
        catch (Exception error)
        {
            if (!IsDisposed && codexDual.Checked)
                note.Text = "连接" + label + "失败。" + error.Message;
        }
        finally
        {
            if (!IsDisposed)
                connectPersonal.Enabled = connectWorkspace.Enabled = true;
        }
    }

    private void SaveSettings(object sender, EventArgs args)
    {
        try
        {
            SelectedSettings().Save(directory);
            Close();
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal sealed class AppearancePreview : Panel
{
    private ScreenAppearance appearance;
    private string placeholder;

    public AppearancePreview()
    {
        BackColor = Color.FromArgb(235, 240, 247);
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    public void UpdateAppearance(ScreenAppearance newAppearance, string newPlaceholder)
    {
        if (appearance != null)
            appearance.Dispose();

        appearance = newAppearance;
        placeholder = newPlaceholder;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        if (appearance == null)
        {
            TextRenderer.DrawText(args.Graphics, placeholder, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }

        var screen = Screen.PrimaryScreen.Bounds.Size;
        var area = ScreenAppearance.Fit(screen, Rectangle.Inflate(ClientRectangle, -12, -12));
        using (var fill = new SolidBrush(appearance.Background))
            args.Graphics.FillRectangle(fill, area);

        if (appearance.ShowsCodexUsage)
        {
            var titleArea = new Rectangle(area.X, area.Y + area.Height / 2 - 38, area.Width, 40);
            var subtitleArea = new Rectangle(area.X, titleArea.Bottom, area.Width, 26);
            var centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            bool dual = appearance.Mode == "codex-dual";
            using (var heading = new Font(Font.FontFamily, 18F))
                TextRenderer.DrawText(args.Graphics, dual ? "Codex 双额度" : "Codex 用量", heading, titleArea, Color.White, centered);

            string subtitle = dual ? "个人账号  ·  工作空间" :
                appearance.CodexShowDetails ? "重置时间与每日 Token" : "剩余额度与重置时间";
            TextRenderer.DrawText(args.Graphics, subtitle, Font, subtitleArea, Color.LightSteelBlue, centered);
        }
        else
        {
            appearance.Draw(args.Graphics, area, DateTime.Now);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && appearance != null)
            appearance.Dispose();

        base.Dispose(disposing);
    }
}
