using System;
using System.Windows.Forms;

namespace InventorIptOrg_v0_4_1_RUNFIX
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            AppLogger.Initialize();
            AppLogger.Log("APP_MAIN_START", nameof(Main), "Application starting");

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                AppLogger.LogException("Application.ThreadException", e.Exception);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                AppLogger.Log("UNHANDLED_EXCEPTION", "AppDomain.CurrentDomain.UnhandledException", e.ExceptionObject == null ? string.Empty : e.ExceptionObject.ToString());
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                Application.Run(new Form1());
            }
            finally
            {
                AppLogger.Log("APP_MAIN_END", nameof(Main), "Application closed");
            }
        }
    }
}
