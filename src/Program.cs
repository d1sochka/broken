using System;
using System.Net;
using System.Threading;
using System.Windows;

namespace Broken
{
    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main()
        {
            // Enable TLS 1.2+ for GitHub API & Releases downloads on .NET Framework 4.8
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 |
                (SecurityProtocolType)3072 |
                (SecurityProtocolType)12288; // Tls13 where supported

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Local\\BrokenApp_SingleInstance", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("Broken уже запущен.", "Broken", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            var window = new MainWindow();
            app.Run(window);

            GC.KeepAlive(_singleInstanceMutex);
        }
    }
}
