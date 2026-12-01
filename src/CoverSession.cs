using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using CancellationTokenSource = System.Threading.CancellationTokenSource;

internal sealed class CoverSession : NativeWindow, IDisposable
{
    private const string CommandWindowName = "SinWay.ScreenCover.Commands";
    private const int WmDisplayChange = 0x007E;
    private const int StopMessage = 0x8001;
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private readonly KeyboardHook keyboardFilter;
    private readonly HashSet<Keys> pressedKeys = new HashSet<Keys>();
    private readonly HashSet<Keys> heldBeforeCover = new HashSet<Keys>();

    private readonly Dictionary<string, CoverForm> covers = new Dictionary<string, CoverForm>();
    private readonly ScreenAppearance appearance;
    private readonly Timer displayTimer = new Timer { Interval = 180 };
    private readonly Timer clockTimer = new Timer { Interval = 1000 };
    private readonly Timer usageTimer = new Timer { Interval = 200 };
    private readonly CancellationTokenSource usageCancellation = new CancellationTokenSource();
    private Task<CodexDisplayUsage> usageRequest;
    private CodexDisplayUsage usage;
    private string usageFailure;
    private bool exitOnRelease;
    private IntPtr keyboardHook;

    public CoverSession(ScreenAppearance appearance)
    {
        this.appearance = appearance;
        keyboardFilter = FilterKeyboard;
        displayTimer.Tick += delegate
        {
            displayTimer.Stop();
            UpdateDisplays();
        };
        clockTimer.Tick += delegate
        {
            foreach (var cover in covers.Values)
                cover.UpdateClock();
        };
        usageTimer.Tick += CheckUsage;
    }

    public void Run()
    {
        CreateHandle(new CreateParams { Caption = CommandWindowName });
        keyboardHook = SetWindowsHookEx(WhKeyboardLl, keyboardFilter, GetModuleHandle(null), 0);
        if (keyboardHook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法启用 ScreenCover 键盘拦截。");

        // Let Windows receive matching releases for keys already held when the cover starts.
        for (int vk = (int)Keys.Back; vk <= 0xFE; vk++)
        {
            var key = (Keys)vk;
            if (key != Keys.ShiftKey && key != Keys.ControlKey && key != Keys.Menu && GetAsyncKeyState(vk) < 0)
                heldBeforeCover.Add(key);
        }
        // A stale ordinary key from before startup must not prevent the exit shortcut.
        pressedKeys.UnionWith(heldBeforeCover.Where(key => IsChordModifier(key) ||
            key == Keys.LWin || key == Keys.RWin || key == Keys.F11));

        if (SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired) == 0)
            throw new InvalidOperationException("Windows rejected the request to keep the system and displays awake.");

        try
        {
            UpdateDisplays();
            if (appearance.Mode == "clock")
                clockTimer.Start();
            else if (appearance.ShowsCodexUsage)
                RefreshUsage(this, EventArgs.Empty);

            Application.Run();
        }
        finally
        {
            SetThreadExecutionState(EsContinuous);
        }
    }

