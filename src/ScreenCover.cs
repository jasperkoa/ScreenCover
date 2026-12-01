using System;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--stop")
            {
                CoverSession.RequestStop();
                return 0;
            }

            if (args.Length != 0)
                throw new ArgumentException("Usage: ScreenCover.exe [--stop]");

            bool firstInstance;
            using (var mutex = new Mutex(true, @"Local\SinWay.ScreenCover", out firstInstance))
            {
                if (!firstInstance)
                    return 0;

                try
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    Application.EnableVisualStyles();
                    using (var appearance = ScreenAppearance.Load(AppDomain.CurrentDomain.BaseDirectory))
                    using (var session = new CoverSession(appearance))
                        session.Run();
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
            MessageBox.Show(error.Message, "Screen Cover", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
