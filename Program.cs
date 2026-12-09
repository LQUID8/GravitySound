using System;
using System.Threading;
using System.Windows.Forms;

namespace GravitySound
{
    internal static class Program
    {
        private const string MUTEX_NAME = @"Local\LQUID8_GravitySound_SingleInstance";
        private const string IPC_SHOW_MESSAGE = "LQUID8_GravitySound_ShowFlyout";

        [STAThread]
        private static void Main(string[] args)
        {
            try { NativeMethods.SetProcessDPIAware(); } catch { }

            uint showMsg = NativeMethods.RegisterWindowMessage(IPC_SHOW_MESSAGE);

            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, MUTEX_NAME, out createdNew))
            {
                if (!createdNew)
                {
                    // Signal existing Gravity Sound instance to open its flyout
                    if (showMsg != 0)
                    {
                        NativeMethods.PostMessage(new IntPtr(NativeMethods.HWND_BROADCAST), showMsg, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }

                bool startMinimized = false;
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (string.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(args[i], "-minimized", StringComparison.OrdinalIgnoreCase))
                        {
                            startMinimized = true;
                            break;
                        }
                    }
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApplicationContext(showMsg, startMinimized));
            }
        }
    }
}
