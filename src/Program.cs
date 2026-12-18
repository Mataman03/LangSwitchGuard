using System;
using System.Threading;
using System.Windows.Forms;

namespace LangSwitchGuard
{
    internal static class Program
    {
        private const string InstanceMutexName = @"Local\LangSwitchGuard_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\LangSwitchGuard_ShowSettings_Event";

        [STAThread]
        private static void Main(string[] args)
        {
            bool startMinimized = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                        break;
                    }
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, InstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (!startMinimized)
                    {
                        try
                        {
                            using (var showEvent = EventWaitHandle.OpenExisting(ShowEventName))
                            {
                                showEvent.Set();
                            }
                        }
                        catch { }
                    }
                    return;
                }

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new TrayApp(startMinimized, showEvent));
                }
            }
        }
    }
}
