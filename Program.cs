using System;
using System.Windows.Forms;

namespace task
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
                MessageBox.Show(e.Exception.ToString(), "TASk - Lỗi luồng giao diện", MessageBoxButtons.OK, MessageBoxIcon.Error);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                MessageBox.Show(e.ExceptionObject?.ToString() ?? "Unknown error", "TASk - Lỗi khởi động", MessageBoxButtons.OK, MessageBoxIcon.Error);

            try
            {
                ApplicationConfiguration.Initialize();
                Application.Run(new Form1());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "TASk - Không thể khởi chạy", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}