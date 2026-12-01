using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed class ScreenCoverHotkey : NativeWindow, IDisposable
{
    private const string WindowName = "SinWay.ScreenCover.Hotkey";
    private const string Caption = "ScreenCover 启动快捷键";
    private const int WmClose = 0x0010;
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 1;
    private const uint Modifiers = 0x4000 | 0x0004 | 0x0002 | 0x0001; // No repeat, Shift, Ctrl, Alt.
    private bool registered;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--stop")
            {
                IntPtr window = FindWindow(null, WindowName);
                if (window != IntPtr.Zero && !PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                return 0;
            }

            if (args.Length != 0)
                throw new ArgumentException("Usage: ScreenCoverHotkey.exe [--stop]");

            bool firstInstance;
            using (var mutex = new Mutex(true, @"Local\SinWay.ScreenCoverHotkey", out firstInstance))
            {
                if (!firstInstance)
                    return 0;

                try
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using (var launcher = new ScreenCoverHotkey())
                        launcher.Run();
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }

            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private void Run()
    {
        CreateHandle(new CreateParams { Caption = WindowName });
        registered = RegisterHotKey(Handle, HotkeyId, Modifiers, (uint)Keys.F10);
        if (!registered)
        {
            int error = Marshal.GetLastWin32Error();
            string reason = error == 1409 ? "快捷键已被占用。" : new Win32Exception(error).Message;
            throw new Win32Exception(error, "无法注册 Ctrl+Alt+Shift+F10。" + reason);
        }

        Application.Run();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmClose)
        {
            Application.ExitThread();
            return;
        }

        if (message.Msg == WmHotkey && message.WParam.ToInt32() == HotkeyId)
        {
            string directory = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                var target = new ProcessStartInfo(Path.Combine(directory, "ScreenCover.exe"))
                {
                    WorkingDirectory = directory,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(target).Dispose();
            }
            catch (Win32Exception error)
            {
                MessageBox.Show("无法启动 ScreenCover。" + error.Message, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return;
        }

        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (registered)
            UnregisterHotKey(Handle, HotkeyId);

        DestroyHandle();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string caption);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