    public static void RequestStop()
    {
        IntPtr window = FindWindow(null, CommandWindowName);
        if (window != IntPtr.Zero && !PostMessage(window, StopMessage, IntPtr.Zero, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private void UpdateDisplays()
    {
        var screens = Screen.AllScreens;
        foreach (var screen in screens.OrderBy(screen => screen.Primary))
        {
            CoverForm cover;
            if (covers.TryGetValue(screen.DeviceName, out cover))
            {
                cover.Bounds = screen.Bounds;
                continue;
            }

            cover = new CoverForm(appearance, screen.Bounds);
            covers.Add(screen.DeviceName, cover);
            if (cover.UsagePanel != null)
            {
                cover.UsagePanel.RefreshRequested += RefreshUsage;
                cover.UsagePanel.SetUsage(usage, usageRequest != null || (usage == null && usageFailure == null), usageFailure);
            }
            cover.Show();
        }

        var activeDisplays = new HashSet<string>(screens.Select(screen => screen.DeviceName));
        foreach (string name in covers.Keys.Where(name => !activeDisplays.Contains(name)).ToArray())
        {
            covers[name].Dispose();
            covers.Remove(name);
        }
    }

    private void RefreshUsage(object sender, EventArgs args)
    {
        if (usageRequest != null)
            return;

        var token = usageCancellation.Token;
        usageRequest = Task.Run(() => appearance.Mode == "codex-dual"
            ? CodexAccounts.FetchCover(token)
            : new CodexDisplayUsage { Main = CodexUsageClient.Fetch(token) });
        usageTimer.Stop();
        usageTimer.Interval = 200;
        usageTimer.Start();
        UpdateUsagePanels();
    }

    private void CheckUsage(object sender, EventArgs args)
    {
        if (usageRequest == null)
        {
            RefreshUsage(sender, args);
            return;
        }

        if (!usageRequest.IsCompleted)
            return;

        if (usageRequest.Status == TaskStatus.RanToCompletion)
        {
            usage = usageRequest.Result;
            usageFailure = null;
        }
        else
        {
            usageFailure = "无法读取 Codex 用量。请选择刷新重试。";
            if (usageRequest.IsFaulted)
                System.Diagnostics.Trace.WriteLine(usageRequest.Exception.GetBaseException().Message);
        }

        usageRequest = null;
        usageTimer.Interval = 120000;
        UpdateUsagePanels();
    }

    private void UpdateUsagePanels()
    {
        foreach (var cover in covers.Values)
            cover.UsagePanel.SetUsage(usage, usageRequest != null, usageFailure);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == StopMessage)
        {
            Application.ExitThread();
            return;
        }

        if (message.Msg == WmDisplayChange)
        {
            displayTimer.Stop();
            displayTimer.Start();
        }

        base.WndProc(ref message);
    }

    private IntPtr FilterKeyboard(int code, IntPtr message, IntPtr data)
    {
        if (code != 0)
            return CallNextHookEx(IntPtr.Zero, code, message, data);

        var key = (Keys)Marshal.ReadInt32(data);
        if (message == (IntPtr)WmKeyDown || message == (IntPtr)WmSysKeyDown)
        {
            if (heldBeforeCover.Contains(key))
            {
                // The launch hotkey's release can already have been routed to the launcher.
                if (GetAsyncKeyState((int)key) < 0)
                    return (IntPtr)1;

                heldBeforeCover.Remove(key);
                pressedKeys.Remove(key);
            }

            if (pressedKeys.Add(key) && key == Keys.F11 && IsExitChord())
                exitOnRelease = true;
        }
        else
        {
            pressedKeys.Remove(key);
            if (exitOnRelease && pressedKeys.Count == 0)
                PostMessage(Handle, StopMessage, IntPtr.Zero, IntPtr.Zero);

            if (heldBeforeCover.Remove(key))
                return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        return (IntPtr)1;
    }

    private bool IsExitChord()
    {
        return (pressedKeys.Contains(Keys.LControlKey) || pressedKeys.Contains(Keys.RControlKey)) &&
            (pressedKeys.Contains(Keys.LMenu) || pressedKeys.Contains(Keys.RMenu)) &&
            (pressedKeys.Contains(Keys.LShiftKey) || pressedKeys.Contains(Keys.RShiftKey)) &&
            pressedKeys.All(key => key == Keys.F11 || IsChordModifier(key));
    }

    private static bool IsChordModifier(Keys key)
    {
        return key >= Keys.LShiftKey && key <= Keys.RMenu;
    }

    public void Dispose()
    {
        if (keyboardHook != IntPtr.Zero)
            UnhookWindowsHookEx(keyboardHook);

        displayTimer.Dispose();
        clockTimer.Dispose();
        usageTimer.Dispose();
        usageCancellation.Cancel();
        if (usageRequest != null)
            Task.WhenAny(usageRequest, Task.Delay(1500)).GetAwaiter().GetResult();
        usageCancellation.Dispose();
        foreach (var cover in covers.Values)
            cover.Dispose();

        DestroyHandle();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string title);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private delegate IntPtr KeyboardHook(int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, KeyboardHook hook, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string moduleName);
}
